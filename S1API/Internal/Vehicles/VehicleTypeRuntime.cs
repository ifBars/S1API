#if (IL2CPPMELON)
using FishNetInstanceFinder = Il2CppFishNet.InstanceFinder;
using FishNetNetworkObject = Il2CppFishNet.Object.NetworkObject;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using S1Vehicles = Il2CppScheduleOne.Vehicles;
#elif MONOMELON
using FishNetInstanceFinder = FishNet.InstanceFinder;
using FishNetNetworkObject = FishNet.Object.NetworkObject;
using S1DevUtilities = ScheduleOne.DevUtilities;
using S1Vehicles = ScheduleOne.Vehicles;
#endif
using System;
using System.Collections.Generic;
using System.Reflection;
using S1API.Internal.Utils;
using S1API.Logging;
using S1API.Vehicles;
using UnityEngine;
using Object = UnityEngine.Object;

namespace S1API.Internal.Vehicles
{
    /// <summary>
    /// INTERNAL: Builds the vehicle types mods register and hands them to the game's vehicle manager.
    /// </summary>
    /// <remarks>
    /// Each type is cloned once per game process from its base vehicle, while the clone is inactive, so no Awake runs
    /// on the template. On every <c>VehicleManager.Awake</c> the template is added to FishNet's spawnable prefabs and
    /// to <c>VehicleManager.VehiclePrefabs</c>, in registration order. The save stores only the vehicle code and
    /// <c>GetVehiclePrefab</c> looks codes up in that list, so spawning and loading by code need nothing else.
    /// </remarks>
    internal static class VehicleTypeRuntime
    {
        internal sealed class Entry
        {
            internal string Code = string.Empty;
            internal string BaseCode = string.Empty;
            internal string Name = string.Empty;
            internal float Price;
            internal float TopSpeed;
            internal Action<GameObject>? OnBuild;
            internal GameObject? Template;
            internal bool Failed;
            internal bool AddThrew;
            internal bool NotReadyWarned;
        }

        private static readonly Log Logger = new Log("VehicleTypes");
        private static readonly List<Entry> Entries = new List<Entry>();
        private static bool _applying;
        private static readonly HashSet<string> UnknownCodesWarned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static bool Register(VehicleTypeDefinition? definition)
        {
            if (definition == null)
            {
                Fail("RegisterType got no definition.");
                return false;
            }

            string code = definition.Code?.Trim() ?? string.Empty;
            string baseCode = definition.BaseCode?.Trim() ?? string.Empty;
            if (code.Length == 0)
            {
                Fail($"RegisterType from base '{baseCode}': the code is empty; the type is not added.");
                return false;
            }
            if (baseCode.Length == 0)
            {
                Fail($"Vehicle type '{code}': the base code is empty; the type is not added.");
                return false;
            }
            if (string.Equals(code, baseCode, StringComparison.OrdinalIgnoreCase))
            {
                Fail($"Vehicle type '{code}': the code equals its base code; the type is not added.");
                return false;
            }

            var entry = new Entry
            {
                Code = code,
                BaseCode = baseCode,
                Name = definition.Name ?? string.Empty,
                Price = definition.Price,
                TopSpeed = definition.TopSpeed,
                OnBuild = definition.OnBuild,
            };

            if (Find(code) != null)
            {
                Fail($"Vehicle type '{code}' is already registered; the second registration is ignored.");
                return false;
            }
            Entries.Add(entry);

            Debug($"Vehicle type '{code}' registered (base '{baseCode}').");

            // A mod that registers after the world loaded still gets its type, without waiting for the next load.
            S1Vehicles.VehicleManager? manager = (CurrentManagerForTesting ?? CurrentManager)();
            // The reference check comes first: the Unity null check needs the engine, which tests do not have.
            if (manager is not null && manager != null)
            {
                WarnLateInCoop(code, InCoopSession());
                // Registered from an OnBuild during a pass: that pass adds it before raising the event.
                if (_applying)
                    return true;
                Apply(manager);
                // Building at once can fail (code taken, base missing); the caller then gets false, as documented.
                return IsRegistered(code);
            }
            return true;
        }

        internal static bool IsRegistered(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return false;
            Entry? entry = Find(code!.Trim());
            return entry != null && !entry.Failed && !entry.AddThrew;
        }

