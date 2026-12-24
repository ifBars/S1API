using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1Product = Il2CppScheduleOne.Product;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1Product = ScheduleOne.Product;
#endif

using S1API.Items;
using S1API.Internal.Utils;

namespace S1API.Items
{
    /// <summary>
    /// Represents an item instance in the game world (physical item you own).
    /// </summary>
    public class ItemInstance
    {
        /// <summary>
        /// INTERNAL: Reference to the in-game item instance.
        /// </summary>
        internal readonly S1ItemFramework.ItemInstance S1ItemInstance;

        /// <summary>
        /// INTERNAL: Creates an ItemInstance wrapper.
        /// </summary>
        /// <param name="itemInstance">In-game item instance</param>
        internal ItemInstance(S1ItemFramework.ItemInstance itemInstance) =>
            S1ItemInstance = itemInstance;

        /// <summary>
        /// Gets the game's item instance that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game item instance.</returns>
        [DirectGameAccess]
        public S1ItemFramework.ItemInstance ToS1() =>
            this.S1ItemInstance;

        /// <summary>
        /// Wraps a game item instance in the S1API wrapper for its type.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The result is a new wrapper of the type that <see cref="ItemSlotInstance.ItemInstance"/> returns for
        /// that instance: <see cref="Products.ProductInstance"/> for a product, <see cref="Money.CashInstance"/>
        /// for cash, and <see cref="ItemInstance"/> for anything else.
        /// </para>
        /// <para>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </para>
        /// </remarks>
        /// <param name="instance">The game item instance to wrap.</param>
        /// <returns>
        /// The wrapper, or <see langword="null"/> when <paramref name="instance"/> is <see langword="null"/>.
        /// </returns>
        [DirectGameAccess]
        public static ItemInstance? FromS1(S1ItemFramework.ItemInstance? instance) =>
            instance is null ? null : Wrap(instance);

        /// <summary>
        /// Wraps a game item instance in the S1API wrapper for its type.
        /// </summary>
        /// <param name="instance">The game item instance to wrap.</param>
        /// <returns>A new wrapper around <paramref name="instance"/>.</returns>
        internal static ItemInstance Wrap(S1ItemFramework.ItemInstance instance)
        {
            if (CrossType.Is(instance, out S1Product.ProductItemInstance productItemInstance))
                return new Products.ProductInstance(productItemInstance);

            if (CrossType.Is(instance, out S1ItemFramework.CashInstance cashInstance))
                return new Money.CashInstance(cashInstance);

            return new ItemInstance(instance);
        }

        // ====== Properties ======

        /// <summary>
        /// The definition (template) this instance was created from.
        /// </summary>
        public ItemDefinition Definition =>
            new ItemDefinition(S1ItemInstance.Definition);

        /// <summary>
        /// Current quantity of this item (stacks).
        /// </summary>
        public int Quantity
        {
            get => S1ItemInstance.Quantity;
            set => S1ItemInstance.SetQuantity(value);
        }

        /// <summary>
        /// Whether this instance is stackable (based on StackLimit).
        /// </summary>
        public bool IsStackable =>
            Definition.StackLimit > 1;
    }
}
