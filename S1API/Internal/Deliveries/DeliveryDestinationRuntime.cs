#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1DeliveryUi = Il2CppScheduleOne.UI.Phone.Delivery;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using S1GameTime = Il2CppScheduleOne.GameTime;
using S1Money = Il2CppScheduleOne.Money;
using S1Property = Il2CppScheduleOne.Property;
using S1PropertyList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Property.Property>;
using Il2CppFishNet;
using S1TMP = Il2CppTMPro;
#elif MONOMELON
using S1Delivery = ScheduleOne.Delivery;
using S1DeliveryUi = ScheduleOne.UI.Phone.Delivery;
using S1DevUtilities = ScheduleOne.DevUtilities;
using S1GameTime = ScheduleOne.GameTime;
using S1Money = ScheduleOne.Money;
using S1Property = ScheduleOne.Property;
using S1PropertyList = System.Collections.Generic.List<ScheduleOne.Property.Property>;
using FishNet;
using S1TMP = TMPro;
using HarmonyLib;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using S1API.Deliveries;
using S1API.Lifecycle;
using S1API.Logging;
using S1API.Property;
using UnityEngine;

namespace S1API.Internal.Deliveries
{
    /// <summary>
    /// Mod-registered delivery destinations, loading docks and arrival holds.
    /// </summary>
    /// <remarks>
    /// Vanilla stores a delivery's dock as an index into <c>Property.LoadingDocks</c> and reads that array without a
    /// bounds check. S1API docks therefore sit after the property's own docks, one slot per registration in
    /// registration order, and a slot whose dock does not exist holds an inactive placeholder so later indexes do
    /// not move.
    /// <para>
    /// Arrival holds and missing docks go through the host's <c>DeliveryManager.IsLoadingBayFree</c> check: while it
    /// answers "busy" the delivery stays in the vanilla "waiting" state, which the game syncs, saves and retries every
    /// game minute. The only other arrival path is a delivery that was saved as arrived; when its dock is missing on
    /// load, <see cref="DeferArrival"/> turns it into a waiting delivery.
    /// </para>
    /// </remarks>
    internal static class DeliveryDestinationRuntime
    {
        /// <summary>
        /// Game minutes a delivery may wait for S1API (an arrival hold or a missing dock) before the fallback runs:
        /// holds stop applying to it, and a delivery whose dock is still missing goes to the property's first own
        /// dock, or is cancelled and refunded when the property has none.
        /// </summary>
        /// <remarks>
        /// The wait is counted in game minutes played since the delivery first waited in the loaded scene. The start
        /// is not saved, so loading a save starts the count again: the fallback runs after one game day of play, not
        /// one game day after the order started waiting.
        /// </remarks>
        internal const int FallbackMinutes = 24 * 60;

        private static readonly Log Logger = new Log("DeliveryDestinations");
        private static readonly List<DestinationEntry> Destinations = new List<DestinationEntry>();
        private static readonly List<DockEntry> Docks = new List<DockEntry>();
        private static readonly List<HoldEntry> Holds = new List<HoldEntry>();
        private static readonly HashSet<string> Offered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);
        // Dock layout per property object of the loaded scene, keyed by instance ID.
        private static readonly Dictionary<int, DockLayout> Layouts = new Dictionary<int, DockLayout>();
        // Instance IDs of the placeholder docks S1API created in the loaded scene.
        private static readonly HashSet<int> PlaceholderIds = new HashSet<int>();
        // Game minute at which S1API first kept a due delivery waiting, by delivery ID (host only). Not saved: it is
        // cleared with the scene, so the fallback counts one game day of play after each load.
        private static readonly Dictionary<string, int> WaitingSince = new Dictionary<string, int>(StringComparer.Ordinal);
        // Deliveries saved as arrived whose dock was missing on load: their van already holds the saved items (host).
        private static readonly HashSet<string> VanFilled = new HashSet<string>(StringComparer.Ordinal);
        // Arrivals a client received for a dock that does not exist on that client yet.
        private static readonly Dictionary<string, S1Delivery.DeliveryInstance> ClientArrivals =
            new Dictionary<string, S1Delivery.DeliveryInstance>(StringComparer.Ordinal);
        // Dock registrations whose provider is running right now; a nested refresh does not ask them again.
        private static readonly HashSet<object> ProvidersRunning = new HashSet<object>();
        // Instance IDs of the dock dropdowns that already carry the S1API listener.
        private static readonly HashSet<int> ListenedDropdowns = new HashSet<int>();
        // Dock dropdown options as last shown, per delivery shop: option i (1-based) stands for dock index Docks[i - 1].
        private static readonly Dictionary<int, ShownDockList> ShownDocks = new Dictionary<int, ShownDockList>();
        // Registered destination codes in the order the delivery app listed them in its last refresh, per shop.
        private static readonly Dictionary<int, List<string>> ShownDestinations = new Dictionary<int, List<string>>();
        private static bool _lifecycleHooked;
        private static int _dockUiRefreshDepth;
        private static int _destinationUiRefreshDepth;
#if MONOMELON
        private static readonly MethodInfo? SetDeliveryStateMethod =
            AccessTools.Method(typeof(S1Delivery.DeliveryManager), "SetDeliveryState");
        private static readonly FieldInfo? ShopDestinationField =
            AccessTools.Field(typeof(S1DeliveryUi.DeliveryShop), "destinationProperty");
        private static readonly FieldInfo? ShopDockIndexField =
            AccessTools.Field(typeof(S1DeliveryUi.DeliveryShop), "loadingDockIndex");
#endif

        internal static int DestinationCount => Destinations.Count;
        internal static int DockCount => Docks.Count;
        internal static int HoldCount => Holds.Count;
        internal static bool LifecycleHookedForTesting => _lifecycleHooked;

        #region Registration

        internal static IDisposable AddDestination(PropertyWrapper property, Func<bool> available)
        {
            if (property == null) throw new ArgumentNullException(nameof(property));
            if (available == null) throw new ArgumentNullException(nameof(available));

            var entry = new DestinationEntry(property.InnerProperty, property.PropertyCode, available, OwnerOf(available));
            Destinations.Add(entry);
            EnsureLifecycleHook();
            Debug($"Delivery destination '{entry.Code}' registered by {entry.Owner}.");
            return new Registration(() =>
            {
                if (!Destinations.Remove(entry))
                    return;
                Offered.Remove(entry.Code);
                Debug($"Delivery destination '{entry.Code}' from {entry.Owner} removed.");
            });
        }