        /// <summary>
        /// Adds every registered type to this vehicle manager, then raises <see cref="VehicleRegistry.OnTypesRegistered"/>.
        /// </summary>
        internal static void Apply(S1Vehicles.VehicleManager manager)
        {
            if (manager == null)
            {
                Warn("Vehicle types not applied: there is no VehicleManager.");
                return;
            }

            if (Entries.Count == 0)
                return;

            bool complete = true;
            _applying = true;
            try
            {
                // An OnBuild may register more types; keep going until no new entries were added.
                for (int done = 0; done < Entries.Count;)
                {
                    Entry[] batch = Entries.GetRange(done, Entries.Count - done).ToArray();
                    done = Entries.Count;
                    foreach (Entry entry in batch)
                    {
                        try
                        {
                            if (ApplyOne(manager, entry))
                                entry.AddThrew = false;
                            else
                                complete = false;
                        }
                        catch (Exception ex)
                        {
                            // Not Failed: the next VehicleManager.Awake retries (ApplyOne skips a prefab that is already
                            // spawnable or listed), and IsTypeRegistered stays false until an add succeeds.
                            entry.AddThrew = true;
                            complete = false;
                            Fail($"Vehicle type '{entry.Code}' could not be added; the next world load retries it. {ex}");
                        }
                    }
                }
            }
            finally
            {
                _applying = false;
            }

            // With a type missing from the manager the event would announce a state that is not there.
            if (complete)
                VehicleRegistry.RaiseTypesRegistered();
        }

        /// <returns>False when the type could not be added yet but a later world load can still add it.</returns>
        private static bool ApplyOne(S1Vehicles.VehicleManager manager, Entry entry)
        {
            if (entry.Failed)
                return true;

            if (entry.Template == null && !Build(manager, entry))
                return true;

            S1Vehicles.LandVehicle vehicle = entry.Template!.GetComponent<S1Vehicles.LandVehicle>();
            FishNetNetworkObject networkObject = entry.Template.GetComponent<FishNetNetworkObject>();

            var spawnables = FishNetInstanceFinder.NetworkManager?.SpawnablePrefabs;
            if (spawnables == null)
            {
                if (!entry.NotReadyWarned)
                {
                    entry.NotReadyWarned = true;
                    Warn($"Vehicle type '{entry.Code}': FishNet's spawnable prefabs are not available yet, so the type is missing from this world until the next VehicleManager.Awake. A saved vehicle of this type is skipped on load.");
                }
                return false;
            }
            if (!IsSpawnable(networkObject))
                global::S1API.Entities.NPC.RegisterSpawnablePrefabInOrder(spawnables, networkObject);

            var prefabs = manager.VehiclePrefabs;
            for (int i = 0; i < prefabs.Count; i++)
            {
                if (prefabs[i] == vehicle)
                {
                    Debug($"Vehicle type '{entry.Code}' is already in this VehicleManager.");
                    return true;
                }
            }

            S1Vehicles.LandVehicle? taken = manager.GetVehiclePrefab(entry.Code);
            if (taken != null)
            {
                entry.Failed = true;
                Fail($"Vehicle type '{entry.Code}': the code is already used by '{taken.VehicleName}' ({taken.gameObject.name}); the type is not added.");
                return true;
            }

            prefabs.Add(vehicle);
            Debug($"Vehicle type '{entry.Code}' added as vehicle prefab #{prefabs.Count - 1}, FishNet prefab id {networkObject.PrefabId}.");
            return true;
        }

        private static bool Build(S1Vehicles.VehicleManager manager, Entry entry)
        {
            S1Vehicles.LandVehicle? taken = manager.GetVehiclePrefab(entry.Code);
            if (taken != null)
            {
                entry.Failed = true;
                Fail($"Vehicle type '{entry.Code}': the code is already used by '{taken.VehicleName}' ({taken.gameObject.name}); the type is not added.");
                return false;
            }

            S1Vehicles.LandVehicle? donor = manager.GetVehiclePrefab(entry.BaseCode);
            if (donor == null)
            {
                entry.Failed = true;
                Fail($"Vehicle type '{entry.Code}': base vehicle '{entry.BaseCode}' does not exist; the type is not added.");
                return false;
            }

            GameObject clone = InactiveObjectCloner.CloneGameObject(donor.gameObject);
            try
            {
                clone.name = "S1API_Vehicle_" + entry.Code;
                clone.transform.position = new Vector3(0f, -100f, 0f);
                clone.transform.rotation = Quaternion.identity;
                Object.DontDestroyOnLoad(clone);

                S1Vehicles.LandVehicle vehicle = clone.GetComponent<S1Vehicles.LandVehicle>();
                if (clone.GetComponent<FishNetNetworkObject>() == null)
                    throw new InvalidOperationException($"base vehicle '{entry.BaseCode}' has no FishNet NetworkObject");

                SetMember(vehicle, "vehicleCode", entry.Code, entry);
                // Game 0.4.8 reads the name from a LocalizedString; VehicleNamePatches returns entry.Name for the code.
                if (entry.Price >= 0f)
                    SetMember(vehicle, "vehiclePrice", entry.Price, entry);
                if (entry.TopSpeed >= 0f)
                    vehicle.TopSpeed = entry.TopSpeed;
                if (!string.Equals(vehicle.VehicleCode, entry.Code, StringComparison.Ordinal))
                    throw new InvalidOperationException($"the clone kept the code '{vehicle.VehicleCode}'");
            }
            catch (Exception ex)
            {
                entry.Failed = true;
                Object.DestroyImmediate(clone);
                Fail($"Vehicle type '{entry.Code}' could not be built from '{entry.BaseCode}'; the type is not added. {ex.Message}");
                return false;
            }

            if (entry.OnBuild != null)
            {
                try
                {
                    entry.OnBuild(clone);
                }
                catch (Exception ex)
                {
                    Fail($"Vehicle type '{entry.Code}': OnBuild of {OwnerOf(entry.OnBuild)} threw; the type is added with the changes it made before that. {ex}");
                }
                // FishNet's spawnable registration matches prefabs by name, so the root keeps its unique name.
                clone.name = "S1API_Vehicle_" + entry.Code;
            }

            entry.Template = clone;
            Debug($"Vehicle type '{entry.Code}' built from '{entry.BaseCode}'.");
            return true;
        }

