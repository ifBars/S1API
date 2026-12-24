#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1CoreItemFramework = Il2CppScheduleOne.Core.Items.Framework;
using S1Levelling = Il2CppScheduleOne.Levelling;
using S1Registry = Il2CppScheduleOne.Registry;
using S1StationFramework = Il2CppScheduleOne.StationFramework;
using S1Storage = Il2CppScheduleOne.Storage;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1CoreItemFramework = ScheduleOne.Core.Items.Framework;
using S1Levelling = ScheduleOne.Levelling;
using S1Registry = ScheduleOne.Registry;
using S1StationFramework = ScheduleOne.StationFramework;
using S1Storage = ScheduleOne.Storage;
#endif

using System;
using System.Collections.Generic;
using S1API.Logging;
using S1API.Products;
using UnityEngine;
using Object = UnityEngine.Object;
using S1API.Internal.Items;

namespace S1API.Items
{
    /// <summary>
    /// Builder for composing quality item definitions at runtime.
    /// Use fluent methods to configure item properties before calling <see cref="Build"/>
    /// </summary>
    [Obsolete("Use S1API.Items.Quality.QualityItemDefinitionBuilder instead")]
    public sealed class QualityItemDefinitionBuilder
    {
        private static readonly Log Logger = new Log("QualityItemDefinitionBuilder");
        private static readonly object StationItemGate = new object();
        private static readonly Dictionary<int, S1StationFramework.StationItem> StationItemCache = new Dictionary<int, S1StationFramework.StationItem>();
        private static readonly HashSet<int> WarnedStationItemModuleMissing = new HashSet<int>();
        private static GameObject? _stationItemRoot;

        private readonly S1ItemFramework.QualityItemDefinition _definition;
        private readonly GameObject _storedItemPlaceholder;
        private bool _hasCustomStoredItem;

        /// <summary>
        /// INTERNAL: Creates a new builder instance with a fresh QualityItemDefinition.
        /// Only QualityItemCreator can instantiate this.
        /// </summary>
        internal QualityItemDefinitionBuilder()
        {
            _definition = ScriptableObject.CreateInstance<S1ItemFramework.QualityItemDefinition>();
            
            // Set defaults
            _definition.StackLimit = 10;
            _definition.BasePurchasePrice = 10f;
            _definition.ResellMultiplier = 0.5f;
            _definition.Category = S1CoreItemFramework.EItemCategory.Tools;
            _definition.legalStatus = S1CoreItemFramework.ELegalStatus.Legal;
            _definition.AvailableInDemo = true;
            _definition.UsableInFilters = true;
            _definition.RequiresLevelToPurchase = false;
            _definition.RequiredRank = new S1Levelling.FullRank(S1Levelling.ERank.Street_Rat, 1);
            _definition.DefaultQuality = S1ItemFramework.EQuality.Standard;

            // Provide a minimal StoredItem placeholder so the field is never null in tooling/inspectors.
            _storedItemPlaceholder = new GameObject("S1API_DefaultStoredItem");
            _storedItemPlaceholder.SetActive(false);
            _storedItemPlaceholder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(_storedItemPlaceholder);
            var storedItemComponent = _storedItemPlaceholder.AddComponent<S1Storage.StoredItem>();
            _definition.StoredItem = storedItemComponent;
        }

        /// <summary>
        /// INTERNAL: Creates a builder instance initialized by cloning an existing quality item definition.
        /// Only QualityItemCreator can instantiate this.
        /// </summary>
        /// <param name="source"></param>
        internal QualityItemDefinitionBuilder(S1ItemFramework.QualityItemDefinition source)
        {
            _definition = ScriptableObject.CreateInstance<S1ItemFramework.QualityItemDefinition>();
            
            // Provide a minimal StoredItem placeholder so the field is never null in tooling/inspectors.
            _storedItemPlaceholder = new GameObject("S1API_DefaultStoredItem");
            _storedItemPlaceholder.SetActive(false);
            _storedItemPlaceholder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(_storedItemPlaceholder);
            var storedItemComponent = _storedItemPlaceholder.AddComponent<S1Storage.StoredItem>();
            _definition.StoredItem = storedItemComponent;
            
            CopyPropertiesFrom(source);
        }

