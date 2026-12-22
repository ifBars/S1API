using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
#endif
using System;
using S1API.Products;

namespace S1API.Items
{
    /// <summary>
    /// Represents a quality item definition that can be consumed or used in recipes
    /// Extends <see cref="StorableItemDefinition"/> with quality-specific properties.
    /// </summary>
    /// <remarks>
    /// Use <see cref="QualityItemCreator"/>
    /// </remarks>
    [Obsolete("Use S1API.Items.Quality.QualityItemDefinition instead")]
    public class QualityItemDefinition : StorableItemDefinition
    {
        /// <summary>
        /// INTERNAL: Wraps an existing native quality item definition.
        /// </summary>
        internal QualityItemDefinition(S1ItemFramework.QualityItemDefinition definition) : base(definition)
        {
            S1QualityDefinition = definition;
        }
        
        /// <summary>
        /// INTERNAL: The underlying S1 quality item definition instance.
        /// </summary>
        internal S1ItemFramework.QualityItemDefinition S1QualityDefinition { get; }

        /// <summary>
        /// Gets the game's quality item definition that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game quality item definition.</returns>
        [DirectGameAccess]
        public new S1ItemFramework.QualityItemDefinition ToS1() =>
            this.S1QualityDefinition;

        /// <summary>
        /// Creates a quality item instance from this definition using the default quality.
        /// </summary>
        /// <param name="quantity">The quantity to apply to the created instance.</param>
        /// <returns>A quality item instance using this definition's default quality.</returns>
        public override ItemInstance CreateInstance(int quantity = 1) => CreateInstance(quantity, DefaultQuality);
        
        /// <summary>
        /// Creates a quality item instance from this definition with the specified quality.
        /// </summary>
        /// <param name="quality">The quality to apply to the created instance.</param>
        /// <returns>A quality item instance using the specified quality.</returns>
        public QualityItemInstance CreateInstance(Products.Quality quality) => CreateInstance(1, quality);
        
        /// <summary>
        /// Creates a quality item instance from this definition with the specified quantity and quality.
        /// </summary>
        /// <param name="quantity">The quantity to apply to the created instance.</param>
        /// <param name="quality">The quality to apply to the created instance.</param>
        /// <returns>A quality item instance using the specified quantity and quality.</returns>
        public QualityItemInstance CreateInstance(int quantity, Products.Quality quality) =>
            new QualityItemInstance(new S1ItemFramework.QualityItemInstance(
                S1QualityDefinition,
                quantity,
                (S1ItemFramework.EQuality)quality));

        /// <summary>
        /// The default quality for this item.
        /// </summary>
        public Products.Quality DefaultQuality
        {
            get => (Products.Quality)S1QualityDefinition.DefaultQuality;
            set => S1QualityDefinition.DefaultQuality = (S1ItemFramework.EQuality)value;
        }
    }
}