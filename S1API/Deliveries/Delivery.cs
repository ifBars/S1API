using S1API.GameAccess;
#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.Delivery;
#elif MONOMELON
using S1Delivery = ScheduleOne.Delivery;
#endif

using System;
using System.Collections.Generic;
using S1API.Property;
using S1API.Shops;
using S1API.Vehicles;

namespace S1API.Deliveries
{
    /// <summary>
    /// Provides read-only access to a currently active in-game delivery.
    /// </summary>
    /// <remarks>
    /// Scalar properties reflect the live delivery state. <see cref="Items"/> and
    /// <see cref="ToReceipt"/> return immutable snapshots.
    /// </remarks>
    public sealed class Delivery
    {
        internal Delivery(S1Delivery.DeliveryInstance delivery)
        {
            NativeDelivery = delivery ?? throw new ArgumentNullException(nameof(delivery));
        }

        /// <summary>
        /// INTERNAL: Gets the native delivery represented by this wrapper.
        /// </summary>
        internal S1Delivery.DeliveryInstance NativeDelivery { get; }

        /// <summary>
        /// Gets the game's delivery instance that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game delivery instance.</returns>
        [DirectGameAccess]
        public S1Delivery.DeliveryInstance ToS1() =>
            NativeDelivery;

        /// <summary>
        /// Gets the delivery's unique identifier.
        /// </summary>
        public string Id => NativeDelivery.DeliveryID ?? string.Empty;

        /// <summary>
        /// Gets the stable code of the shop that accepted the order, for example <c>dans_hardware</c>.
        /// </summary>
        /// <remarks>Game 0.4.8 replaced delivery store names with shop codes and converts older saves.</remarks>
        public string ShopCode => NativeDelivery.ShopCode ?? string.Empty;

        /// <summary>
        /// Gets the stable shop identifier that accepted the order.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 this is the shop code (for example <c>dans_hardware</c> rather than
        /// <c>Dan's Hardware</c>). Custom S1API supplier shops keep their previous value.
        /// </remarks>
        [Obsolete("Game 0.4.8 identifies shops by shop code. Use ShopCode instead; this returns the same value.", false)]
        public string StoreName => ShopCode;

        /// <summary>
        /// Gets the property code of the delivery destination.
        /// </summary>
        public string DestinationCode => NativeDelivery.DestinationCode ?? string.Empty;

        /// <summary>
        /// Gets the zero-based loading-dock index selected for the order.
        /// </summary>
        public int LoadingDockIndex => NativeDelivery.LoadingDockIndex;

        /// <summary>
        /// Gets the selected destination loading dock, or <see langword="null"/> while it is unavailable.
        /// </summary>
        /// <remarks>
        /// For a dock slot of <see cref="DeliveryRegistry.AddLoadingDock"/> whose dock does not exist, this is the
        /// slot's placeholder, with <see cref="global::S1API.Deliveries.LoadingDock.IsDestroyed"/> set.
        /// </remarks>
        public LoadingDock? LoadingDock
        {
            get
            {
                try
                {
                    var loadingDock = NativeDelivery.LoadingDock;
                    return loadingDock == null
                        ? null
                        : global::S1API.Deliveries.LoadingDock.Wrap(loadingDock);
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Gets the wrapped destination property, or <see langword="null"/> while it is unavailable.
        /// </summary>
        public PropertyWrapper? Destination
        {
            get
            {
                try
                {
                    var destination = NativeDelivery.Destination;
                    return destination == null ? null : new PropertyWrapper(destination);
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Gets the delivery's current lifecycle state.
        /// </summary>
        public DeliveryStatus Status => (DeliveryStatus)(int)NativeDelivery.Status;

        /// <summary>
        /// Gets the remaining in-game minutes before arrival.
        /// </summary>
        public int MinutesUntilArrival => NativeDelivery.TimeUntilArrival;

        /// <summary>
        /// Gets an immutable snapshot of the currently ordered items.
        /// </summary>
        public IReadOnlyList<DeliveryItem> Items
            => DeliveryItem.Snapshot(NativeDelivery.Items);

        /// <summary>
        /// Gets the shop associated with this delivery, or <see langword="null"/> while it is unavailable.
        /// </summary>
        public Shop? Shop => DeliveryRegistry.ResolveShop(ShopCode);

        /// <summary>
        /// Gets the active delivery vehicle, or <see langword="null"/> until the delivery has arrived.
        /// </summary>
        public LandVehicle? ActiveVehicle
        {
            get
            {
                var nativeVehicle = NativeDelivery.ActiveVehicle?.Vehicle;
                return nativeVehicle == null ? null : new LandVehicle(nativeVehicle);
            }
        }

        /// <summary>
        /// Creates an immutable receipt snapshot of the current delivery.
        /// </summary>
        public DeliveryReceipt ToReceipt() => new DeliveryReceipt(NativeDelivery);
    }
}
