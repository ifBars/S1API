using System;
using System.Collections.Generic;

#if IL2CPPMELON
using S1Vehicles = Il2CppScheduleOne.Vehicles;
using NativeHandbrakeChange = Il2CppSystem.Action<bool>;
#elif MONOMELON
using S1Vehicles = ScheduleOne.Vehicles;
using NativeHandbrakeChange = System.Action<bool>;
#endif

namespace S1API.Internal.Vehicles
{
    /// <summary>
    /// Maps <see cref="S1API.Vehicles.LandVehicle.OnHandbrakeApplied"/> subscribers onto the native
    /// <c>OnHandbrakeChange(bool)</c> event, which replaced <c>onHandbrakeApplied</c> in game 0.4.8f5.
    /// </summary>
    /// <remarks>
    /// The forwarding delegate is kept per vehicle and handler so that removing a handler unsubscribes the exact
    /// native delegate that was added. Wrappers are created per lookup, so the state cannot live on the wrapper.
    /// </remarks>
    internal static class HandbrakeAppliedSubscriptions
    {
        private static readonly Dictionary<int, List<KeyValuePair<Action, NativeHandbrakeChange>>> ByVehicle =
            new Dictionary<int, List<KeyValuePair<Action, NativeHandbrakeChange>>>();

        /// <summary>Subscribes a handler that runs when the vehicle's handbrake becomes applied.</summary>
        internal static void Add(S1Vehicles.LandVehicle? vehicle, Action? handler)
        {
            if (ReferenceEquals(vehicle, null) || vehicle == null || handler == null)
                return;

            Action<bool> forward = Lifecycle.SceneReferences.Relay<bool>(applied =>
            {
                if (applied)
                    handler();
            }, vehicle);
            NativeHandbrakeChange native = forward;
            vehicle.OnHandbrakeChange += native;

            int key = vehicle.GetInstanceID();
            if (!ByVehicle.TryGetValue(key, out var subscriptions))
            {
                subscriptions = new List<KeyValuePair<Action, NativeHandbrakeChange>>();
                ByVehicle[key] = subscriptions;
                Lifecycle.SceneReferences.ReleaseOnUnload(() => ByVehicle.Remove(key), vehicle);
            }

            subscriptions.Add(new KeyValuePair<Action, NativeHandbrakeChange>(handler, native));
        }

        /// <summary>Removes the most recently added subscription of a handler, matching multicast delegate removal.</summary>
        internal static void Remove(S1Vehicles.LandVehicle? vehicle, Action? handler)
        {
            if (ReferenceEquals(vehicle, null) || vehicle == null || handler == null)
                return;

            int key = vehicle.GetInstanceID();
            if (!ByVehicle.TryGetValue(key, out var subscriptions))
                return;

            for (int i = subscriptions.Count - 1; i >= 0; i--)
            {
                if (subscriptions[i].Key != handler)
                    continue;

                vehicle.OnHandbrakeChange -= subscriptions[i].Value;
                subscriptions.RemoveAt(i);
                break;
            }

            if (subscriptions.Count == 0)
                ByVehicle.Remove(key);
        }
    }
}
