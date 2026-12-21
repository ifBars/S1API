using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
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
            S1ItemInstance;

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
