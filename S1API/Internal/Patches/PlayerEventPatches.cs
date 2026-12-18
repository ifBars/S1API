#if (IL2CPPMELON)
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
using S1Product = Il2CppScheduleOne.Product;
using S1Vehicles = Il2CppScheduleOne.Vehicles;
using S1NetObject = Il2CppFishNet.Object.NetworkObject;
#elif (MONOMELON)
using S1PlayerScripts = ScheduleOne.PlayerScripts;
using S1Product = ScheduleOne.Product;
using S1Vehicles = ScheduleOne.Vehicles;
using S1NetObject = FishNet.Object.NetworkObject;
#endif

using System;
using System.Linq;
using HarmonyLib;
using S1API.Entities;
using S1API.Internal.Entities;
using S1API.Products;
using S1API.Vehicles;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Raises the consume and vehicle events of <see cref="Player"/>. Each patch returns before the player
    /// lookup while no player has a handler for its event; the remote vehicle record is kept up to date regardless,
    /// so a later subscriber sees correct exits.
    /// </summary>
    [HarmonyPatch]
    internal static class PlayerEventPatches
    {
        /// <summary>Last synced vehicle per remote player, keyed by Unity instance ids.</summary>
        internal static readonly RemoteVehicleTracker<S1NetObject> RemoteVehicles = new RemoteVehicleTracker<S1NetObject>();

        /// <summary>True while the game's ConsumeProduct runs, so the internal postfix leaves that consume to it.</summary>
        private static bool _inConsumeProduct;

        [HarmonyPatch(typeof(S1PlayerScripts.Player), nameof(S1PlayerScripts.Player.ConsumeProduct))]
        [HarmonyPrefix]
        private static void ConsumeProductPrefix() => _inConsumeProduct = true;

        /// <summary>
        /// Raises <see cref="Player.OnProductConsumed"/> after the game's consume call. On 0.4.7 IL2CPP the internal
        /// consume step is inlined into this method, so this is the only patch that fires there.
        /// </summary>
        [HarmonyPatch(typeof(S1PlayerScripts.Player), nameof(S1PlayerScripts.Player.ConsumeProduct))]
        [HarmonyPostfix]
        private static void ConsumeProductPostfix(S1PlayerScripts.Player __instance, S1Product.ProductItemInstance product)
        {
            _inConsumeProduct = false;
            RaiseProductConsumed(__instance, product, onlyForOwner: false);
        }

        /// <summary>
        /// Raises <see cref="Player.OnProductConsumed"/> for a local consume that did not go through ConsumeProduct:
        /// on 0.4.8 IL2CPP the game's callers inline ConsumeProduct and call this step directly. A remote player's
        /// consume also arrives here and raises nothing.
        /// </summary>
        [HarmonyPatch(typeof(S1PlayerScripts.Player), "ConsumeProductInternal")]
        [HarmonyPostfix]
        private static void ConsumeProductInternalPostfix(S1PlayerScripts.Player __instance, S1Product.ProductItemInstance product)
        {
            if (!_inConsumeProduct)
                RaiseProductConsumed(__instance, product, onlyForOwner: true);
        }

        private static void RaiseProductConsumed(S1PlayerScripts.Player native, S1Product.ProductItemInstance product, bool onlyForOwner)
        {
            if (!Player.AnyProductConsumedHandlers)
                return;
            try
            {
                if (onlyForOwner && !native.IsOwner)
                    return;
                var player = Resolve(native, "a consumed product");
                if (player == null || !player.HasProductConsumedHandlers)
                    return;
                if (product == null)
                {
                    EntityEventInvoker.Warn($"{player.Name} consumed a null product; OnProductConsumed not raised.");
                    return;
                }
                player.RaiseProductConsumed(new ProductInstance(product));
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnProductConsumed failed: {ex}");
            }
        }

        /// <summary>
        /// Raises <see cref="Player.OnEnterVehicle"/> after the local player entered a vehicle. The game also calls this
        /// for a remote player that is already seated when it spawns on a joining client; that call goes through
        /// <see cref="RemoteVehicles"/> like the synced change, so the entry is raised once and the later exit is seen.
        /// </summary>
        [HarmonyPatch(typeof(S1PlayerScripts.Player), nameof(S1PlayerScripts.Player.EnterVehicle))]
        [HarmonyPostfix]
        private static void EnterVehiclePostfix(S1PlayerScripts.Player __instance, S1Vehicles.LandVehicle vehicle)
        {
            try
            {
                if (!__instance.IsOwner)
                {
                    ApplyRemoteVehicle(__instance, vehicle != null ? vehicle.NetworkObject : null);
                    return;
                }
                if (!Player.AnyEnterVehicleHandlers)
                    return;
                var player = Resolve(__instance, "a vehicle entry");
                if (player == null || !player.HasEnterVehicleHandlers)
                    return;
                var wrapped = Wrap(player, vehicle, nameof(Player.OnEnterVehicle));
                if (wrapped != null)
                    player.RaiseEnterVehicle(wrapped);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnEnterVehicle failed: {ex}");
            }
        }

        /// <summary>
        /// Raises <see cref="Player.OnExitingVehicle"/> before the game moves the body. The state hands the vehicle
        /// to the postfix, as the game clears the current vehicle during the exit and ignores an exit without one.
        /// </summary>
        [HarmonyPatch(typeof(S1PlayerScripts.Player), nameof(S1PlayerScripts.Player.ExitVehicle))]
        [HarmonyPrefix]
        private static void ExitVehiclePrefix(S1PlayerScripts.Player __instance, out LandVehicle? __state)
        {
            __state = null;
            if (!Player.AnyExitingVehicleHandlers && !Player.AnyExitVehicleHandlers)
                return;
            try
            {
                var player = Resolve(__instance, "a vehicle exit");
                if (player == null || (!player.HasExitingVehicleHandlers && !player.HasExitVehicleHandlers))
                    return;
                var netObject = __instance.CurrentVehicle;
                if (netObject == null)
                    return;
                var vehicle = Wrap(player, netObject.GetComponent<S1Vehicles.LandVehicle>(), nameof(Player.OnExitVehicle));
                if (vehicle == null)
                    return;
                __state = vehicle;
                player.RaiseExitingVehicle(vehicle);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnExitingVehicle failed: {ex}");
            }
        }

        /// <summary>Raises <see cref="Player.OnExitVehicle"/> after the local player left a vehicle.</summary>
        [HarmonyPatch(typeof(S1PlayerScripts.Player), nameof(S1PlayerScripts.Player.ExitVehicle))]
        [HarmonyPostfix]
        private static void ExitVehiclePostfix(S1PlayerScripts.Player __instance, LandVehicle? __state)
        {
            if (__state == null)
                return;
            try
            {
                Resolve(__instance, "a vehicle exit")?.RaiseExitVehicle(__state);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnExitVehicle failed: {ex}");
            }
        }

        /// <summary>
        /// Raises <see cref="Player.OnExitVehicle"/> and <see cref="Player.OnEnterVehicle"/> for a remote player when
        /// the synced vehicle arrives. The game skips the owner here (its own enter and exit calls cover that).
        /// </summary>
        [HarmonyPatch(typeof(S1PlayerScripts.Player), "CurrentVehicleChanged")]
        [HarmonyPostfix]
        private static void CurrentVehicleChangedPostfix(S1PlayerScripts.Player __instance, S1NetObject oldVeh, S1NetObject newVeh, bool asServer)
        {
            try
            {
                if (__instance.IsOwner || oldVeh == newVeh)
                    return;
                ApplyRemoteVehicle(__instance, newVeh);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising the vehicle events for a synced change failed: {ex}");
            }
        }

        /// <summary>
        /// Records the vehicle a remote player is in and raises what changed. <see cref="RemoteVehicles"/> drops the
        /// repeated report a host gets for one change and the second report a joining client gets for a seated player.
        /// </summary>
        private static void ApplyRemoteVehicle(S1PlayerScripts.Player native, S1NetObject? current)
        {
            var vehicleKey = current != null ? current.GetInstanceID() : 0;
            var change = RemoteVehicles.Apply(native.GetInstanceID(), current != null ? current : null, vehicleKey);
            if (!change.Changed || (!Player.AnyExitVehicleHandlers && !Player.AnyEnterVehicleHandlers))
                return;

            var player = Resolve(native, "a synced vehicle change");
            if (player == null)
                return;
            if (!ReferenceEquals(change.Left, null) && player.HasExitVehicleHandlers)
            {
                // The vehicle left may be destroyed already, for example when it despawned with the player in it.
                if (change.Left == null)
                    EntityEventInvoker.Debug($"{player.Name} left a vehicle that no longer exists; OnExitVehicle not raised.");
                else
                {
                    var left = Wrap(player, change.Left.GetComponent<S1Vehicles.LandVehicle>(), nameof(Player.OnExitVehicle));
                    if (left != null)
                        player.RaiseExitVehicle(left);
                }
            }
            if (change.Entered != null && player.HasEnterVehicleHandlers)
            {
                var entered = Wrap(player, change.Entered.GetComponent<S1Vehicles.LandVehicle>(), nameof(Player.OnEnterVehicle));
                if (entered != null)
                    player.RaiseEnterVehicle(entered);
            }
        }

        /// <summary>Forgets a player's synced vehicle; called from the player's destroy patch.</summary>
        internal static void ForgetRemoteVehicle(S1PlayerScripts.Player native)
        {
            if (RemoteVehicles.Forget(native.GetInstanceID()) && EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug("Forgot the synced vehicle of a destroyed player.");
        }

        private static LandVehicle? Wrap(Player player, S1Vehicles.LandVehicle? vehicle, string eventName)
        {
            var wrapped = vehicle != null ? VehicleRegistry.Wrap(vehicle) : null;
            if (wrapped == null)
                EntityEventInvoker.Warn($"{player.Name} used a vehicle S1API has no wrapper for; {eventName} not raised.");
            return wrapped;
        }

        private static Player? Resolve(S1PlayerScripts.Player native, string what)
        {
            var player = Player.All.FirstOrDefault(p => p.S1Player == native);
            if (player == null)
                EntityEventInvoker.Warn($"A player without an S1API wrapper reported {what}; no event raised.");
            return player;
        }
    }
}
