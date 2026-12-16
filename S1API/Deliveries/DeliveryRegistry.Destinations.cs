using System;
using S1API.Internal.Deliveries;
using S1API.Property;
using UnityEngine;

namespace S1API.Deliveries
{
    public static partial class DeliveryRegistry
    {
        /// <summary>
        /// Offers a property as a destination in the phone's delivery app while <paramref name="available"/> returns true.
        /// </summary>
        /// <remarks>
        /// Vanilla lists only owned properties that accept deliveries. A registered property is added to that list
        /// each time the app builds it. The game still refuses an order to a property without a loading dock,
        /// so pair this with <see cref="AddLoadingDock"/> when the property has none of its own.
        /// <para>
        /// Register once, for example in your mod's initialization: registrations stay across scene and save changes
        /// until the handle is disposed. Dispose the returned handle to stop offering the property.
        /// </para>
        /// </remarks>
        /// <param name="property">The property to offer.</param>
        /// <param name="available">
        /// Called each time the list is built; return false to stop S1API from adding the property. This only controls
        /// the registered offer: a property that vanilla already lists (an owned property that accepts deliveries)
        /// stays listed.
        /// </param>
        /// <returns>A handle that removes the registration when disposed.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static IDisposable AddDestination(PropertyWrapper property, Func<bool> available) =>
            DeliveryDestinationRuntime.AddDestination(property, available);

        /// <summary>
        /// Adds a loading dock to a property once <paramref name="dock"/> returns a transform with a native
        /// <c>LoadingDock</c> component on it or below it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Numbering: one registration is one dock. Deliveries and saves store a dock as its index in the property's
        /// dock list, so S1API docks follow the docks the property has on its own, in registration order: the first
        /// registration for a property is the dock after its own docks, the second the one after that, and so on.
        /// Disposing a registration frees its number for the next registration of that property. Register once, in
        /// the same order every session, so a saved delivery finds the same dock after a restart. The numbers are
        /// worked out on each peer and not synced; in co-op every peer needs the same mods registering in the same
        /// order.
        /// </para>
        /// <para>
        /// S1API asks the provider whenever the property's docks matter: the destination list, an order, the host's
        /// loading bay check, an arrival and <see cref="RefreshLoadingDocks"/>. Return null while the dock does not
        /// exist. While it is null, and after the handle is disposed, the dock's number holds a placeholder: an
        /// inactive dock with <see cref="LoadingDock.IsDestroyed"/> set and an empty GUID that is never in use. The
        /// placeholder stays in <see cref="PropertyWrapper.LoadingDocks"/> and <see cref="PropertyWrapper.LoadingDockCount"/>
        /// so later numbers do not move. The delivery app does not offer it, an order to it clears the dock choice so
        /// the app asks for a loading dock as vanilla does, and a delivery to it waits.
        /// </para>
        /// <para>
        /// A delivery that waits for a missing dock for one game day goes to the property's first own dock and
        /// arrives there like any vanilla delivery, so its supplier can take orders again. Only on a property without
        /// an own dock is it cancelled instead, with the order refunded at the shop's current prices plus the delivery
        /// fee. This also covers deliveries saved to a dock whose mod was removed later. The day counts game time
        /// played in the current session: the start of the wait is not saved, so after a save is loaded the delivery
        /// waits one more full game day.
        /// </para>
        /// </remarks>
        /// <param name="property">The property that owns the dock.</param>
        /// <param name="dock">Returns the dock's transform, or null while it does not exist.</param>
        /// <returns>A handle that removes the dock when disposed.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static IDisposable AddLoadingDock(PropertyWrapper property, Func<Transform?> dock) =>
            DeliveryDestinationRuntime.AddLoadingDock(property, dock);

        /// <summary>
        /// Holds the arrival of a delivery while <paramref name="hold"/> returns true for it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Only the host asks holds, in its delivery tick, once a delivery is due and its loading dock exists. While a
        /// hold returns true, the dock counts as busy: the delivery goes to the vanilla waiting state, which every peer
        /// sees and the save stores, and <see cref="StatusChanged"/> reports that change once. No items go
        /// into a van. The game asks again every game minute; the first minute in which no hold applies, the delivery
        /// arrives as usual. Other due deliveries to the same dock wait behind a held one.
        /// </para>
        /// <para>
        /// After one game day of waiting, holds no longer apply to that delivery, so a hold that never releases cannot
        /// lock its supplier. The day counts game time played in the current session: the start of the wait is not
        /// saved, so after a save is loaded the delivery can be held for one more full game day. Register once; a
        /// hold stays across scene and save changes until the handle is disposed.
        /// A hold that disposes itself while it runs does not hold.
        /// </para>
        /// </remarks>
        /// <param name="hold">Return true to hold this delivery's arrival.</param>
        /// <returns>A handle that removes the hold when disposed.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="hold"/> is null.</exception>
        public static IDisposable AddArrivalHold(Func<Delivery, bool> hold) =>
            DeliveryDestinationRuntime.AddArrivalHold(hold);

        /// <summary>
        /// Asks every registered loading dock provider again and attaches the docks that exist now.
        /// </summary>
        /// <remarks>
        /// Call it when a mod has just built or removed a dock, so the delivery app and a joined client see it at
        /// once. A waiting delivery arrives at the next game minute. Called from inside a dock provider, it does not
        /// ask that provider again; the provider's own return value counts.
        /// </remarks>
        public static void RefreshLoadingDocks() => DeliveryDestinationRuntime.Refresh("RefreshLoadingDocks");
    }
}