        internal static IDisposable AddLoadingDock(PropertyWrapper property, Func<Transform?> dock)
        {
            if (property == null) throw new ArgumentNullException(nameof(property));
            if (dock == null) throw new ArgumentNullException(nameof(dock));

            string code = property.PropertyCode ?? string.Empty;
            int slot = FreeSlot(Docks.Where(e => SameCode(e.Code, code)).Select(e => e.Slot));
            var entry = new DockEntry(code, dock, OwnerOf(dock), slot);
            Docks.Add(entry);
            EnsureLifecycleHook();
            Debug($"Loading dock provider for '{code}' registered by {entry.Owner}; it holds S1API dock slot {slot + 1} of the property.");
            AttachDocksFor(code);
            return new Registration(() =>
            {
                if (!Docks.Remove(entry))
                    return;
                Debug($"Loading dock provider for '{code}' from {entry.Owner} removed; slot {slot + 1} is free for the next registration.");
                AttachDocksFor(code);
            });
        }

        internal static IDisposable AddArrivalHold(Func<Delivery, bool> hold)
        {
            if (hold == null) throw new ArgumentNullException(nameof(hold));

            var entry = new HoldEntry(hold, OwnerOf(hold));
            Holds.Add(entry);
            EnsureLifecycleHook();
            Debug($"Delivery arrival hold registered by {entry.Owner}.");
            return new Registration(() =>
            {
                if (Holds.Remove(entry))
                    Debug($"Delivery arrival hold from {entry.Owner} removed.");
            });
        }

        internal static void Refresh(string why)
        {
            var codes = new HashSet<string>(Docks.Select(e => e.Code), StringComparer.OrdinalIgnoreCase);
            int attached = 0;
            foreach (string code in codes)
            {
                if (AttachDocksFor(code))
                    attached++;
            }

            Debug($"{why}: loading docks of {codes.Count} property(ies) refreshed, {attached} with a newly attached dock.");
        }

        /// <summary>
        /// The S1API dock slot a new registration of a property gets: the lowest slot no live registration of that
        /// property holds. Slots follow registration order, and a disposed registration frees its slot.
        /// </summary>
        internal static int FreeSlot(IEnumerable<int> taken)
        {
            var used = new HashSet<int>(taken);
            int slot = 0;
            while (used.Contains(slot))
                slot++;
            return slot;
        }

        #endregion

        #region Destination list

        /// <summary>DeliveryShop.RefreshDestinationUI prefix: the destination list built now is the one the player sees.</summary>
        internal static void BeginDestinationUiRefresh() => _destinationUiRefreshDepth++;

        /// <summary>DeliveryShop.RefreshDestinationUI finalizer.</summary>
        internal static void EndDestinationUiRefresh() => _destinationUiRefreshDepth = Math.Max(0, _destinationUiRefreshDepth - 1);

        /// <summary>
        /// DeliveryShop.GetPotentialDestinations postfix: appends the available registered destinations. Inside a
        /// destination refresh the availability checks run and the listed codes are kept for <paramref name="shop"/>
        /// in list order; a call outside it (vanilla maps a picked option through a second list) appends the same
        /// properties in the same order, so an availability change between the two lists does not move the pick.
        /// </summary>
        internal static void AppendDestinations(S1PropertyList? list, S1DeliveryUi.DeliveryShop? shop = null)
        {
            if (Destinations.Count == 0)
                return;
            if (list == null)
            {
                Warn("GetPotentialDestinations returned no list; registered delivery destinations were not added.");
                return;
            }

            int shopId = shop == null ? 0 : shop.GetInstanceID();
            if (shop != null && _destinationUiRefreshDepth == 0 && ShownDestinations.TryGetValue(shopId, out List<string>? shown))
            {
                ReplayDestinations(list, shown);
                return;
            }

            List<string>? record = null;
            if (shop != null && _destinationUiRefreshDepth > 0)
            {
                record = new List<string>();
                ShownDestinations[shopId] = record;
            }

            foreach (DestinationEntry entry in Destinations.ToArray())
            {
                S1Property.Property? property = entry.Resolve();
                if (property == null)
                {
                    WarnOnce("destination:" + entry.Code, $"Delivery destination '{entry.Code}' is registered but its property is not loaded; it is not offered.");
                    continue;
                }

                bool available;
                try
                {
                    available = entry.Available();
                }
                catch (Exception ex)
                {
                    Fail($"Availability check of delivery destination '{entry.Code}' from {entry.Owner} threw; it is not offered. {ex}");
                    continue;
                }

                if (!available)
                {
                    if (Offered.Remove(entry.Code))
                        Debug($"Delivery destination '{entry.Code}' is no longer offered.");
                    continue;
                }

                AttachDocksFor(entry.Code);
                // The availability check and the dock providers may have disposed this registration.
                if (!Destinations.Contains(entry))
                {
                    Debug($"Delivery destination '{entry.Code}' from {entry.Owner} was removed during its availability check; it is not offered.");
                    continue;
                }

                if (!Contains(list, entry.Code))
                {
                    list.Add(property);
                    record?.Add(entry.Code);
                }

                if (Offered.Add(entry.Code))
                    Debug($"Delivery destination '{entry.Code}' offered with {DockLength(property)} loading dock(s).");
            }
        }

        private static void ReplayDestinations(S1PropertyList list, List<string> shown)
        {
            foreach (string code in shown)
            {
                if (Contains(list, code))
                    continue;
                S1Property.Property? property = FindProperty(code);
                if (property != null)
                    list.Add(property);
                else
                    Debug($"Delivery destination '{code}' was listed but its property is gone; the pick list skips it.");
            }
        }

        #endregion

        #region Loading bay check and arrivals

        /// <summary>
        /// DeliveryManager.IsLoadingBayFree prefix (host, delivery tick): true when the bay must count as busy instead
        /// of being read. A missing dock (also an index past the array after a dock mod was removed) and an arrival
        /// hold on a due delivery to this dock count as busy, so the delivery waits through the vanilla "waiting"
        /// state. After <see cref="FallbackMinutes"/> of waiting, holds stop applying to that delivery, and a delivery
        /// whose dock is still missing goes to the property's first own dock (<see cref="Redirect"/>); only a property
        /// without an own dock cancels and refunds it.
        /// <para>
        /// Vanilla calls it only on the host. When other code calls it on a client, a missing dock still counts as
        /// busy, because vanilla would read past the array, but holds are not asked and no fallback runs: those
        /// change deliveries and money, which only the host may do.
        /// </para>
        /// </summary>
        internal static bool BlockBay(S1Delivery.DeliveryManager? manager, S1Property.Property? destination, int index)
        {
            string? code = destination == null ? null : destination.PropertyCode ?? string.Empty;
            if (code != null)
                AttachDocksFor(code);

            if (!IsHost())
                return destination == null || !DockExists(destination, index);

            List<S1Delivery.DeliveryInstance> due = DueAt(manager, code, index);
            if (destination == null || !DockExists(destination, index))
            {
                string where = code == null ? "an unloaded property" : $"'{code}'";
                WarnOnce("bay:" + (code ?? "?") + ":" + index,
                    $"Loading dock #{index + 1} of {where} does not exist; deliveries to it wait until it does, for at most {FallbackMinutes / 60} game hours.");
                foreach (S1Delivery.DeliveryInstance delivery in due)
                {
                    if (manager == null || !WaitedTooLong(delivery))
                        continue;
                    int own = destination == null ? -1 : FirstOwnDock(destination);
                    if (own >= 0)
                        Redirect(manager, delivery, own);
                    else
                        CancelAndRefund(manager, delivery);
                }

                // A redirected delivery checks its new dock in the next game minute, the way vanilla checks any bay.
                return true;
            }

            if (Warned.Remove("bay:" + code + ":" + index))
                Debug($"Loading dock #{index + 1} of '{code}' exists now.");

            bool held = false;
            foreach (S1Delivery.DeliveryInstance delivery in due)
            {
                string id = delivery.DeliveryID ?? string.Empty;
                string? by = Holds.Count == 0 ? null : AskHolds(new Delivery(delivery), id);
                if (by == null)
                {
                    WaitingSince.Remove(id);
                    continue;
                }

                if (WaitedTooLong(delivery))
                {
                    WarnOnce("expired:" + id,
                        $"Delivery {id} to '{code}' was held for {FallbackMinutes / 60} game hours ({by}); arrival holds no longer apply to it.");
                    continue;
                }

                Debug($"Delivery {id} to '{code}' dock #{index + 1} waits: {by}.");
                held = true;
            }

            // A hold callback may have removed the dock while it ran.
            if (!held && !DockExists(destination, index))
            {
                Debug($"Loading dock #{index + 1} of '{code}' was removed during the arrival holds; the bay counts as busy.");
                return true;
            }

            return held;
        }

