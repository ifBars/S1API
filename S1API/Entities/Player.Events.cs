using System;
using S1API.Internal.Entities;
using S1API.Products;
using S1API.Vehicles;

namespace S1API.Entities
{
    public partial class Player
    {
        private Action<ProductInstance>? _productConsumedHandlers;
        private Action<LandVehicle>? _enterVehicleHandlers;
        private Action<LandVehicle>? _exitingVehicleHandlers;
        private Action<LandVehicle>? _exitVehicleHandlers;

        /// <summary>
        /// Called when this player consumes a product.
        /// </summary>
        /// <remarks>
        /// Raised on the peer where the player is the local player, when the game's consume call runs. It is not
        /// raised for a remote player. A handler that throws is logged and the other handlers still run.
        /// </remarks>
        public event Action<ProductInstance> OnProductConsumed
        {
            add => _productConsumedHandlers += value;
            remove => _productConsumedHandlers -= value;
        }

        /// <summary>
        /// Called after this player entered a vehicle, with that vehicle.
        /// </summary>
        /// <remarks>
        /// Same name and argument as <see cref="NPC.OnEnterVehicle"/>. Raised for the local player when the game's enter
        /// call ran and for a remote player when the synced vehicle arrives on this peer. A handler that throws is
        /// logged and the other handlers still run.
        /// </remarks>
        public event Action<LandVehicle> OnEnterVehicle
        {
            add => _enterVehicleHandlers += value;
            remove => _enterVehicleHandlers -= value;
        }

        /// <summary>
        /// Called after this player left a vehicle, with the vehicle it left.
        /// </summary>
        /// <remarks>
        /// Same name and argument as <see cref="NPC.OnExitVehicle"/>. Raised for the local player when the game's exit
        /// call ran and for a remote player when the synced change arrives on this peer. A handler that throws is
        /// logged and the other handlers still run.
        /// </remarks>
        public event Action<LandVehicle> OnExitVehicle
        {
            add => _exitVehicleHandlers += value;
            remove => _exitVehicleHandlers -= value;
        }

        /// <summary>
        /// Called when this player is about to leave a vehicle, before the game moves the body to the exit point.
        /// </summary>
        /// <remarks>
        /// Raised for the local player only, before <see cref="OnExitVehicle"/>. A remote player's exit reaches this
        /// peer after the game moved the body, so it raises only <see cref="OnExitVehicle"/>. A handler that throws is
        /// logged and the other handlers still run.
        /// </remarks>
        public event Action<LandVehicle> OnExitingVehicle
        {
            add => _exitingVehicleHandlers += value;
            remove => _exitingVehicleHandlers -= value;
        }

        internal bool HasProductConsumedHandlers => _productConsumedHandlers != null;

        internal bool HasEnterVehicleHandlers => _enterVehicleHandlers != null;

        internal bool HasExitVehicleHandlers => _exitVehicleHandlers != null;

        internal bool HasExitingVehicleHandlers => _exitingVehicleHandlers != null;

        internal void RaiseProductConsumed(ProductInstance product)
        {
            var handlers = _productConsumedHandlers;
            if (handlers == null)
                return;
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{Name} consumed a product.");
            EntityEventInvoker.Invoke(handlers, product, nameof(OnProductConsumed), Name);
        }

        internal void RaiseEnterVehicle(LandVehicle vehicle) =>
            RaiseVehicleEvent(_enterVehicleHandlers, vehicle, nameof(OnEnterVehicle));

        internal void RaiseExitingVehicle(LandVehicle vehicle) =>
            RaiseVehicleEvent(_exitingVehicleHandlers, vehicle, nameof(OnExitingVehicle));

        internal void RaiseExitVehicle(LandVehicle vehicle) =>
            RaiseVehicleEvent(_exitVehicleHandlers, vehicle, nameof(OnExitVehicle));

        private void RaiseVehicleEvent(Action<LandVehicle>? handlers, LandVehicle vehicle, string eventName)
        {
            if (handlers == null)
                return;
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{Name} {eventName}.");
            EntityEventInvoker.Invoke(handlers, vehicle, eventName, Name);
        }
    }
}