        /// <summary>
        /// Sets the basic information for the item.
        /// </summary>
        /// <param name="id">Unique identifier for the item (e.g., "my_custom_item").</param>
        /// <param name="name">Display name shown in UI.</param>
        /// <param name="description">Item description shown in tooltips.</param>
        /// <param name="category">Item category for inventory organization.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        /// <remarks>
        /// Since game 0.4.8 the game localizes item text. S1API returns <paramref name="name"/> and
        /// <paramref name="description"/> from the native getters as given, so they do not change with the game
        /// language.
        /// </remarks>
        public QualityItemDefinitionBuilder WithBasicInfo(string id, string name, string description, ItemCategory category)
        {
            ItemDefinitionAccess.SetId(_definition, id);
            ItemDefinitionAccess.SetDisplayName(_definition, name);
            ItemDefinitionAccess.SetDescription(_definition, description);
            _definition.Category = (S1CoreItemFramework.EItemCategory)category;

            // Update the underlying ScriptableObject name for clarity in inspectors/debuggers.
            var displayName = string.IsNullOrEmpty(name) ? id : name;
            if (!string.IsNullOrEmpty(displayName))
            {
                _definition.name = displayName;
                if (_storedItemPlaceholder != null && !_hasCustomStoredItem)
                {
                    _storedItemPlaceholder.name = $"{displayName}_StoredItem";
                }
            }
            return this;
        }

        /// <summary>
        /// Sets the maximum stack size for this item.
        /// </summary>
        /// <param name="limit">Maximum quantity per inventory slot (1-999).</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithStackLimit(int limit)
        {
            _definition.StackLimit = Mathf.Clamp(limit, 1, 999);
            return this;
        }

        /// <summary>
        /// Sets the icon sprite displayed for this item in UI.
        /// </summary>
        /// <param name="icon">The sprite to use as the item icon.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithIcon(Sprite icon)
        {
            ItemDefinitionAccess.SetIcon(_definition, icon);
            return this;
        }

        /// <summary>
        /// Configures the economic properties of the item.
        /// </summary>
        /// <param name="basePurchasePrice">Base price when buying from shops.</param>
        /// <param name="resellMultiplier">Fraction of purchase price recovered when selling (0.0 to 1.0).</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithPricing(float basePurchasePrice, float resellMultiplier = 0.5f)
        {
            _definition.BasePurchasePrice = Mathf.Max(0f, basePurchasePrice);
            _definition.ResellMultiplier = Mathf.Clamp01(resellMultiplier);
            return this;
        }

        /// <summary>
        /// Sets the legal status of the item.
        /// </summary>
        /// <param name="status">Whether the item is legal or illegal.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithLegalStatus(LegalStatus status)
        {
            _definition.legalStatus = (S1CoreItemFramework.ELegalStatus)status;
            return this;
        }

        /// <summary>
        /// Attaches an equippable component to this item, allowing it to be equipped by the player.
        /// </summary>
        /// <param name="equippable">The equippable wrapper to attach.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithEquippable(Equippable equippable)
        {
            if (equippable != null)
            {
                _definition.Equippable = equippable.S1Equippable;
            }
            return this;
        }

        /// <summary>
        /// Assigns a custom StoredItem prefab for this definition.
        /// </summary>
        /// <param name="storedItemPrefab">Prefab containing a StoredItem component.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithStoredItem(GameObject storedItemPrefab)
        {
            if (storedItemPrefab == null)
                return this;

            var storedItem = storedItemPrefab.GetComponent<S1Storage.StoredItem>() ?? storedItemPrefab.AddComponent<S1Storage.StoredItem>();
            _definition.StoredItem = storedItem;
            _hasCustomStoredItem = true;
            return this;
        }

