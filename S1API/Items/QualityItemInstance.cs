using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
#endif
using System;
using S1API.Internal.Utils;
using S1API.Products;

namespace S1API.Items
{
    /// <summary>
    /// Represents a quality item instance in the game world (usable item).
    /// Extends <see cref="ItemInstance"/> with quality information.
    /// </summary>
    [Obsolete("Use S1API.Items.Quality.QualityItemInstance instead")]
    public class QualityItemInstance : ItemInstance
    {
        /// <summary>
        /// INTERNAL: Reference to the in-game quality item instance.
        /// </summary>
        internal readonly S1ItemFramework.QualityItemInstance S1QualityInstance;

        /// <summary>
        /// Gets the game's quality item instance that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game quality item instance.</returns>
        [DirectGameAccess]
        public new S1ItemFramework.QualityItemInstance ToS1() =>
            this.S1QualityInstance;
        
        /// <summary>
        /// INTERNAL: Creates a QualityItemInstance wrapper.
        /// </summary>
        /// <param name="itemInstance">In-game quality item instance</param>
        internal QualityItemInstance(S1ItemFramework.QualityItemInstance itemInstance) : base(itemInstance)
        {
            S1QualityInstance = itemInstance;
        }
        
        /// <summary>
        /// The quality of this item.
        /// </summary>
        public Products.Quality Quality
        {
            get => (Products.Quality)S1QualityInstance.Quality;
            set => S1QualityInstance.Quality = (S1ItemFramework.EQuality)value;
        }
        
        /// <summary>
        /// The quality item definition (template) this instance was created from.
        /// </summary>
        public new QualityItemDefinition Definition =>
            new QualityItemDefinition(
                CrossType.As<S1ItemFramework.QualityItemDefinition>(S1QualityInstance.Definition));
    }
}
