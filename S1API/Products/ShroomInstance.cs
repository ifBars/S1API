using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Product = Il2CppScheduleOne.Product;
#elif MONOMELON
using S1Product = ScheduleOne.Product;
#endif

using S1API.Internal.Utils;
using S1API.Items;

namespace S1API.Products
{
    /// <summary>
    /// Represents an instance of a mushroom (shroom) product.
    /// </summary>
    /// <remarks>
    /// Mushroom products can have psychedelic visual effects when consumed by players.
    /// This class extends ProductInstance to provide shroom-specific functionality.
    /// </remarks>
    public sealed class ShroomInstance : ProductInstance
    {
        /// <summary>
        /// INTERNAL: Strongly typed access to the underlying shroom instance.
        /// </summary>
        internal S1Product.ShroomInstance S1ShroomInstance =>
            CrossType.As<S1Product.ShroomInstance>(S1ItemInstance);

        /// <summary>
        /// Gets the game's shroom instance that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game shroom instance.</returns>
        [DirectGameAccess]
        public new S1Product.ShroomInstance ToS1() =>
            this.S1ShroomInstance;

        /// <summary>
        /// Represents an instance of a mushroom product.
        /// </summary>
        /// <param name="shroomInstance">The underlying game shroom instance to wrap.</param>
        internal ShroomInstance(S1Product.ShroomInstance shroomInstance)
            : base(shroomInstance)
        {
        }

        /// <summary>
        /// Gets the shroom-specific definition for this instance.
        /// </summary>
        public new ShroomDefinition Definition =>
            new ShroomDefinition(CrossType.As<S1Product.ShroomDefinition>(S1ShroomInstance.Definition));

        /// <summary>
        /// Gets the display name of the shroom instance.
        /// Automatically pluralizes "Shroom" to "Shrooms" when quantity is greater than 1.
        /// </summary>
        public string Name =>
            S1ShroomInstance.Name;
    }
}

