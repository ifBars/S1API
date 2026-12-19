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

        // Number of players with at least one handler per event, so the patches can skip the player lookup while
        // nobody listens. A wrapper dropped with handlers still attached keeps its count, which only costs a lookup.
        private static int _playersWithProductConsumedHandlers;
        private static int _playersWithEnterVehicleHandlers;
        private static int _playersWithExitingVehicleHandlers;
        private static int _playersWithExitVehicleHandlers;

        /// <summary>
        /// Called when this player consumes a product.
        /// </summary>
        /// <remarks>
        /// Raised on the peer where the player is the local player, when the game's consume call runs. It is not
        /// raised for a remote player. A handler that throws is logged and the other handlers still run.
        /// </remarks>
        public event Action<ProductInstance> OnProductConsumed
        {
            add => AddHandler(ref _productConsumedHandlers, value, ref _playersWithProductConsumedHandlers);
            remove => RemoveHandler(ref _productConsumedHandlers, value, ref _playersWithProductConsumedHandlers);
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
            add => AddHandler(ref _enterVehicleHandlers, value, ref _playersWithEnterVehicleHandlers);
            remove => RemoveHandler(ref _enterVehicleHandlers, value, ref _playersWithEnterVehicleHandlers);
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
            add => AddHandler(ref _exitVehicleHandlers, value, ref _playersWithExitVehicleHandlers);
            remove => RemoveHandler(ref _exitVehicleHandlers, value, ref _playersWithExitVehicleHandlers);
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
            add => AddHandler(ref _exitingVehicleHandlers, value, ref _playersWithExitingVehicleHandlers);
            remove => RemoveHandler(ref _exitingVehicleHandlers, value, ref _playersWithExitingVehicleHandlers);
        }

        internal static bool AnyProductConsumedHandlers => _playersWithProductConsumedHandlers > 0;

        internal static bool AnyEnterVehicleHandlers => _playersWithEnterVehicleHandlers > 0;

        internal static bool AnyExitingVehicleHandlers => _playersWithExitingVehicleHandlers > 0;

        internal static bool AnyExitVehicleHandlers => _playersWithExitVehicleHandlers > 0;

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

        private static void AddHandler<T>(ref Action<T>? handlers, Action<T>? value, ref int playersWithHandlers)
        {
            if (value == null)
                return;
            var had = handlers != null;
            handlers += value;
            if (!had)
                playersWithHandlers++;
        }

        private static void RemoveHandler<T>(ref Action<T>? handlers, Action<T>? value, ref int playersWithHandlers)
        {
            if (value == null || handlers == null)
                return;
            handlers -= value;
            if (handlers == null)
                playersWithHandlers--;
        }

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
