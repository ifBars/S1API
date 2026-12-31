#if (IL2CPPMELON)
using S1Root = Il2CppScheduleOne;
using S1UIShop = Il2CppScheduleOne.UI.Shop;
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using Il2CppInterop.Runtime;
#elif MONOMELON
using S1Root = ScheduleOne;
using S1UIShop = ScheduleOne.UI.Shop;
using S1ItemFramework = ScheduleOne.ItemFramework;
using System;
#endif

using System.Reflection;
using UnityEngine;
using S1API.Items;
using S1API.Logging;
using S1API.Shops;

namespace S1API.Internal.Shops
{
    /// <summary>
    /// INTERNAL: Handles low-level shop integration including UI creation and event hookup.
    /// This class abstracts away runtime-specific differences and reflection-based method invocation.
    /// </summary>
    internal static class ShopIntegration
    {
        private static readonly Log Logger = new Log("ShopIntegration");

#if MONOMELON
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly FieldInfo? ListingUIField =
            typeof(S1UIShop.ShopInterface).GetField(
                "listingUI",
                InstanceMemberFlags);

        private static readonly FieldInfo? ListingPanelField =
            typeof(S1UIShop.ShopInterface).GetField(
                "listingPanel",
                InstanceMemberFlags);
#endif

        /// <summary>
        /// Adds an item to a shop with full UI creation and event binding.
        /// </summary>
        internal static bool AddItemToShop(Shop shop, ItemDefinition item, float? customPrice)
        {
            if (shop?.S1ShopInterface == null || item?.S1ItemDefinition == null)
                return false;

            S1ItemFramework.StorableItemDefinition? storableDefinition =
                (item as global::S1API.Items.Storable.StorableItemDefinition)?.S1StorableItemDefinition;

#pragma warning disable CS0618 // Keep the obsolete wrapper functional during its migration window.
            storableDefinition ??= (item as StorableItemDefinition)?.S1StorableItemDefinition;
#pragma warning restore CS0618

            if (storableDefinition == null)
            {
                Logger.Warning($"Item '{item.ID}' is not storable and cannot be sold in shops.");
                return false;
            }

            try
            {
                var listing = CreateListing(item, storableDefinition, customPrice);
                shop.S1ShopInterface.Listings.Add(listing);
                listing.Initialize(shop.S1ShopInterface);
                CreateListingUI(shop.S1ShopInterface, listing);

                return true;
            }
            catch (System.Exception ex)
            {
                Logger.Error($"Failed to add item '{item.ID}' to shop '{shop.Name}': {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Removes an item from a shop.
        /// </summary>
        internal static bool RemoveItemFromShop(Shop shop, string itemId)
        {
            if (shop?.S1ShopInterface == null || string.IsNullOrEmpty(itemId))
                return false;

            try
            {
                S1UIShop.ShopListing? listingToRemove = null;

                // Find the listing
                foreach (var listing in shop.S1ShopInterface.Listings)
                {
                    if (listing?.Item?.ID == itemId)
                    {
                        listingToRemove = listing;
                        break;
                    }
                }

                if (listingToRemove == null)
                    return false;

                // Remove from listings
                shop.S1ShopInterface.Listings.Remove(listingToRemove);

                // Clean up UI if it exists
                RemoveListingUI(shop.S1ShopInterface, listingToRemove);

                return true;
            }
            catch (System.Exception ex)
            {
                Logger.Error($"Failed to remove item '{itemId}' from shop '{shop.Name}': {ex.Message}");
                return false;
            }
        }

        private static S1UIShop.ShopListing CreateListing(
            ItemDefinition item,
            S1ItemFramework.StorableItemDefinition storableDefinition,
            float? customPrice)
        {
            var listing = new S1UIShop.ShopListing
            {
                Item = storableDefinition,
                name = item.Name
            };

            // Note: Custom pricing would require modifying the item definition
            if (customPrice.HasValue && customPrice.Value != storableDefinition.BasePurchasePrice)
            {
                Logger.Warning($"Custom price override requested but not fully supported. Using item's BasePurchasePrice.");
            }

            return listing;
        }

        private static void CreateListingUI(S1UIShop.ShopInterface shop, S1UIShop.ShopListing listing)
        {
            if (shop.ListingUIPrefab == null || shop.ListingContainer == null)
            {
                Logger.Warning($"Shop '{shop.ShopName}' missing UI prefab or container");
                return;
            }

            // Instantiate the UI prefab
            var uiObject = UnityEngine.Object.Instantiate(
                shop.ListingUIPrefab.gameObject,
                shop.ListingContainer
            );

            var listingUI = uiObject.GetComponent<S1UIShop.ListingUI>();
            if (listingUI == null)
            {
                Logger.Error("Failed to get ListingUI component from instantiated prefab");
                UnityEngine.Object.Destroy(uiObject);
                return;
            }

            // Initialize the UI with the listing
            listingUI.Initialize(listing);

            // Bind events - runtime-specific implementation
            BindListingUIEvents(shop, listingUI);

            // Add to shop's internal UI list
            AddToListingUICollection(shop, listingUI);
            AddToListingPanel(shop, listingUI);
        }

        private static void BindListingUIEvents(S1UIShop.ShopInterface shop, S1UIShop.ListingUI listingUI)
        {
#if IL2CPPMELON
            listingUI.onAddItem = Il2CppSystem.Delegate.Combine(
                listingUI.onAddItem,
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(
                    global::S1API.Internal.Lifecycle.SceneReferences.Relay(() => shop.AddItem(listingUI))))
                .Cast<Il2CppSystem.Action>();
            listingUI.onRemoveItem = Il2CppSystem.Delegate.Combine(
                listingUI.onRemoveItem,
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(
                    global::S1API.Internal.Lifecycle.SceneReferences.Relay(() => shop.RemoveItem(listingUI))))
                .Cast<Il2CppSystem.Action>();
            listingUI.onSetAmount = Il2CppSystem.Delegate.Combine(
                listingUI.onSetAmount,
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action<int>>(
                    global::S1API.Internal.Lifecycle.SceneReferences.Relay<int>(
                        amount => shop.SetAmount(listingUI, amount))))
                .Cast<Il2CppSystem.Action<int>>();
            listingUI.onAdjustAmount = Il2CppSystem.Delegate.Combine(
                listingUI.onAdjustAmount,
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action<int>>(
                    global::S1API.Internal.Lifecycle.SceneReferences.Relay<int>(
                        amount => shop.AdjustAmount(listingUI, amount))))
                .Cast<Il2CppSystem.Action<int>>();
            listingUI.hoverStart = Il2CppSystem.Delegate.Combine(
                listingUI.hoverStart,
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(
                    global::S1API.Internal.Lifecycle.SceneReferences.Relay(() => shop.EntryHovered(listingUI))))
                .Cast<Il2CppSystem.Action>();
            listingUI.hoverEnd = Il2CppSystem.Delegate.Combine(
                listingUI.hoverEnd,
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(
                    global::S1API.Internal.Lifecycle.SceneReferences.Relay(() => shop.EntryUnhovered())))
                .Cast<Il2CppSystem.Action>();
#else
            listingUI.onAddItem = (Action)System.Delegate.Combine(
                listingUI.onAddItem,
                (Action)(() => shop.AddItem(listingUI)));
            listingUI.onRemoveItem = (Action)System.Delegate.Combine(
                listingUI.onRemoveItem,
                (Action)(() => shop.RemoveItem(listingUI)));
            listingUI.onSetAmount = (Action<int>)System.Delegate.Combine(
                listingUI.onSetAmount,
                (Action<int>)(amount => shop.SetAmount(listingUI, amount)));
            listingUI.onAdjustAmount = (Action<int>)System.Delegate.Combine(
                listingUI.onAdjustAmount,
                (Action<int>)(amount => shop.AdjustAmount(listingUI, amount)));

            MethodInfo? entryHoveredMethod =
                GetShopMethod(
                    "EntryHovered",
                    new[] { typeof(S1UIShop.ListingUI) });
            MethodInfo? entryUnhoveredMethod =
                GetShopMethod("EntryUnhovered", Type.EmptyTypes);

            if (entryHoveredMethod == null || entryUnhoveredMethod == null)
            {
                Logger.Warning(
                    $"Shop '{shop.ShopName}' is missing one or more hover-detail methods.");
                return;
            }

            listingUI.hoverStart = (Action)System.Delegate.Combine(
                listingUI.hoverStart,
                (Action)(() => entryHoveredMethod.Invoke(shop, new object[] { listingUI }))
            );

            listingUI.hoverEnd = (Action)System.Delegate.Combine(
                listingUI.hoverEnd,
                (Action)(() => entryUnhoveredMethod.Invoke(shop, null))
            );
#endif
        }

        private static void AddToListingUICollection(S1UIShop.ShopInterface shop, S1UIShop.ListingUI listingUI)
        {
            try
            {
#if IL2CPPMELON
                shop.listingUI.Add(listingUI);
#else
                GetListingUIList(shop)?.Add(listingUI);
#endif
            }
            catch (System.Exception ex)
            {
                Logger.Warning($"Could not add ListingUI to shop's internal collection: {ex.Message}");
            }
        }

        private static void AddToListingPanel(
            S1UIShop.ShopInterface shop,
            S1UIShop.ListingUI listingUI)
        {
            try
            {
#if IL2CPPMELON
                shop.listingPanel?.AddSelectable(listingUI.Selectable);
#else
                GetListingPanel(shop)?.AddSelectable(listingUI.Selectable);
#endif
            }
            catch (System.Exception ex)
            {
                Logger.Warning(
                    $"Could not add ListingUI to the shop navigation panel: {ex.Message}");
            }
        }

        /// <summary>
        /// Refreshes the icon for an item in all shop listings that display it.
        /// </summary>
        internal static int RefreshItemIconInShops(ItemDefinition item)
        {
            if (item?.S1ItemDefinition == null)
                return 0;

            int updatedCount = 0;

            try
            {
                var shops = ShopManager.GetAllShops();
                foreach (var shop in shops)
                {
                    if (shop?.S1ShopInterface == null)
                        continue;

                    // Find all listings for this item
                    foreach (var listing in shop.S1ShopInterface.Listings)
                    {
                        if (listing?.Item?.ID == item.ID)
                        {
                            // Update the icon in all ListingUI instances for this listing
                            updatedCount += UpdateListingUIcons(shop.S1ShopInterface, listing, item.Icon);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Logger.Error($"Failed to refresh item icon for '{item.ID}': {ex.Message}");
            }

            return updatedCount;
        }

        private static int UpdateListingUIcons(S1UIShop.ShopInterface shop, S1UIShop.ShopListing listing, Sprite newIcon)
        {
            if (newIcon == null)
                return 0;

            int updatedCount = 0;

            try
            {
#if IL2CPPMELON
                var listingUIList = shop.listingUI;
#else
                var listingUIList = GetListingUIList(shop);
#endif

                if (listingUIList != null)
                {
                    foreach (var listingUI in listingUIList)
                    {
                        if (listingUI?.Listing == listing &&
                            listingUI.Icon != null)
                        {
                            listingUI.Icon.sprite = newIcon;
                            updatedCount++;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Logger.Warning($"Could not update ListingUI icons: {ex.Message}");
            }

            return updatedCount;
        }

        private static void RemoveListingUI(S1UIShop.ShopInterface shop, S1UIShop.ShopListing listing)
        {
            try
            {
#if IL2CPPMELON
                var listingUIList = shop.listingUI;
#else
                var listingUIList = GetListingUIList(shop);
#endif

                if (listingUIList != null)
                {
                    for (int i = listingUIList.Count - 1; i >= 0; i--)
                    {
                        var ui = listingUIList[i];
                        if (ui?.Listing == listing)
                        {
#if IL2CPPMELON
                            shop.listingPanel?.RemoveSelectable(ui.Selectable);
#else
                            GetListingPanel(shop)?.RemoveSelectable(ui.Selectable);
#endif
                            if (ui.gameObject != null)
                                UnityEngine.Object.Destroy(ui.gameObject);
                            listingUIList.RemoveAt(i);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Logger.Warning($"Could not remove ListingUI from shop: {ex.Message}");
            }
        }

#if MONOMELON
        private static MethodInfo? GetShopMethod(
            string methodName,
            Type[] parameterTypes)
        {
            return typeof(S1UIShop.ShopInterface).GetMethod(
                methodName,
                InstanceMemberFlags,
                binder: null,
                types: parameterTypes,
                modifiers: null
            );
        }

        private static System.Collections.Generic.List<S1UIShop.ListingUI>?
            GetListingUIList(S1UIShop.ShopInterface shop)
        {
            return ListingUIField?.GetValue(shop) as
                System.Collections.Generic.List<S1UIShop.ListingUI>;
        }

        private static S1Root.UIPanel? GetListingPanel(
            S1UIShop.ShopInterface shop)
        {
            return ListingPanelField?.GetValue(shop) as S1Root.UIPanel;
        }
#endif
    }
}
