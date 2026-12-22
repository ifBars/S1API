using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1StationFramework = Il2CppScheduleOne.StationFramework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1StationFramework = ScheduleOne.StationFramework;
#endif

using System.Collections.Generic;
using UnityEngine;

namespace S1API.Stations
{
    /// <summary>
    /// Wrapper for a Chemistry Station recipe (<c>StationRecipe</c>).
    /// </summary>
    public sealed class ChemistryStationRecipe
    {
        internal S1StationFramework.StationRecipe S1StationRecipe { get; }

        /// <summary>
        /// Gets the game's station recipe that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game station recipe.</returns>
        [DirectGameAccess]
        public S1StationFramework.StationRecipe ToS1() =>
            this.S1StationRecipe;

        internal ChemistryStationRecipe(
            S1StationFramework.StationRecipe stationRecipe,
            string recipeId,
            string title,
            int cookTimeMinutes,
            ChemistryStationRecipeTemperature temperature,
            Color finalLiquidColor,
            ChemistryStationRecipeProduct product,
            IReadOnlyList<ChemistryStationRecipeIngredient> ingredients,
            QualityCalculationMethod qualityCalculationMethod,
            bool hasExplicitRecipeId)
        {
            S1StationRecipe = stationRecipe;
            RecipeID = recipeId;
            Title = title;
            CookTimeMinutes = cookTimeMinutes;
            Temperature = temperature;
            FinalLiquidColor = finalLiquidColor;
            Product = product;
            Ingredients = ingredients;
            QualityCalculationMethod = qualityCalculationMethod;
            HasExplicitRecipeId = hasExplicitRecipeId;
        }

        internal bool HasExplicitRecipeId { get; }

        /// <summary>
        /// Stable recipe identifier. This is the explicit namespaced ID supplied by the
        /// builder, or the legacy <c>"{quantity}x{productId}"</c> value when omitted.
        /// </summary>
        public string RecipeID { get; }

        /// <summary>
        /// Display title shown in the Chemistry Station UI.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Cook time in minutes.
        /// </summary>
        public int CookTimeMinutes { get; }
        
        /// <summary>
        /// Temperatures required by the recipe.
        /// </summary>
        public ChemistryStationRecipeTemperature Temperature { get; }

        /// <summary>
        /// UI liquid color for the final product.
        /// </summary>
        public Color FinalLiquidColor { get; }

        /// <summary>
        /// The product produced by this recipe.
        /// </summary>
        public ChemistryStationRecipeProduct Product { get; }

        /// <summary>
        /// Ingredient groups required by this recipe.
        /// Each group can have multiple acceptable item IDs (variants).
        /// </summary>
        public IReadOnlyList<ChemistryStationRecipeIngredient> Ingredients { get; }
        
        /// <summary>
        /// Calculation method used when determining resulting product's quality.
        /// </summary>
        public QualityCalculationMethod QualityCalculationMethod { get; }

        /// <summary>
        /// Whether the recipe is currently discovered and visible to the player.
        /// </summary>
        public bool IsDiscovered => S1StationRecipe.IsDiscovered;

        /// <summary>
        /// Whether the recipe is currently unlocked for use.
        /// </summary>
        public bool IsUnlocked => S1StationRecipe.Unlocked;

        /// <summary>
        /// Changes the local recipe discovery and unlock state.
        /// </summary>
        /// <param name="isDiscovered">Whether the recipe is visible to the player.</param>
        /// <param name="isUnlocked">Whether the recipe can be selected and started.</param>
        /// <remarks>
        /// Custom recipes are registered independently on every peer. Mods should apply
        /// progression-driven availability on each peer after its saved state has loaded.
        /// </remarks>
        public void SetAvailability(bool isDiscovered, bool isUnlocked)
        {
            S1StationRecipe.IsDiscovered = isDiscovered;
            S1StationRecipe.Unlocked = isUnlocked;
        }

        /// <summary>
        /// Returns the native product item definition.
        /// </summary>
        public S1ItemFramework.ItemDefinition? S1ProductItem => S1StationRecipe.Product?.Item;
    }

    /// <summary>
    /// Product specification for a Chemistry Station recipe.
    /// </summary>
    public sealed class ChemistryStationRecipeProduct
    {
        internal ChemistryStationRecipeProduct(string itemId, int quantity)
        {
            ItemId = itemId;
            Quantity = quantity;
        }

        /// <summary>
        /// Product item ID.
        /// </summary>
        public string ItemId { get; }

        /// <summary>
        /// Product quantity.
        /// </summary>
        public int Quantity { get; }
    }

    /// <summary>
    /// Ingredient group specification for a Chemistry Station recipe.
    /// </summary>
    public sealed class ChemistryStationRecipeIngredient
    {
        internal ChemistryStationRecipeIngredient(IReadOnlyList<string> itemIds, int quantity)
        {
            ItemIds = itemIds;
            Quantity = quantity;
        }

        /// <summary>
        /// Acceptable ingredient item IDs (variants).
        /// </summary>
        public IReadOnlyList<string> ItemIds { get; }

        /// <summary>
        /// Required quantity for this ingredient group.
        /// </summary>
        public int Quantity { get; }
    }

    /// <summary>
    /// Temperature ranges for the recipe, used mainly in the cooking minigame.
    /// </summary>
    public sealed class ChemistryStationRecipeTemperature
    {
        internal ChemistryStationRecipeTemperature(float cookTemperature, float tolerance)
        {
            CookTemperature = cookTemperature;
            CookTemperatureTolerance = tolerance;
        }
        
        /// <summary>
        /// Target cook temperature.
        /// </summary>
        public float CookTemperature { get; }
        
        /// <summary>
        /// Tolerance for cook temperature.
        /// </summary>
        public float CookTemperatureTolerance { get; }
        
        /// <summary>
        /// Lower bound of the acceptable cook temperature range (inclusive).
        /// Used in the minigame - lower values will not start the recipe.
        /// </summary>
        public float CookTemperatureLowerBound => CookTemperature - CookTemperatureTolerance;
        
        /// <summary>
        /// Upper bound of the acceptable cook temperature range (inclusive).
        /// Used in the minigame - higher values will cause the recipe to fail.
        /// </summary>
        public float CookTemperatureUpperBound => CookTemperature + CookTemperatureTolerance;
    }
}