        /// <summary>
        /// Assigns a StationItem prefab to this item definition so it can be used as a station/minigame ingredient
        /// (e.g., Chemistry Station).
        /// </summary>
        /// <remarks>
        /// S1API clones and caches the prefab under a hidden <c>DontDestroyOnLoad</c> root by default.
        /// This avoids mutating shared prefabs and helps keep the reference stable across scene loads.
        /// </remarks>
        /// <param name="stationItemPrefab">A prefab GameObject that has a StationItem component.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown if <paramref name="stationItemPrefab"/> is null.</exception>
        /// <exception cref="System.ArgumentException">Thrown if <paramref name="stationItemPrefab"/> does not have a StationItem component.</exception>
        public QualityItemDefinitionBuilder WithStationItem(GameObject stationItemPrefab)
        {
            if (stationItemPrefab == null)
                throw new ArgumentNullException(nameof(stationItemPrefab));

            var stationItem = stationItemPrefab.GetComponent<S1StationFramework.StationItem>();
            if (stationItem == null)
                throw new ArgumentException("Station item prefab must have a StationItem component.", nameof(stationItemPrefab));

            var cached = GetOrCreateStationItemPrefab(stationItem);
            _definition.StationItem = cached;

            WarnIfStationItemMissingChemistryModules(cached);
            return this;
        }

        /// <summary>
        /// Clears the StationItem reference for this definition.
        /// </summary>
        public QualityItemDefinitionBuilder WithoutStationItem()
        {
            _definition.StationItem = null;
            return this;
        }

        /// <summary>
        /// Sets whether this item is available in the demo version of the game.
        /// </summary>
        /// <param name="available">True if available in demo, false otherwise.</param>
        /// <returns>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithDemoAvailability(bool available)
        {
            _definition.AvailableInDemo = available;
            return this;
        }

        /// <summary>
        /// Assigns a level requirement for purchasing this item in shops.
        /// </summary>
        /// <param name="rank">The required rank to purchase this item, or null to remove level requirement.</param>
        /// <returns>>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithRequiredRank(Leveling.FullRank? rank)
        {
            if (rank == null)
            {
                _definition.RequiresLevelToPurchase = false;
                return this;
            }
            _definition.RequiredRank = rank.Value.ToNative();
            _definition.RequiresLevelToPurchase = true;
            return this;
        }

        /// <summary>
        /// Assigns a default quality for this definition.
        /// </summary>
        /// <param name="quality">The default quality to assign to items of this definition.</param>
        /// <returns>>The builder instance for fluent chaining.</returns>
        public QualityItemDefinitionBuilder WithDefaultQuality(Products.Quality quality)
        {
            _definition.DefaultQuality = (S1ItemFramework.EQuality)quality;
            return this;
        }

        /// <summary>
        /// Builds the item definition, registers it with the game's registry, and returns a wrapper.
        /// </summary>
        /// <returns>A wrapper around the created storable item definition.</returns>
        public QualityItemDefinition Build()
        {
            if (string.IsNullOrWhiteSpace(_definition.ID))
                throw new ArgumentException("Item ID cannot be null, empty, or whitespace.", nameof(_definition.ID));
            if (!_hasCustomStoredItem && _definition.StoredItem != null)
            {
                // Ensure placeholder naming stays in sync after late changes.
                if (!string.IsNullOrEmpty(_definition.Name) && _storedItemPlaceholder != null)
                {
                    _storedItemPlaceholder.name = $"{_definition.Name}_StoredItem";
                }
            }

            // Register with the game's registry
            S1Registry.Instance.AddToRegistry(_definition);

            // Return wrapper
            return new QualityItemDefinition(_definition);
        }

        /// <summary>
        /// INTERNAL: Builds and returns the raw game item definition without registering.
        /// Used internally by S1API. Modders should use <see cref="Build"/> instead.
        /// </summary>
        internal S1ItemFramework.QualityItemDefinition BuildInternal()
        {
            return _definition;
        }