        private static void SetMember(S1Vehicles.LandVehicle vehicle, string member, object value, Entry entry)
        {
            if (!ReflectionUtils.TrySetFieldOrProperty(vehicle, member, value))
                throw new InvalidOperationException($"LandVehicle.{member} could not be set for '{entry.Code}'");
        }

        private static bool IsSpawnable(FishNetNetworkObject networkObject)
        {
            var spawnables = FishNetInstanceFinder.NetworkManager?.SpawnablePrefabs;
            if (spawnables == null)
                return false;

            int count = spawnables.GetObjectCount();
            for (int i = 0; i < count; i++)
            {
                if (spawnables.GetObject(true, i) == networkObject)
                    return true;
            }
            return false;
        }

        private static S1Vehicles.VehicleManager? CurrentManager()
        {
            try
            {
                return S1DevUtilities.NetworkSingleton<S1Vehicles.VehicleManager>.InstanceExists
                    ? S1DevUtilities.NetworkSingleton<S1Vehicles.VehicleManager>.Instance
                    : null;
            }
            catch (Exception ex)
            {
                Warn($"VehicleManager could not be read; types are added at the next VehicleManager.Awake. {ex.Message}");
                return null;
            }
        }

        // A late type joins FishNet's spawnable prefabs at a later index than on a peer that registered it at
        // startup, so the prefab ID that spawns it can point at another prefab on the other side.
        internal static void WarnLateInCoop(string code, bool inCoop)
        {
            if (inCoop)
                Warn($"Vehicle type '{code}' was registered after the world loaded in a co-op session; FishNet prefab IDs may differ between host and client. Register it in OnInitializeMelon.");
        }

        /// <summary>
        /// Warns once per code that a saved vehicle of this code is skipped.
        /// </summary>
        internal static void WarnUnknownSavedCode(string? code)
        {
            string key = code ?? string.Empty;
            if (UnknownCodesWarned.Add(key))
                Warn($"A saved vehicle has the code '{key}', which no vehicle type provides (the mod that registered it may be removed). It is skipped and the other vehicles still load; saving drops it.");
        }

        // Co-op means a client connected to a remote host, or a host with at least one remote client.
        private static bool InCoopSession()
        {
            try
            {
                var nm = FishNetInstanceFinder.NetworkManager;
                if (nm == null)
                    return false;
                if (nm.IsClientOnly)
                    return true;
                return nm.IsServer && nm.ServerManager != null && nm.ServerManager.Clients.Count > 1;
            }
            catch (Exception ex)
            {
                Warn($"The co-op state could not be read; no prefab ID warning for a late type. {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// INTERNAL: The display name of a built type that sets one, looked up by vehicle code.
        /// </summary>
        internal static bool TryGetDisplayName(string? code, out string name)
        {
            name = string.Empty;
            if (Entries.Count == 0 || string.IsNullOrEmpty(code))
                return false;
            Entry? entry = Find(code!);
            if (entry == null || entry.Template is null || entry.Name.Length == 0)
                return false;
            name = entry.Name;
            return true;
        }

        internal static Entry? Find(string code)
        {
            foreach (Entry entry in Entries)
            {
                if (string.Equals(entry.Code, code, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }
            return null;
        }

        internal static string OwnerOf(Delegate handler)
        {
            Assembly? assembly = handler.Method?.DeclaringType?.Assembly;
            return assembly?.GetName().Name ?? "unknown mod";
        }

        /// <summary>
        /// INTERNAL: Removes every registered type. Only for tests.
        /// </summary>
        internal static void ResetForTesting()
        {
            Entries.Clear();
            UnknownCodesWarned.Clear();
        }

        /// <summary>
        /// INTERNAL: Replaces the lookup of the loaded world's vehicle manager. Only for tests, which have no game.
        /// </summary>
        internal static Func<S1Vehicles.VehicleManager?>? CurrentManagerForTesting { get; set; }

        /// <summary>
        /// INTERNAL: Receives log lines instead of MelonLoader while set. Only for tests, which run without MelonLoader.
        /// </summary>
        internal static Action<string>? LogSinkForTesting { get; set; }

        internal static void Debug(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("debug: " + message);
            else
                Logger.Debug(message);
        }

        internal static void Warn(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("warn: " + message);
            else
                Logger.Warning(message);
        }

        internal static void Fail(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("error: " + message);
            else
                Logger.Error(message);
        }
    }
}
