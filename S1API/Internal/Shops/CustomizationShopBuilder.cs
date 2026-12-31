#if (IL2CPPMELON)
using S1UICustomization = Il2CppScheduleOne.UI.CharacterCustomization;
using S1Avatar = Il2CppScheduleOne.Avatar;
using S1CoreAvatar = Il2CppScheduleOne.Core.Avatar;
using S1Money = Il2CppScheduleOne.Money;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
#elif MONOMELON
using S1UICustomization = ScheduleOne.UI.CharacterCustomization;
using S1Avatar = ScheduleOne.Avatar;
using S1CoreAvatar = ScheduleOne.Core.Avatar;
using S1Money = ScheduleOne.Money;
#endif

using System;
using System.Collections.Generic;
using HarmonyLib;
using S1API.Logging;
using S1API.Shops;
using UnityEngine;
using UnityEngine.Events;

namespace S1API.Internal.Shops
{
    /// <summary>
    /// INTERNAL: Clones one option button per registered <see cref="CustomizationShops"/> entry into the vanilla
    /// shop categories, and removes them again.
    /// </summary>
    /// <remarks>
    /// While a category's Awake is about to run, the clone is parented next to the existing options so the vanilla
    /// Awake discovers, sorts and wires it like its own. For a category that is already built, the clone is wired to the
    /// category by hand and added to its option array.
    /// </remarks>
    internal static class CustomizationShopBuilder
    {
        private const string ClonePrefix = "S1API_Custom_";

        private static readonly Log Logger = new Log("CustomizationShops");

#if MONOMELON
        // The category methods are private on Mono; looked up once per name, a missing method stays null.
        private static readonly Dictionary<string, System.Reflection.MethodInfo?> CategoryMethods =
            new Dictionary<string, System.Reflection.MethodInfo?>();
#endif
        private static readonly List<TrackedCategory> Categories = new List<TrackedCategory>();
        private static readonly List<TrackedShop> Shops = new List<TrackedShop>();
        private static readonly List<BuiltOption> Built = new List<BuiltOption>();

        // Entry of every clone by option instance id, so the option's Awake postfix can restore the labels the
        // vanilla Awake overwrites.
        private static readonly Dictionary<int, CustomizationShops.Entry> LabelEntries = new Dictionary<int, CustomizationShops.Entry>();

        private sealed class TrackedCategory
        {
            internal CustomizationShop Shop;
            internal S1UICustomization.CharacterCustomizationCategory Category = null!;
            internal int InstanceId;
        }

        private sealed class TrackedShop
        {
            internal CustomizationShop Shop;
            internal S1UICustomization.CharacterCustomizationUI UI = null!;
            internal int InstanceId;
        }

        private sealed class BuiltOption
        {
            internal CustomizationShops.Entry Entry = null!;
            internal int CategoryId;
            internal int OptionId;
            internal S1UICustomization.CharacterCustomizationCategory Category = null!;
            internal S1UICustomization.CharacterCustomizationOption Option = null!;
        }

        /// <summary>
        /// Runs after a shop UI's Awake: tracks the shop and warns about registered options whose category it does
        /// not have. The categories themselves wake later, when the player first opens them.
        /// </summary>
        internal static void OnShopAwake(S1UICustomization.CharacterCustomizationUI ui)
        {
            try
            {
                if (ui == null)
                    return;

                CustomizationShop? shop = ResolveShop(ui);
                if (shop == null)
                    return;

                Prune();
                int id = ui.GetInstanceID();
                if (!Shops.Exists(s => s.InstanceId == id))
                    Shops.Add(new TrackedShop { Shop = shop.Value, UI = ui, InstanceId = id });

                CustomizationShops.WarnUnmatchedCategories(shop.Value, CategoryNames(ui));
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to check the categories of a customization shop: {ex}");
            }
        }