        /// <summary>
        /// The active deliveries the tick checks against this bay: due, not arrived, and aimed at dock
        /// <paramref name="index"/> of <paramref name="code"/> (or of a property that is not loaded when it is null).
        /// </summary>
        private static List<S1Delivery.DeliveryInstance> DueAt(S1Delivery.DeliveryManager? manager, string? code, int index)
        {
            var due = new List<S1Delivery.DeliveryInstance>();
            var deliveries = manager == null ? null : manager.Deliveries;
            if (deliveries == null)
                return due;
            for (int i = 0; i < deliveries.Count; i++)
            {
                S1Delivery.DeliveryInstance delivery = deliveries[i];
                if (delivery == null || delivery.LoadingDockIndex != index || delivery.TimeUntilArrival != 0
                    || delivery.Status == S1Delivery.EDeliveryStatus.Arrived)
                {
                    continue;
                }

                bool match = code == null ? FindProperty(delivery.DestinationCode) == null : SameCode(delivery.DestinationCode, code);
                if (match)
                    due.Add(delivery);
            }

            return due;
        }

        /// <summary>
        /// Asks the registered arrival holds in registration order. A hold that an earlier callback disposed is
        /// skipped, and the answer of a hold that disposed itself while it ran does not count. Returns the hold reason,
        /// or null when no hold applies.
        /// </summary>
        internal static string? AskHolds(Delivery wrapped, string? id)
        {
            foreach (HoldEntry hold in Holds.ToArray())
            {
                if (!Holds.Contains(hold))
                {
                    Debug($"Arrival hold from {hold.Owner} was removed by an earlier hold; it is not asked for delivery {id}.");
                    continue;
                }

                try
                {
                    if (!hold.Hold(wrapped))
                        continue;
                    if (!Holds.Contains(hold))
                    {
                        Debug($"Arrival hold from {hold.Owner} was removed while it ran; its answer for delivery {id} does not count.");
                        continue;
                    }

                    return "held by " + hold.Owner;
                }
                catch (Exception ex)
                {
                    Fail($"Arrival hold from {hold.Owner} threw for delivery {id}; that hold is skipped. {ex}");
                }
            }

            return null;
        }

        /// <summary>
        /// Records when S1API first kept <paramref name="delivery"/> waiting and returns true once that is
        /// <see cref="FallbackMinutes"/> ago. Without a readable game clock the fallback never runs.
        /// </summary>
        private static bool WaitedTooLong(S1Delivery.DeliveryInstance delivery)
        {
            int? now = GameMinute();
            if (now == null)
                return false;
            string id = delivery.DeliveryID ?? string.Empty;
            if (!WaitingSince.TryGetValue(id, out int since))
            {
                WaitingSince[id] = now.Value;
                return false;
            }

            return IsPastFallback(since, now.Value);
        }

