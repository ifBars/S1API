#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
#elif MONOMELON
using S1Delivery = ScheduleOne.Delivery;
using S1DevUtilities = ScheduleOne.DevUtilities;
#endif

using System;
using System.Collections.Generic;

namespace S1API.Deliveries
{
    /// <summary>
    /// An immutable snapshot of delivery order details.
    /// </summary>
    public sealed class DeliveryReceipt
    {
        private readonly IReadOnlyList<DeliveryItem> items;

        internal DeliveryReceipt(S1Delivery.DeliveryReceipt receipt)
            : this(
                receipt?.DeliveryID,
                receipt?.ShopCode,
                receipt?.DestinationCode,
                receipt?.LoadingDockIndex ?? -1,
                receipt?.Items)
        {
        }

        internal DeliveryReceipt(S1Delivery.DeliveryInstance delivery)
            : this(
                delivery?.DeliveryID,
                delivery?.ShopCode,
                delivery?.DestinationCode,
                delivery?.LoadingDockIndex ?? -1,
                delivery?.Items)
        {
        }

        private DeliveryReceipt(
            string? id,
            string? shopCode,
            string? destinationCode,
            int loadingDockIndex,
            IEnumerable<S1DevUtilities.StringIntPair>? nativeItems)
        {
            Id = id ?? string.Empty;
            ShopCode = shopCode ?? string.Empty;
            DestinationCode = destinationCode ?? string.Empty;
            LoadingDockIndex = loadingDockIndex;
            items = DeliveryItem.Snapshot(nativeItems);
        }

        /// <summary>
        /// Gets the delivery's unique identifier.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Gets the stable code of the shop that accepted the order, for example <c>dans_hardware</c>.
        /// </summary>
        /// <remarks>Game 0.4.8 replaced delivery store names with shop codes and converts older saves.</remarks>
        public string ShopCode { get; }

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
        public string DestinationCode { get; }

        /// <summary>
        /// Gets the zero-based loading-dock index selected for the order.
        /// </summary>
        public int LoadingDockIndex { get; }

        /// <summary>
        /// Gets an immutable snapshot of the ordered items.
        /// </summary>
        public IReadOnlyList<DeliveryItem> Items => items;
    }
}