        /// <summary>
        /// Runs before a category's Awake: tracks the category and clones the registered options into it.
        /// </summary>
        internal static void OnCategoryAwake(S1UICustomization.CharacterCustomizationCategory category)
        {
            try
            {
                if (category == null)
                {
                    Logger.Warning("CharacterCustomizationCategory.Awake ran without a category instance; nothing listed.");
                    return;
                }

                CustomizationShop? shop = ResolveShop(category);
                if (shop == null)
                {
                    Logger.Debug($"Category '{category.CategoryName}' is not in a tattoo or barber shop; no options listed.");
                    return;
                }

                Prune();
                int id = category.GetInstanceID();
                if (!IsTracked(id))
                    Categories.Add(new TrackedCategory { Shop = shop.Value, Category = category, InstanceId = id });

                int added = 0;
                foreach (var entry in CustomizationShops.EntriesFor(shop.Value))
                {
                    if (!CategoryMatches(category, entry))
                        continue;
                    if (BuildOption(category, entry, late: false))
                        added++;
                }

                if (added > 0)
                {
                    MoveNonOptionsLast(category);
                    Logger.Debug($"Listed {added} option(s) in {shop.Value} category '{category.CategoryName}'.");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to list options in a customization category: {ex}");
            }
        }

        /// <summary>
        /// Runs after a shop option's Awake: the vanilla Awake rewrites the labels from the avatar object, so the
        /// entry's own labels are written again for clones.
        /// </summary>
        internal static void OnOptionAwake(S1UICustomization.CharacterCustomizationOption option)
        {
            try
            {
                if (option == null || !LabelEntries.TryGetValue(option.GetInstanceID(), out var entry))
                    return;

                ApplyLabels(option, entry);
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to set the labels of a customization option: {ex}");
            }
        }

        /// <summary>
        /// Adds a newly registered entry to every already-built matching category.
        /// </summary>
        internal static void OnEntryAdded(CustomizationShops.Entry entry)
        {
            try
            {
                Prune();
                int added = 0;
                foreach (var tracked in Categories.ToArray())
                {
                    if (tracked.Shop != entry.Shop || !CategoryMatches(tracked.Category, entry))
                        continue;
                    if (HasBuilt(entry, tracked.InstanceId))
                        continue;
                    if (BuildOption(tracked.Category, entry, late: true))
                    {
                        MoveNonOptionsLast(tracked.Category);
                        added++;
                    }
                }

                if (added == 0 && !WarnIfLiveShopLacksCategory(entry))
                    Logger.Debug($"Option '{entry.Label}' will be listed when the {entry.Shop} shop builds category '{entry.Category}'.");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to add option '{entry.Label}' to a built shop: {ex}");
            }
        }

        /// <summary>
        /// Removes the clones of an entry from every shop that was built with it.
        /// </summary>
        internal static void OnEntryRemoved(CustomizationShops.Entry entry)
        {
            try
            {
                for (int i = Built.Count - 1; i >= 0; i--)
                {
                    var built = Built[i];
                    if (built.Entry != entry)
                        continue;

                    Built.RemoveAt(i);
                    LabelEntries.Remove(built.OptionId);
                    if (built.Option == null)
                    {
                        Logger.Debug($"Option '{entry.Label}' was already gone with its shop.");
                        continue;
                    }

                    if (built.Category != null)
                        SetOptions(built.Category, GetOptions(built.Category).FindAll(o => o != null && o != built.Option));

                    built.Option.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(built.Option.gameObject);
                    Logger.Debug($"Removed option '{entry.Label}' from {entry.Shop} category '{entry.Category}'.");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to remove option '{entry.Label}' from a built shop: {ex}");
            }
        }

        // Also resolves a shop UI itself: GetComponentInParent includes the component's own object.
        private static CustomizationShop? ResolveShop(Component component)
        {
            if (component.GetComponentInParent<S1UICustomization.TattooShopUI>() != null)
                return CustomizationShop.Tattoo;
            if (component.GetComponentInParent<S1UICustomization.BarbershopUI>() != null)
                return CustomizationShop.Barber;
            return null;
        }

        // A shop that is already awake will not wake again this scene, so an entry registered late is checked here.
        private static bool WarnIfLiveShopLacksCategory(CustomizationShops.Entry entry)
        {
            foreach (var tracked in Shops)
            {
                if (tracked.Shop == entry.Shop && tracked.UI != null
                    && CustomizationShops.WarnUnmatchedCategories(entry.Shop, CategoryNames(tracked.UI), entry))
                    return true;
            }
            return false;
        }

        private static List<string> CategoryNames(S1UICustomization.CharacterCustomizationUI ui)
        {
            var names = new List<string>();
            var categories = ui.GetComponentsInChildren<S1UICustomization.CharacterCustomizationCategory>(true);
            for (int i = 0; i < categories.Length; i++)
                if (categories[i] != null)
                    names.Add(categories[i].CategoryName);
            return names;
        }

        // The barbershop only applies the hair style and beard categories to the appearance; an option anywhere else
        // would charge the player and change nothing.
        private static bool IsAppliedBarberCategory(S1UICustomization.CharacterCustomizationCategory category)
        {
            // Walks the parents by hand instead of GetComponentInParent<T>(includeInactive: true): on 0.4.7f12 IL2CPP that
            // overload throws a VerificationException from Il2CppObjectBase.Cast. GetComponent also finds inactive objects.
            for (var parent = category.transform; parent != null; parent = parent.parent)
            {
                var ui = parent.GetComponent<S1UICustomization.BarbershopUI>();
                if (ui != null)
                    return category == ui.HairStyleCategory || category == ui.BeardCategory;
            }
            return false;
        }

        private static bool CategoryMatches(S1UICustomization.CharacterCustomizationCategory category, CustomizationShops.Entry entry) =>
            CustomizationShops.KeyOf(category.CategoryName) == entry.CategoryKey;

        private static bool IsTracked(int instanceId)
        {
            foreach (var tracked in Categories)
                if (tracked.InstanceId == instanceId)
                    return true;
            return false;
        }

        private static bool HasBuilt(CustomizationShops.Entry entry, int categoryId)
        {
            foreach (var built in Built)
                if (built.Entry == entry && built.CategoryId == categoryId && built.Option != null)
                    return true;
            return false;
        }

        // Shop scenes can unload; destroyed categories and options are dropped from the bookkeeping.
        internal static void Prune()
        {
            Categories.RemoveAll(c => c.Category == null);
            Shops.RemoveAll(s => s.UI == null);
            foreach (var built in Built)
                if (built.Option == null)
                    LabelEntries.Remove(built.OptionId);
            Built.RemoveAll(b => b.Option == null);
        }

        private static bool BuildOption(S1UICustomization.CharacterCustomizationCategory category, CustomizationShops.Entry entry, bool late)
        {
            if (entry.Shop == CustomizationShop.Barber && !IsAppliedBarberCategory(category))
            {
                Logger.Warning($"Option '{entry.Label}': the barbershop only applies the hair style and beard categories, not '{category.CategoryName}'; not added.");
                return false;
            }

            var existing = category.GetComponentsInChildren<S1UICustomization.CharacterCustomizationOption>(true);
            S1UICustomization.CharacterCustomizationOption? template = null;
            for (int i = 0; i < existing.Length; i++)
            {
                var option = existing[i];
                if (option == null || option.name.StartsWith(ClonePrefix, StringComparison.Ordinal))
                    continue;
                if (option.AvatarObject != null
                    && string.Equals(option.AvatarObject.Id, entry.AvatarObjectId, StringComparison.OrdinalIgnoreCase))
                {
                    Logger.Warning($"Option '{entry.Label}': category '{category.CategoryName}' already lists avatar object '{entry.AvatarObjectId}'; not added again.");
                    return false;
                }

                if (template == null || (!template.gameObject.activeSelf && option.gameObject.activeSelf))
                    template = option;
            }

            if (template == null)
            {
                Logger.Warning($"Option '{entry.Label}': category '{category.CategoryName}' has no option to clone; not added.");
                return false;
            }

            if (!S1Avatar.AvatarObjectLibrary.TryGetAvatarObjectById(entry.AvatarObjectId, out S1CoreAvatar.AvatarObject avatarObject)
                || avatarObject == null)
            {
                Logger.Error($"Option '{entry.Label}': avatar object '{entry.AvatarObjectId}' is not in the avatar object library; not added.");
                return false;
            }

            Transform parent = template.transform.parent;
            var clone = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            clone.transform.localScale = Vector3.one;
            clone.name = ClonePrefix + entry.AvatarObjectId;

            var cloneOption = clone.GetComponent<S1UICustomization.CharacterCustomizationOption>();
            if (cloneOption == null)
            {
                UnityEngine.Object.Destroy(clone);
                Logger.Error($"Option '{entry.Label}': the cloned shop button has no option component; not added.");
                return false;
            }

            cloneOption.AvatarObject = avatarObject;
            cloneOption.Price = entry.Price;
            cloneOption.RequireLevel = false;

            // The option's Awake rewrites its labels from the avatar object. A clone that is already awake gets its
            // labels now; one that wakes later (the shop is closed) gets them from the Awake postfix.
            int optionId = cloneOption.GetInstanceID();
            LabelEntries[optionId] = entry;
            ApplyLabels(cloneOption, entry);
            if (!clone.activeSelf)
                clone.SetActive(true);

            if (late)
                WireToCategory(category, cloneOption);

            Built.Add(new BuiltOption
            {
                Entry = entry,
                CategoryId = category.GetInstanceID(),
                OptionId = optionId,
                Category = category,
                Option = cloneOption
            });
            Logger.Debug($"Added option '{entry.Label}' ({entry.AvatarObjectId}, {FormatPrice(entry.Price)}) to {entry.Shop} category '{category.CategoryName}'{(late ? " (shop already built)" : string.Empty)}.");
            return true;
        }

        private static void ApplyLabels(S1UICustomization.CharacterCustomizationOption option, CustomizationShops.Entry entry)
        {
            if (option.NameLabel != null)
                option.NameLabel.text = entry.Label;
            if (option.PriceLabel != null)
                option.PriceLabel.text = FormatPrice(entry.Price);
        }

        // Same text the vanilla option writes for its price.
        private static string FormatPrice(float price) =>
            price > 0f ? S1Money.MoneyManager.FormatAmount(price) : "Free";

        // The vanilla Awake lists a spacer after the options and sorts options assuming they are contiguous; options
        // appended after the spacer would split the list.
        private static void MoveNonOptionsLast(S1UICustomization.CharacterCustomizationCategory category)
        {
            var options = category.GetComponentsInChildren<S1UICustomization.CharacterCustomizationOption>(true);
            if (options.Length == 0)
                return;

            Transform content = options[0].transform.parent;
            if (content == null)
                return;

            var others = new List<Transform>();
            for (int i = 0; i < content.childCount; i++)
            {
                Transform child = content.GetChild(i);
                if (child.GetComponent<S1UICustomization.CharacterCustomizationOption>() == null)
                    others.Add(child);
            }

            foreach (var child in others)
                child.SetAsLastSibling();
        }

        // Late path: the category's Awake already ran, so repeat what it does for an option.
        private static void WireToCategory(S1UICustomization.CharacterCustomizationCategory category, S1UICustomization.CharacterCustomizationOption option)
        {
            option.onSelect.AddListener(global::S1API.Internal.Lifecycle.SceneReferences.UnityRelay(() => CallCategory(category, "OptionSelected", option)));
            option.onDeselect.AddListener(global::S1API.Internal.Lifecycle.SceneReferences.UnityRelay(() => CallCategory(category, "OptionDeselected", option)));
            option.onPurchase.AddListener(global::S1API.Internal.Lifecycle.SceneReferences.UnityRelay(() => CallCategory(category, "OptionPurchased", option)));

            var options = GetOptions(category);
            options.Add(option);
            SetOptions(category, options);
        }

        private static void CallCategory(S1UICustomization.CharacterCustomizationCategory category, string method, S1UICustomization.CharacterCustomizationOption option)
        {
            try
            {
#if (IL2CPPMELON)
                switch (method)
                {
                    case "OptionSelected": category.OptionSelected(option); break;
                    case "OptionDeselected": category.OptionDeselected(option); break;
                    case "OptionPurchased": category.OptionPurchased(option); break;
                    default: Logger.Error($"CharacterCustomizationCategory.{method} is not a wired category method; option '{option.Name}' is not wired."); break;
                }
#else
                if (!CategoryMethods.TryGetValue(method, out var info))
                {
                    info = AccessTools.Method(typeof(S1UICustomization.CharacterCustomizationCategory), method,
                        new[] { typeof(S1UICustomization.CharacterCustomizationOption) });
                    CategoryMethods[method] = info;
                }
                if (info == null)
                {
                    Logger.Error($"CharacterCustomizationCategory.{method} was not found; option '{option.Name}' is not wired.");
                    return;
                }

                info.Invoke(category, new object[] { option });
#endif
            }
            catch (Exception ex)
            {
                Logger.Error($"CharacterCustomizationCategory.{method} failed for option '{option.Name}': {ex}");
            }
        }

        private static List<S1UICustomization.CharacterCustomizationOption> GetOptions(S1UICustomization.CharacterCustomizationCategory category)
        {
            var result = new List<S1UICustomization.CharacterCustomizationOption>();
#if (IL2CPPMELON)
            var array = category.options;
#else
            var array = AccessTools.Field(typeof(S1UICustomization.CharacterCustomizationCategory), "options")
                .GetValue(category) as S1UICustomization.CharacterCustomizationOption[];
#endif
            if (array == null)
                return result;
            for (int i = 0; i < array.Length; i++)
                if (array[i] != null)
                    result.Add(array[i]);
            return result;
        }

        private static void SetOptions(S1UICustomization.CharacterCustomizationCategory category, List<S1UICustomization.CharacterCustomizationOption> options)
        {
#if (IL2CPPMELON)
            category.options = new Il2CppReferenceArray<S1UICustomization.CharacterCustomizationOption>(options.ToArray());
#else
            AccessTools.Field(typeof(S1UICustomization.CharacterCustomizationCategory), "options")
                .SetValue(category, options.ToArray());
#endif
        }
    }
}