        /// <summary>
        /// Copies all properties from a source StorableItemDefinition to the current definition.
        /// </summary>
        /// <param name="source">The source definition to copy properties from.</param>
        private void CopyPropertiesFrom(S1ItemFramework.QualityItemDefinition source)
        {
            if (source == null) return;
            
            // Basic ItemDefinition properties
            ItemDefinitionAccess.CopyText(_definition, source);
            _definition.Category = source.Category;
            _definition.StackLimit = source.StackLimit;
            _definition.AvailableInDemo = source.AvailableInDemo;
            _definition.UsableInFilters = source.UsableInFilters;
            ItemDefinitionAccess.SetIcon(_definition, source.Icon);
            _definition.legalStatus = source.legalStatus;
            _definition.PickpocketDifficultyMultiplier = source.PickpocketDifficultyMultiplier;
            _definition.CombatUtility = source.CombatUtility;

            // StorableItemDefinition properties
            _definition.BasePurchasePrice = source.BasePurchasePrice;
            _definition.ResellMultiplier = source.ResellMultiplier;
            _definition.ShopCategories = source.ShopCategories;
            _definition.RequiresLevelToPurchase = source.RequiresLevelToPurchase;
            _definition.RequiredRank = source.RequiredRank;
            _definition.StoredItem = source.StoredItem != null ? source.StoredItem : _definition.StoredItem;
            _definition.StationItem = source.StationItem;
            _definition.Equippable = source.Equippable;
            _definition.DefaultQuality = source.DefaultQuality;
            _definition.CustomItemUI = source.CustomItemUI;
        }

        private static S1StationFramework.StationItem GetOrCreateStationItemPrefab(S1StationFramework.StationItem stationItemPrefab)
        {
            var id = stationItemPrefab.GetInstanceID();

            lock (StationItemGate)
            {
                if (StationItemCache.TryGetValue(id, out var cached) && cached != null)
                    return cached;

                var root = GetStationItemRoot();

                // Clone + cache (final decision): keep a stable hidden prefab reference across scene loads.
                var clone = Object.Instantiate(stationItemPrefab, root.transform);
                clone.gameObject.hideFlags = HideFlags.HideAndDontSave;
                clone.name = $"{stationItemPrefab.name}_S1API_StationItem";

                // Keep the cache far away from gameplay so it doesn't interfere with scenes.
                clone.transform.position = root.transform.position;

                StationItemCache[id] = clone;
                return clone;
            }
        }

        private static GameObject GetStationItemRoot()
        {
            if (_stationItemRoot != null)
                return _stationItemRoot;

            lock (StationItemGate)
            {
                if (_stationItemRoot != null)
                    return _stationItemRoot;

                var root = new GameObject("S1API_StationItemCache");
                root.hideFlags = HideFlags.HideAndDontSave;
                Object.DontDestroyOnLoad(root);

                // Keep the root inactive so cached station-item clones behave like prefab assets: their
                // scripts never run outside a station. Object.Instantiate preserves each clone's own
                // activeSelf, so station instances are still active once parented under an active station.
                root.SetActive(false);
                root.transform.position = new Vector3(0f, -10000f, 0f);

                _stationItemRoot = root;
                return root;
            }
        }

        private static void WarnIfStationItemMissingChemistryModules(S1StationFramework.StationItem stationItemPrefab)
        {
            if (stationItemPrefab == null)
                return;

            var id = stationItemPrefab.GetInstanceID();

            lock (StationItemGate)
            {
                if (!WarnedStationItemModuleMissing.Add(id))
                    return;
            }

            try
            {
                var hasIngredientModule = stationItemPrefab.GetComponentInChildren<S1StationFramework.IngredientModule>(true) != null;
                var hasPourableModule = stationItemPrefab.GetComponentInChildren<S1StationFramework.PourableModule>(true) != null;

                if (hasIngredientModule || hasPourableModule)
                    return;

                Logger.Warning(
                    $"[S1API] StationItem prefab '{stationItemPrefab.name}' does not contain an IngredientModule or PourableModule. " +
                    "Chemistry station tasks may log errors or skip this ingredient at runtime.");
            }
            catch
            {
                // best-effort warning only
            }
        }
    }
}