        internal static bool IsPastFallback(int since, int now) => now - since >= FallbackMinutes;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int? GameMinute()
        {
            try
            {
                S1GameTime.TimeManager? time = S1GameTime.TimeManager.Instance;
                if (time != null)
                    return time.GetTotalMinSum();
                WarnOnce("clock", "The game clock is not available; waiting deliveries have no fallback this minute.");
            }
            catch (Exception ex)
            {
                WarnOnce("clock", $"The game clock could not be read; waiting deliveries have no fallback. {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// Sends a delivery whose dock stayed missing past the fallback to the property's own dock
        /// <paramref name="dock"/>. From the next game minute it waits for that bay and arrives there exactly like a
        /// vanilla delivery, and the save stores the new dock. No RPC carries the new index, so connected clients keep
        /// the old one until the arrival, where <see cref="DeferArrival"/> applies the same first-own-dock rule; a
        /// client that joins later receives the new index with the delivery.
        /// </summary>
        private static void Redirect(S1Delivery.DeliveryManager manager, S1Delivery.DeliveryInstance delivery, int dock)
        {
            int from = delivery.LoadingDockIndex;
            delivery.LoadingDockIndex = dock;
            manager.HasChanged = true;
            WaitingSince.Remove(delivery.DeliveryID ?? string.Empty);
            Warn($"Delivery {delivery.DeliveryID} to '{delivery.DestinationCode}' waited {FallbackMinutes / 60} game hours for missing loading dock #{from + 1}; it goes to the property's dock #{dock + 1}.");
        }

        /// <summary>
        /// The index of the first existing dock among the property's own docks (the ones before any S1API slot), or -1.
        /// Host and clients run the same mods, so both get the same answer.
        /// </summary>
        private static int FirstOwnDock(S1Property.Property property)
        {
            Layouts.TryGetValue(property.GetInstanceID(), out DockLayout? layout);
            int own = layout?.NativeCount ?? DockLength(property);
            return FirstOwnDock(own, index => DockExists(property, index));
        }

        internal static int FirstOwnDock(int ownCount, Func<int, bool> exists)
        {
            for (int i = 0; i < ownCount; i++)
            {
                if (exists(i))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// Last resort for a delivery whose dock stayed missing past the fallback on a property without an own dock:
        /// completes it through the networked state change, so every peer drops it and its supplier can take orders
        /// again, and refunds the order at the shop's current prices plus the delivery fee. The refund is an online
        /// transaction with the name vanilla gives the order's payment. A delivery saved as arrived has its items in
        /// the van already; the van is emptied, since the refund covers them.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CancelAndRefund(S1Delivery.DeliveryManager manager, S1Delivery.DeliveryInstance delivery)
        {
            string id = delivery.DeliveryID ?? string.Empty;
            float refund = OrderCost(delivery, out string shopName);
            try
            {
                if (VanFilled.Remove(id))
                    EmptyVan(manager, delivery);
                SetDeliveryState(manager, id, S1Delivery.EDeliveryStatus.Completed);
            }
            catch (Exception ex)
            {
                Fail($"Delivery {id} from '{shopName}' could not be cancelled after waiting for a missing loading dock; it keeps waiting. {ex}");
                return;
            }

            WaitingSince.Remove(id);
            if (refund > 0f)
            {
                try
                {
                    S1Money.MoneyManager.Instance.CreateOnlineTransaction("Delivery from " + shopName, refund, 1f, string.Empty);
                }
                catch (Exception ex)
                {
                    Fail($"Delivery {id} from '{shopName}' was cancelled, but its refund of {refund} failed. {ex}");
                    return;
                }
            }

            Warn($"Delivery {id} from '{shopName}' to '{delivery.DestinationCode}' dock #{delivery.LoadingDockIndex + 1} waited {FallbackMinutes / 60} game hours for a missing loading dock and the property has no own dock; it was cancelled and {refund} was refunded.");
        }

        /// <summary>
        /// The order's price at the shop's current listing prices plus the delivery fee; 0 when the shop is unknown.
        /// <paramref name="shopName"/> is the shop's display name, as vanilla uses it in the order's transaction.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float OrderCost(S1Delivery.DeliveryInstance delivery, out string shopName)
        {
            shopName = ShopKey(delivery);
            try
            {
                S1DeliveryUi.DeliveryApp? app = S1DevUtilities.PlayerSingleton<S1DeliveryUi.DeliveryApp>.Instance;
                S1DeliveryUi.DeliveryShop? shop = app == null ? null : app.GetShop(ShopKey(delivery));
                if (shop != null && shop.MatchingShop != null)
                    shopName = shop.MatchingShop.ShopName ?? shopName;
                if (shop != null)
                    return shop.GetDeliveryCost(delivery.GetReceipt());
                Warn($"Delivery {delivery.DeliveryID}: the delivery app has no shop '{ShopKey(delivery)}'; the cancelled order is not refunded.");
            }
            catch (Exception ex)
            {
                Fail($"Delivery {delivery.DeliveryID}: the order cost could not be computed; the cancelled order is not refunded. {ex}");
            }

            return 0f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EmptyVan(S1Delivery.DeliveryManager manager, S1Delivery.DeliveryInstance delivery)
        {
            var shop = manager.GetShopInterface(ShopKey(delivery));
            S1Delivery.DeliveryVehicle? van = shop == null ? null : shop.DeliveryVehicle;
            if (van == null || van.Vehicle == null || van.Vehicle.Storage == null)
            {
                Warn($"Delivery {delivery.DeliveryID}: the shop van was not found; its saved items stay in it.");
                return;
            }

            van.Vehicle.Storage.ClearContents();
            Debug($"Delivery {delivery.DeliveryID}: the saved items in the shop van were removed for the refund.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetDeliveryState(S1Delivery.DeliveryManager manager, string id, S1Delivery.EDeliveryStatus status)
        {
#if IL2CPPMELON
            manager.SetDeliveryState(id, status);
#else
            if (SetDeliveryStateMethod == null)
                throw new MissingMethodException("DeliveryManager", "SetDeliveryState");
            try
            {
                SetDeliveryStateMethod.Invoke(manager, new object[] { id, status });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            }
#endif
        }

        /// <summary>
        /// DeliveryInstance.SetStatus prefix: true when an arrival must not run because its dock or its property does
        /// not exist on this peer. Vanilla would throw while it parks the van. This happens for a delivery saved as
        /// arrived whose dock is missing on load, and on a client that receives an arrival before its own copy of the
        /// dock exists. The host turns the delivery into a waiting one, which the tick lets arrive once the dock
        /// exists; its van already holds the saved items, so the refill is skipped (<see cref="SkipVanFill"/>). A
        /// client moves its copy to the property's first own dock, the dock <see cref="Redirect"/> picks on the host,
        /// because the host never sends the redirect and the van is parked by each peer for itself
        /// (<c>DeliveryVehicle.Activate</c> parks without networking). When the dock exists only on the host, the
        /// client parks its van at that own dock too, which beats never showing it. Only a client whose property has
        /// no own dock keeps the arrival and replays it once the dock is attached.
        /// </summary>
        internal static bool DeferArrival(S1Delivery.DeliveryInstance? delivery, S1Delivery.EDeliveryStatus status)
        {
            if (delivery == null)
                return false;

            string id = delivery.DeliveryID ?? string.Empty;
            if (status != S1Delivery.EDeliveryStatus.Arrived)
            {
                ClientArrivals.Remove(id);
                if (status == S1Delivery.EDeliveryStatus.Completed)
                {
                    WaitingSince.Remove(id);
                    VanFilled.Remove(id);
                }

                return false;
            }

            WaitingSince.Remove(id);
            string code = delivery.DestinationCode ?? string.Empty;
            AttachDocksFor(code);
            S1Property.Property? property = FindProperty(code);
            if (property != null && DockExists(property, delivery.LoadingDockIndex))
            {
                ClientArrivals.Remove(id);
                return false;
            }

            // The dock providers just ran and returned nothing for this dock. The host has no RPC to sync a redirect
            // and its wait clock is not synced either, so the client cannot tell a redirect from a dock that exists
            // only on the host. Either way the van must be reachable: it goes to the first own dock.
            if (!IsHost() && property != null)
            {
                int own = FirstOwnDock(property);
                if (own >= 0)
                {
                    Debug($"Delivery {id} to '{code}' arrives at the property's dock #{own + 1} on this client; dock #{delivery.LoadingDockIndex + 1} does not exist here.");
                    delivery.LoadingDockIndex = own;
                    ClientArrivals.Remove(id);
                    return false;
                }
            }

            delivery.Status = S1Delivery.EDeliveryStatus.Waiting;
            if (IsHost())
            {
                VanFilled.Add(id);
                Warn($"Delivery {id} to '{code}' arrived at loading dock #{delivery.LoadingDockIndex + 1}, which does not exist; it waits until the dock exists.");
            }
            else
            {
                ClientArrivals[id] = delivery;
                Debug($"Delivery {id} to '{code}' arrived at loading dock #{delivery.LoadingDockIndex + 1}, which does not exist on this client yet; its van appears once the dock does.");
            }

            return true;
        }

        /// <summary>
        /// DeliveryInstance.AddItemsToDeliveryVehicle prefix: true when the van must not be filled because it still
        /// holds the items of a delivery that was saved as arrived (<see cref="DeferArrival"/>).
        /// </summary>
        internal static bool SkipVanFill(S1Delivery.DeliveryInstance? delivery)
        {
            if (delivery == null || !VanFilled.Remove(delivery.DeliveryID ?? string.Empty))
                return false;
            Debug($"Delivery {delivery.DeliveryID} arrives with the items its van kept from the save.");
            return true;
        }

        /// <summary>Lets the arrivals a client kept for a missing dock of <paramref name="code"/> run once it exists.</summary>
        private static void ReplayClientArrivals(string code)
        {
            if (ClientArrivals.Count == 0)
                return;
            foreach (KeyValuePair<string, S1Delivery.DeliveryInstance> pair in ClientArrivals.ToArray())
            {
                S1Delivery.DeliveryInstance delivery = pair.Value;
                if (!SameCode(delivery.DestinationCode, code))
                    continue;
                S1Property.Property? property = FindProperty(code);
                if (property == null || !DockExists(property, delivery.LoadingDockIndex))
                    continue;

                ClientArrivals.Remove(pair.Key);
                try
                {
                    delivery.SetStatus(S1Delivery.EDeliveryStatus.Arrived);
                    Debug($"Delivery {pair.Key} to '{code}' arrives on this client now that its loading dock exists.");
                }
                catch (Exception ex)
                {
                    Fail($"Delivery {pair.Key} to '{code}' could not arrive on this client. {ex}");
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsHost() => InstanceFinder.IsServer;

        private static string ShopKey(S1Delivery.DeliveryInstance delivery) => delivery.ShopCode ?? string.Empty;

        #endregion

        #region Delivery app dock list
        // Reserved slots hold placeholders so later dock numbers do not move. The delivery app must not offer them:
        // a delivery ordered to one would be paid and then wait at a dock that does not exist. The dock dropdown
        // therefore lists only live docks, labelled with their real dock numbers, and maps its options back.

        /// <summary>DeliveryShop.RefreshLoadingDockUI prefix: vanilla fills the dropdown 1:1, so selections pass through.</summary>
        internal static void BeginDockUiRefresh() => _dockUiRefreshDepth++;

        /// <summary>
        /// DeliveryShop.RefreshLoadingDockUI finalizer: when the destination has reserved docks, rebuilds the dock
        /// dropdown with the live docks only and moves a selection off a reserved dock.
        /// </summary>
        internal static void EndDockUiRefresh(S1DeliveryUi.DeliveryShop? shop)
        {
            _dockUiRefreshDepth = Math.Max(0, _dockUiRefreshDepth - 1);
            if (shop == null)
            {
                Warn("The delivery app dock list was refreshed without a shop; reserved docks are not filtered.");
                return;
            }

            S1Property.Property? property = ShopDestination(shop);
            if (property == null)
            {
                ShownDocks.Remove(shop.GetInstanceID());
                return;
            }

            S1TMP.TMP_Dropdown? dropdown = SupplierDeliveryUiBridge.GetLoadingDockDropdown(shop);
            if (dropdown == null)
            {
                WarnOnce("shop:nodropdown", "The delivery app has no loading dock dropdown; reserved docks are not filtered.");
                return;
            }

            ListenToDropdown(shop, dropdown);
            ShowDocks(shop, property, dropdown, rebuild: false);
        }

        /// <summary>
        /// Stores the docks the dropdown shows for <paramref name="shop"/>. When a dock is reserved, or when
        /// <paramref name="rebuild"/> is set, fills the dropdown with the live docks only; otherwise vanilla's 1:1
        /// options stand.
        /// </summary>
        private static void ShowDocks(S1DeliveryUi.DeliveryShop shop, S1Property.Property property, S1TMP.TMP_Dropdown dropdown, bool rebuild)
        {
            List<int> live = LiveDocks(property);
            int length = DockLength(property);
            var objects = new S1Delivery.LoadingDock?[live.Count];
            for (int i = 0; i < live.Count; i++)
                objects[i] = property.LoadingDocks[live[i]];
            ShownDocks[shop.GetInstanceID()] = new ShownDockList(property.PropertyCode ?? string.Empty, live.ToArray(), objects);
            if (live.Count == length && !rebuild)
                return;

            int current = ShopDockNumber(shop);
            int option = OptionOfDock(live, current);
            if (option == 0 && current != 0 && live.Count > 0)
                option = 1;

            dropdown.ClearOptions();
            dropdown.options.Add(new S1TMP.TMP_Dropdown.OptionData("-"));
            foreach (int index in live)
                dropdown.options.Add(new S1TMP.TMP_Dropdown.OptionData((index + 1).ToString()));
            dropdown.SetValueWithoutNotify(option);
            dropdown.RefreshShownValue();
            SetShopDockNumber(shop, DockOfOption(live, option));
            Debug($"Delivery app offers {live.Count} of {length} loading dock(s) of '{property.PropertyCode}'; reserved docks are hidden.");
        }

        // Vanilla adds its own listener in DeliveryShop.Initialize, before the first dock refresh, so this one runs
        // after it and overwrites the option index vanilla stored with the dock the option stands for.
        private static void ListenToDropdown(S1DeliveryUi.DeliveryShop shop, S1TMP.TMP_Dropdown dropdown)
        {
            if (!ListenedDropdowns.Add(dropdown.GetInstanceID()))
                return;
            dropdown.onValueChanged.AddListener((UnityEngine.Events.UnityAction<int>)delegate (int option)
            {
                try
                {
                    SelectDockOption(shop, option);
                }
                catch (Exception ex)
                {
                    Fail($"Delivery app dock option {option} could not be mapped to a loading dock; the order uses the option as vanilla does. {ex}");
                }
            });
            Debug("Delivery app dock dropdown listener added.");
        }

        /// <summary>
        /// Dock dropdown listener: maps the picked option through the docks the dropdown showed, because the event
        /// names an option, not a dock. When that dock is gone since, the choice is reset and the list rebuilt instead
        /// of picking another dock. False when the dropdown was never shown by S1API and the vanilla value stands.
        /// </summary>
        internal static bool SelectDockOption(S1DeliveryUi.DeliveryShop? shop, int option)
        {
            if (_dockUiRefreshDepth > 0 || shop == null)
                return false;
            if (!ShownDocks.TryGetValue(shop.GetInstanceID(), out ShownDockList? shown))
            {
                Debug($"Delivery app dock option {option} picked before S1API saw the dock list; the vanilla value stands.");
                return false;
            }

            S1Property.Property? property = ShopDestination(shop);
            if (property == null || !SameCode(property.PropertyCode, shown.Code))
            {
                Debug($"Delivery app dock option {option} belongs to another destination than the one now selected; the vanilla value stands.");
                return false;
            }

            // The dock counts as gone when its number now holds another dock object than the one the player saw.
            S1Delivery.LoadingDock? seen = option >= 1 && option <= shown.Objects.Length ? shown.Objects[option - 1] : null;
            int number = PickedDock(shown.Docks, option, index => DockExists(property, index) && IsSameDock(property, index, seen), out bool gone);
            SetShopDockNumber(shop, number);
            if (!gone)
                return true;

            Debug($"Delivery app: dock #{DockOfOption(shown.Docks, option)} of '{shown.Code}' is gone since the list was shown; the dock choice is reset.");
            S1TMP.TMP_Dropdown? dropdown = SupplierDeliveryUiBridge.GetLoadingDockDropdown(shop);
            if (dropdown == null)
            {
                WarnOnce("shop:nodropdown", "The delivery app has no loading dock dropdown; reserved docks are not filtered.");
                return true;
            }

            _dockUiRefreshDepth++;
            try
            {
                ShowDocks(shop, property, dropdown, rebuild: true);
            }
            finally
            {
                _dockUiRefreshDepth = Math.Max(0, _dockUiRefreshDepth - 1);
            }

            return true;
        }

        /// <summary>
        /// The dock number (1-based, 0 = none) of dropdown option <paramref name="option"/> in the list the player saw.
        /// <paramref name="gone"/> is true when that dock is no longer live; the result is then 0.
        /// </summary>
        internal static int PickedDock(IReadOnlyList<int> shown, int option, Func<int, bool> isLive, out bool gone)
        {
            int number = DockOfOption(shown, option);
            gone = number > 0 && !isLive(number - 1);
            return gone ? 0 : number;
        }

        /// <summary>
        /// DeliveryShop.SubmitOrder prefix: when the selected dock is a reserved or missing dock, clears the dock
        /// choice so vanilla's own order check refuses the order with its "select a loading dock" reason, the same as
        /// when no dock is selected. Asks the dock providers first, so a dock whose provider returns null now counts as
        /// missing. Covers reorders of old receipts, which set the dock without the dropdown. True only when the
        /// choice could not be cleared and the order must be stopped here.
        /// </summary>
        internal static bool BlockOrder(S1DeliveryUi.DeliveryShop? shop)
        {
            if (shop == null)
                return false;
            S1Property.Property? property = ShopDestination(shop);
            int number = ShopDockNumber(shop);
            if (property == null || number <= 0)
                return false;
            AttachDocksFor(property.PropertyCode ?? string.Empty);
            if (!DockExists(property, number - 1))
                return ClearDockChoice(shop, property, number, "that dock is reserved or missing");

            // A dock picked from the dropdown must still be the dock the player saw under that number.
            if (ShownDocks.TryGetValue(shop.GetInstanceID(), out ShownDockList? shown) && SameCode(shown.Code, property.PropertyCode))
            {
                int position = Array.IndexOf(shown.Docks, number - 1);
                if (position >= 0 && !IsSameDock(property, number - 1, shown.Objects[position]))
                    return ClearDockChoice(shop, property, number, "another dock took that number since the list was shown");
            }

            return false;
        }

        private static bool ClearDockChoice(S1DeliveryUi.DeliveryShop shop, S1Property.Property property, int number, string why)
        {
            if (!SetShopDockNumber(shop, 0))
            {
                Warn($"Delivery order to '{property.PropertyCode}' dock #{number} stopped: {why}, and the dock choice could not be cleared. The order is not placed and not paid.");
                return true;
            }

            try
            {
                shop.RefreshLoadingDockUI();
            }
            catch (Exception ex)
            {
                Fail($"The delivery app dock list could not be refreshed after dock #{number} of '{property.PropertyCode}' was cleared. {ex}");
            }

            Debug($"Delivery order to '{property.PropertyCode}' dock #{number}: {why}; the dock choice is cleared, so the app asks for a loading dock and places no order.");
            return false;
        }

        private static bool IsSameDock(S1Property.Property property, int index, S1Delivery.LoadingDock? seen)
        {
            if (seen == null || IsDockMissing(DockLength(property), index))
                return false;
            S1Delivery.LoadingDock now = property.LoadingDocks[index];
            return now != null && now == seen;
        }

        /// <summary>The live dock indexes of <paramref name="property"/>, in dock order.</summary>
        private static List<int> LiveDocks(S1Property.Property property)
        {
            int length = DockLength(property);
            var live = new List<int>(length);
            for (int i = 0; i < length; i++)
            {
                if (DockExists(property, i))
                    live.Add(i);
            }

            return live;
        }

        /// <summary>The dropdown option (1-based, 0 = none) that shows dock number <paramref name="dockNumber"/>.</summary>
        internal static int OptionOfDock(IReadOnlyList<int> offered, int dockNumber)
        {
            for (int i = 0; i < offered.Count; i++)
            {
                if (offered[i] + 1 == dockNumber)
                    return i + 1;
            }

            return 0;
        }

        /// <summary>The dock number (1-based, 0 = none) that dropdown option <paramref name="option"/> shows.</summary>
        internal static int DockOfOption(IReadOnlyList<int> offered, int option) =>
            option >= 1 && option <= offered.Count ? offered[option - 1] + 1 : 0;

        private static S1Property.Property? ShopDestination(S1DeliveryUi.DeliveryShop shop)
        {
#if IL2CPPMELON
            return shop.destinationProperty;
#else
            if (ShopDestinationField == null)
            {
                WarnOnce("shop:nodestfield", "DeliveryShop.destinationProperty was not found; the delivery app offers reserved docks.");
                return null;
            }

            return ShopDestinationField.GetValue(shop) as S1Property.Property;
#endif
        }

        private static int ShopDockNumber(S1DeliveryUi.DeliveryShop shop)
        {
#if IL2CPPMELON
            return shop.loadingDockIndex;
#else
            return ShopDockIndexField?.GetValue(shop) is int number ? number : 0;
#endif
        }

        private static bool SetShopDockNumber(S1DeliveryUi.DeliveryShop shop, int number)
        {
#if IL2CPPMELON
            shop.loadingDockIndex = number;
            return true;
#else
            if (ShopDockIndexField == null)
            {
                WarnOnce("shop:nodockfield", "DeliveryShop.loadingDockIndex was not found; the dock selection cannot skip reserved docks.");
                return false;
            }

            ShopDockIndexField.SetValue(shop, number);
            return true;
#endif
        }

        #endregion

        #region Dock slots

        /// <summary>
        /// Asks the dock providers of <paramref name="code"/> and writes the property's dock list: its own docks, then
        /// one entry per S1API slot (the registration's dock, or a placeholder), then any docks other code appended
        /// after the S1API slots. True when a slot got a dock it did not have before.
        /// </summary>
        private static bool AttachDocksFor(string code)
        {
            if (string.IsNullOrEmpty(code))
                return false;
            List<DockEntry> entries = Docks.Where(e => SameCode(e.Code, code)).ToList();
            if (entries.Count == 0 && Layouts.Count == 0)
                return false;

            S1Property.Property? property = FindProperty(code);
            if (property == null)
            {
                if (entries.Count > 0)
                    Debug($"Loading docks of '{code}' not attached: the property is not loaded.");
                return false;
            }

            int propertyId = property.GetInstanceID();
            Layouts.TryGetValue(propertyId, out DockLayout? layout);
            if (entries.Count == 0 && layout == null)
                return false;

            List<S1Delivery.LoadingDock?> current = CopyDocks(property);
            if (layout == null)
            {
                // The docks the property has before S1API adds any; S1API slots follow them.
                layout = new DockLayout(current.Count);
                Layouts[propertyId] = layout;
            }

            int slotCount = Math.Max(layout.Written, entries.Count == 0 ? 0 : entries.Max(e => e.Slot) + 1);
            var found = new S1Delivery.LoadingDock?[slotCount];
            foreach (DockEntry entry in entries)
                found[entry.Slot] = AskDock(entry, current, layout.NativeCount, found);

            List<S1Delivery.LoadingDock?> docks = LayoutDocks(current, layout.NativeCount, layout.Written, found,
                slot => Placeholder(property, layout, slot));
            int written = layout.Written;
            layout.Written = slotCount;

            bool attached = false;
            for (int slot = 0; slot < slotCount; slot++)
            {
                int index = layout.NativeCount + slot;
                S1Delivery.LoadingDock? before = slot < written && index < current.Count ? current[index] : null;
                S1Delivery.LoadingDock? now = found[slot];
                if (now != null && before != now)
                {
                    now.ParentProperty = property;
                    attached = true;
                    Debug($"Loading dock '{now.name}' attached to '{code}' as dock #{index + 1}.");
                }
                else if (now == null && before != null && !IsPlaceholder(before))
                {
                    Debug($"Loading dock #{index + 1} of '{code}' is unavailable; a placeholder keeps its number.");
                }
            }

            if (!SameList(current, docks))
                property.LoadingDocks = docks.ToArray();
            if (attached)
                ReplayClientArrivals(code);
            return attached;
        }

        /// <summary>
        /// Runs the provider of <paramref name="entry"/> and returns the dock it points at, or null when it returns null,
        /// throws, is running already, was disposed while it ran, or points at a dock the property already lists.
        /// </summary>
        private static S1Delivery.LoadingDock? AskDock(DockEntry entry, List<S1Delivery.LoadingDock?> current, int nativeCount, S1Delivery.LoadingDock?[] found)
        {
            if (!AskProvider(entry, entry.Provider, entry.Code, entry.Owner, out Transform? transform) || transform == null)
                return null;
            if (!Docks.Contains(entry))
            {
                Debug($"Loading dock provider for '{entry.Code}' from {entry.Owner} was removed while it ran; its dock is not attached.");
                return null;
            }

            S1Delivery.LoadingDock? dock = FindDock(transform);
            if (dock == null)
            {
                WarnOnce("nodock:" + entry.Code + ":" + entry.Slot,
                    $"Loading dock provider for '{entry.Code}' from {entry.Owner} returned '{transform.name}', which has no LoadingDock; nothing attached.");
                return null;
            }

            bool native = false;
            for (int i = 0; i < nativeCount && i < current.Count; i++)
            {
                if (current[i] == dock)
                    native = true;
            }

            if (native || Array.Exists(found, other => other != null && other == dock))
            {
                WarnOnce("shared:" + entry.Code + ":" + entry.Slot,
                    $"Loading dock provider for '{entry.Code}' from {entry.Owner} returned '{dock.name}', which already is another dock of the property; its slot stays empty.");
                return null;
            }

            return dock;
        }

        /// <summary>
        /// Runs a dock provider unless the same registration's provider is running already: a provider that calls
        /// RefreshLoadingDocks is not asked again inside that call, its own answer counts once it returns. False when
        /// the provider was skipped or threw.
        /// </summary>
        internal static bool AskProvider(object key, Func<Transform?> provider, string code, string owner, out Transform? transform)
        {
            transform = null;
            if (!ProvidersRunning.Add(key))
            {
                Debug($"Loading dock provider for '{code}' from {owner} is still running; the nested refresh does not ask it again.");
                return false;
            }

            try
            {
                transform = provider();
                return true;
            }
            catch (Exception ex)
            {
                Fail($"Loading dock provider for '{code}' from {owner} threw. {ex}");
                return false;
            }
            finally
            {
                ProvidersRunning.Remove(key);
            }
        }

        /// <summary>
        /// Builds a dock list from <paramref name="current"/>: its first <paramref name="nativeCount"/> entries, then
        /// one entry per slot (<paramref name="slots"/>[k], or a placeholder when it is null), then the entries that
        /// followed the <paramref name="written"/> S1API slots of the previous layout.
        /// </summary>
        internal static List<T?> LayoutDocks<T>(IReadOnlyList<T?> current, int nativeCount, int written, IReadOnlyList<T?> slots, Func<int, T> placeholder)
            where T : class
        {
            var docks = new List<T?>(Math.Max(current.Count, nativeCount + slots.Count));
            for (int i = 0; i < nativeCount && i < current.Count; i++)
                docks.Add(current[i]);
            for (int slot = 0; slot < slots.Count; slot++)
                docks.Add(slots[slot] ?? placeholder(slot));
            for (int i = nativeCount + written; i < current.Count; i++)
                docks.Add(current[i]);
            return docks;
        }

        private static bool SameList(List<S1Delivery.LoadingDock?> a, List<S1Delivery.LoadingDock?> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!ReferenceEquals(a[i], b[i]))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// The stand-in for an empty dock slot: an inactive GameObject under the property with a LoadingDock that never
        /// runs Awake and has <c>IsDestroyed</c> set. Vanilla can read it like a dock (Name, IsInUse,
        /// VehicleDetector.Clear); the bay check, the arrival and the delivery app treat it as a missing dock.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static S1Delivery.LoadingDock Placeholder(S1Property.Property property, DockLayout layout, int slot)
        {
            while (layout.Placeholders.Count <= slot)
                layout.Placeholders.Add(null);
            S1Delivery.LoadingDock? existing = layout.Placeholders[slot];
            if (existing != null)
                return existing;

            int index = layout.NativeCount + slot;
            var go = new GameObject($"S1API reserved loading dock #{index + 1}");
            go.SetActive(false);
            go.transform.SetParent(property.transform, false);
            S1Delivery.LoadingDock dock = go.AddComponent<S1Delivery.LoadingDock>();
            dock.ParentProperty = property;
            dock.VehicleDetector = go.AddComponent<S1DevUtilities.VehicleDetector>();
            dock.IsDestroyed = true;
            layout.Placeholders[slot] = dock;
            PlaceholderIds.Add(dock.GetInstanceID());
            Debug($"Placeholder created for reserved loading dock #{index + 1} of '{property.PropertyCode}'.");
            return dock;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static S1Delivery.LoadingDock? FindDock(Transform transform)
        {
            S1Delivery.LoadingDock? dock = transform.GetComponent<S1Delivery.LoadingDock>();
            if (dock == null)
                dock = transform.GetComponentInChildren<S1Delivery.LoadingDock>(true);
            return dock == null ? null : dock;
        }

        private static bool IsPlaceholder(S1Delivery.LoadingDock dock) => PlaceholderIds.Contains(dock.GetInstanceID());

        /// <summary>Copies the dock array, null entries included, so existing indexes stay valid.</summary>
        private static List<S1Delivery.LoadingDock?> CopyDocks(S1Property.Property property)
        {
            var docks = new List<S1Delivery.LoadingDock?>();
            if (property.LoadingDocks == null)
                return docks;
            for (int i = 0; i < property.LoadingDocks.Length; i++)
                docks.Add(property.LoadingDocks[i]);
            return docks;
        }

        private static bool DockExists(S1Property.Property property, int index)
        {
            if (IsDockMissing(DockLength(property), index))
                return false;
            S1Delivery.LoadingDock dock = property.LoadingDocks[index];
            return dock != null && !IsPlaceholder(dock);
        }

        private static int DockLength(S1Property.Property property) => property.LoadingDocks?.Length ?? 0;

        internal static bool IsDockMissing(int dockCount, int index) => index < 0 || index >= dockCount;

        #endregion

        #region Helpers

        private static bool SameCode(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool Contains(S1PropertyList list, string code)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && SameCode(list[i].PropertyCode, code))
                    return true;
            }

            return false;
        }

        internal static S1Property.Property? FindProperty(string? code)
        {
            if (string.IsNullOrEmpty(code) || S1Property.Property.Properties == null)
                return null;
            var properties = S1Property.Property.Properties;
            for (int i = 0; i < properties.Count; i++)
            {
                S1Property.Property property = properties[i];
                if (property != null && SameCode(property.PropertyCode, code))
                    return property;
            }

            return null;
        }

        private static void EnsureLifecycleHook()
        {
            if (_lifecycleHooked)
                return;
            GameLifecycle.OnPreSceneChange += ResetSceneState;
            _lifecycleHooked = true;
        }

        /// <summary>
        /// Drops everything tied to the loaded scene. Registrations and their slot numbers stay: mods register once,
        /// and the next scene's properties get the same layout.
        /// </summary>
        private static void ResetSceneState()
        {
            Layouts.Clear();
            PlaceholderIds.Clear();
            WaitingSince.Clear();
            VanFilled.Clear();
            ClientArrivals.Clear();
            Offered.Clear();
            Warned.Clear();
            ShownDocks.Clear();
            ShownDestinations.Clear();
            _dockUiRefreshDepth = 0;
            _destinationUiRefreshDepth = 0;
            // ListenedDropdowns stays: instance IDs are unique for the whole game process, and a dropdown that survives
            // the scene change keeps its listener.
        }

        internal static string OwnerOf(Delegate handler)
        {
            Assembly? assembly = handler.Method?.DeclaringType?.Assembly;
            return assembly?.GetName().Name ?? "unknown mod";
        }

        /// <summary>INTERNAL: Removes every registration and all scene state. Only for tests.</summary>
        internal static void ResetForTesting()
        {
            Destinations.Clear();
            Docks.Clear();
            Holds.Clear();
            ProvidersRunning.Clear();
            ListenedDropdowns.Clear();
            ResetSceneState();
            if (_lifecycleHooked)
            {
                GameLifecycle.OnPreSceneChange -= ResetSceneState;
                _lifecycleHooked = false;
            }
        }

        private static void WarnOnce(string key, string message)
        {
            if (Warned.Add(key))
                Warn(message);
        }

        private static void Debug(string message) => Logger.Debug(message);

        private static void Warn(string message) => Logger.Warning(message);

        private static void Fail(string message) => Logger.Error(message);

        #endregion

        #region Entries

        private abstract class PropertyEntry
        {
            private S1Property.Property? _property;

            protected PropertyEntry(S1Property.Property property, string code, string owner)
            {
                _property = property;
                Code = code ?? string.Empty;
                Owner = owner;
            }

            internal string Code { get; }
            internal string Owner { get; }

            /// <summary>The registered property, or the loaded one with the same code after a reload.</summary>
            internal S1Property.Property? Resolve()
            {
                if (_property != null)
                    return _property;
                _property = FindProperty(Code);
                return _property;
            }
        }

        private sealed class DestinationEntry : PropertyEntry
        {
            internal DestinationEntry(S1Property.Property property, string code, Func<bool> available, string owner)
                : base(property, code, owner)
            {
                Available = available;
            }

            internal Func<bool> Available { get; }
        }

        private sealed class DockEntry
        {
            internal DockEntry(string code, Func<Transform?> provider, string owner, int slot)
            {
                Code = code;
                Provider = provider;
                Owner = owner;
                Slot = slot;
            }

            internal string Code { get; }
            internal Func<Transform?> Provider { get; }
            internal string Owner { get; }

            /// <summary>Position among the property's S1API docks; the dock index is the property's own dock count plus this.</summary>
            internal int Slot { get; }
        }

        private sealed class HoldEntry
        {
            internal HoldEntry(Func<Delivery, bool> hold, string owner)
            {
                Hold = hold;
                Owner = owner;
            }

            internal Func<Delivery, bool> Hold { get; }
            internal string Owner { get; }
        }

        /// <summary>The dock layout S1API wrote for one property object.</summary>
        private sealed class DockLayout
        {
            internal DockLayout(int nativeCount)
            {
                NativeCount = nativeCount;
            }

            /// <summary>Docks the property had before S1API added any; S1API slot k is dock index NativeCount + k.</summary>
            internal int NativeCount { get; }

            /// <summary>S1API slots currently written after the native docks. Never shrinks within a scene.</summary>
            internal int Written { get; set; }

            /// <summary>Placeholder per slot, created on first use.</summary>
            internal List<S1Delivery.LoadingDock?> Placeholders { get; } = new List<S1Delivery.LoadingDock?>();
        }

        /// <summary>The docks a delivery app dropdown showed: option i (1-based) is dock index Docks[i - 1].</summary>
        private sealed class ShownDockList
        {
            internal ShownDockList(string code, int[] docks, S1Delivery.LoadingDock?[] objects)
            {
                Code = code;
                Docks = docks;
                Objects = objects;
            }

            internal string Code { get; }
            internal int[] Docks { get; }

            /// <summary>The dock object each option showed, in option order.</summary>
            internal S1Delivery.LoadingDock?[] Objects { get; }
        }

        private sealed class Registration : IDisposable
        {
            private Action? _dispose;

            internal Registration(Action dispose)
            {
                _dispose = dispose;
            }

            public void Dispose()
            {
                Action? dispose = _dispose;
                _dispose = null;
                dispose?.Invoke();
            }
        }

        #endregion
    }
}
