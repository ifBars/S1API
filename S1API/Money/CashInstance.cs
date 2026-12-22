using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
#endif

using S1API.Internal.Utils;
using S1API.Items;
using UnityEngine;

namespace S1API.Money
{
    /// <summary>
    /// Represents an instance of cash within the game.
    /// </summary>
    public class CashInstance : ItemInstance
    {
        /// <summary>
        /// INTERNAL: The reference to the instanced cash in-game.
        /// </summary>
        internal S1ItemFramework.CashInstance S1CashInstance =>
            CrossType.As<S1ItemFramework.CashInstance>(S1ItemInstance);

        /// <summary>
        /// Gets the game's cash instance that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game cash instance.</returns>
        [DirectGameAccess]
        public new S1ItemFramework.CashInstance ToS1() =>
            this.S1CashInstance;

        /// <summary>
        /// INTERNAL: Creates an instance of cash from the in-game item instance.
        /// </summary>
        /// <param name="itemInstance"></param>
        internal CashInstance(S1ItemFramework.ItemInstance itemInstance) : base(itemInstance) { }

        /// <summary>
        /// Adds to the quantity of cash for this instance.
        /// NOTE: Supports negative numbers to remove.
        /// </summary>
        /// <param name="amount">Quantity to set the cash to.</param>
        public void AddQuantity(float amount) =>
            S1CashInstance.SetBalance(Mathf.Clamp(S1CashInstance.Balance + amount, 0, float.MaxValue));

        /// <summary>
        /// Sets the quantity of cash for this instance.
        /// </summary>
        /// <param name="newQuantity">Quantity to set the cash to.</param>
        public void SetQuantity(float newQuantity) =>
            S1CashInstance.SetBalance(newQuantity);
    }
}
