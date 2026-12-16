#if IL2CPPMELON
using S1Map = Il2CppScheduleOne.Map;
using S1Cartel = Il2CppScheduleOne.Cartel;
using S1Audio = Il2CppScheduleOne.Audio;
#elif MONOMELON
using S1Map = ScheduleOne.Map;
using S1Cartel = ScheduleOne.Cartel;
using S1Audio = ScheduleOne.Audio;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Leveling;
using S1API.Lifecycle;
using S1API.Logging;
using S1API.Map;
using UnityEngine;

namespace S1API.Internal.Map
{
    /// <summary>
    /// INTERNAL: One registered custom region and the game objects built for it in the running world.
    /// </summary>
    internal sealed class CustomRegionEntry
    {
        internal CustomRegionEntry(RegionDefinition definition)
        {
            Id = definition.Id;
            Definition = definition;
            Handle = new RegionHandle(this);
        }

        internal string Id { get; }
        internal RegionDefinition Definition { get; set; }
        internal RegionHandle Handle { get; }

        /// <summary>The number the game sees, valid once the registry is frozen.</summary>
        internal int Value = -1;

        internal S1Map.MapRegionData? MapData;
        internal S1Cartel.CartelInfluence.RegionInfluenceData? InfluenceData;
        internal S1Audio.PolygonalZone? Zone;

        /// <summary>
        /// Set when a rank change unlocked the region, so the rank up the game raises next announces it; cleared by
        /// that rank up.
        /// </summary>
        internal bool UnlockedByRankChange;

        /// <summary>Set by Unregister while the world is built; the entry leaves the registry when that world ends.</summary>
        internal bool RemovePending;

        /// <summary>
        /// Writers of the region number into objects built before the numbers are fixed (NPC prefabs). Each one runs
        /// again whenever the numbers are fixed for a world, since the numbers can differ between worlds.
        /// </summary>
        internal readonly List<RegionPlacement> Placements = new List<RegionPlacement>();
    }

    /// <summary>INTERNAL: Writes a region number into an object that keeps it, such as an NPC prefab.</summary>
    internal sealed class RegionPlacement
    {
        internal RegionPlacement(string label, Action<int> apply)
        {
            Label = label;
            Apply = apply;
        }

        internal string Label { get; }
        internal Action<int> Apply { get; }
    }

    /// <summary>
    /// INTERNAL: Holds the registered custom regions and gives them numbers above the highest vanilla region.
    /// </summary>
    /// <remarks>
    /// Numbers follow the sorted ids, not the registration order, so every machine of a co-op session that has the
    /// same regions registered agrees on them whatever the mod load order. They are fixed when the first world loads.
    /// Registration and world building run on Unity's main thread.
    /// </remarks>
    internal static class CustomRegionRegistry
    {
        private static readonly Log Logger = new Log("CustomRegions");
        private static readonly List<CustomRegionEntry> Entries = new List<CustomRegionEntry>();
        private static bool _frozen;
        private static bool _lifecycleHooked;
        private static int? _firstValue;

        /// <summary>The first number used for custom regions: one above the highest vanilla region.</summary>
        internal static int FirstValue
        {
            get
            {
                if (_firstValue.HasValue) return _firstValue.Value;
                int max = -1;
                foreach (object value in Enum.GetValues(typeof(S1Map.EMapRegion)))
                    max = Math.Max(max, Convert.ToInt32(value));
                _firstValue = max + 1;
                return _firstValue.Value;
            }
        }

        /// <summary>
        /// Receives the log lines instead of MelonLoader in the unit tests, where MelonLogger throws because no
        /// MelonLoader runtime is set up.
        /// </summary>
        internal static Action<string, string>? LogSinkForTesting;

        internal static void Debug(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("debug", message);
            else Logger.Debug(message);
        }

        internal static void Warn(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("warn", message);
            else Logger.Warning(message);
        }

        internal static void Error(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("error", message);
            else Logger.Error(message);
        }

        internal static RegionHandle Register(RegionDefinition def)
        {
            Validate(def);
            RegionDefinition snapshot = Snapshot(def);
            CustomRegionEntry? existing = Find(snapshot.Id);
            if (existing != null)
            {
                existing.Definition = snapshot;
                existing.RemovePending = false;
                if (existing.MapData != null)
                    Warn($"Region '{existing.Id}' was registered again while its world is running; the new definition applies after the next world load.");
                else
                    Debug($"Region '{existing.Id}' registered again; the new definition replaces the old one.");
                return existing.Handle;
            }

            var entry = new CustomRegionEntry(snapshot);
            Entries.Add(entry);
            if (_frozen)
            {
                entry.Value = Entries.Max(e => e.Value) + 1;
                Warn($"Region '{entry.Id}' was registered after the first world loaded and got number {entry.Value}; register regions before the world loads so the numbers do not depend on the registration order.");
            }
            else
            {
                AssignSorted();
                Debug($"Region '{entry.Id}' registered ('{snapshot.Name}', {snapshot.Polygon.Length} points).");
            }
            HookLifecycle();
            return entry.Handle;
        }

        private static void HookLifecycle()
        {
            if (_lifecycleHooked) return;
            _lifecycleHooked = true;
            GameLifecycle.OnPreSceneChange += CustomRegionWorld.ResetWorld;
            GameLifecycle.OnPreLoad += CustomRegionWorld.HookRankEvents;
            GameLifecycle.OnLoadComplete += CustomRegionWorld.OnLoadComplete;
            LevelManager.RankChangedInternal += CustomRegionWorld.OnRankChanged;
            LevelManager.RankUpInternal += CustomRegionWorld.OnRankUp;
        }

        internal static void Validate(RegionDefinition def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (string.IsNullOrWhiteSpace(def.Id))
                throw new ArgumentException("The region id must not be empty.", nameof(def));
            if (string.IsNullOrWhiteSpace(def.Name))
                throw new ArgumentException($"Region '{def.Id}' needs a name.", nameof(def));
            if (float.IsNaN(def.StartInfluence) || def.StartInfluence < 0f || def.StartInfluence > 1f)
                throw new ArgumentException($"Region '{def.Id}' start influence must be from 0 to 1.", nameof(def));
            if (def.Polygon == null || def.Polygon.Length < 3)
                throw new ArgumentException($"Region '{def.Id}' needs a polygon of at least three points.", nameof(def));
            foreach (Vector2 p in def.Polygon)
            {
                if (float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.y))
                    throw new ArgumentException($"Region '{def.Id}' polygon holds a point that is not a finite number.", nameof(def));
            }
            if (!Enum.IsDefined(typeof(Region), def.StandIn))
                throw new ArgumentException($"Region '{def.Id}' stand-in must be a vanilla region.", nameof(def));
            if (def.UnlockRank.HasValue && !Enum.IsDefined(typeof(Rank), def.UnlockRank.Value))
                throw new ArgumentException($"Region '{def.Id}' unlock rank {(int)def.UnlockRank.Value} is not a rank of the game.", nameof(def));
        }

        private static RegionDefinition Snapshot(RegionDefinition def) => new RegionDefinition
        {
            Id = def.Id.Trim(),
            Name = def.Name,
            UnlockRank = def.UnlockRank,
            StartInfluence = def.StartInfluence,
            UnlockNoticeImage = def.UnlockNoticeImage,
            Polygon = (Vector2[])def.Polygon.Clone(),
            StandIn = def.StandIn,
        };

        private static void AssignSorted()
        {
            int next = FirstValue;
            foreach (CustomRegionEntry entry in Entries.OrderBy(e => e.Id, StringComparer.Ordinal))
                entry.Value = next++;
        }

        internal static CustomRegionEntry? Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return Entries.FirstOrDefault(e => string.Equals(e.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The entry that owns a game region number, or null for vanilla and unknown numbers.</summary>
        internal static CustomRegionEntry? Find(int value)
        {
            if (value < FirstValue || !_frozen) return null;
            return Entries.FirstOrDefault(e => e.Value == value);
        }

        internal static bool IsCustom(S1Map.EMapRegion region) => Find((int)region) != null;

        internal static IReadOnlyList<RegionHandle> Handles() =>
            Entries.Where(e => !e.RemovePending).Select(e => e.Handle).ToList();

        /// <summary>
        /// Takes a region out of the registry. A region of a built world stays in that world and leaves the registry
        /// when the world ends, so the vanilla code that already holds it keeps working until then.
        /// </summary>
        internal static bool Unregister(RegionHandle handle)
        {
            if (handle == null) throw new ArgumentNullException(nameof(handle));
            CustomRegionEntry entry = handle.Entry;
            if (!Entries.Contains(entry) || entry.RemovePending) return false;
            if (entry.MapData != null)
            {
                entry.RemovePending = true;
                Debug($"Region '{entry.Id}' unregistered; it leaves the registry when its world ends.");
                return true;
            }
            Entries.Remove(entry);
            if (!_frozen) AssignSorted();
            Debug($"Region '{entry.Id}' unregistered.");
            return true;
        }

        /// <summary>
        /// Keeps an object that stores a region number (an NPC prefab) on the number of this region. The number is
        /// written now if the numbers are fixed, and again every time they are fixed for a world.
        /// </summary>
        internal static void Place(RegionHandle handle, string label, Action<int> apply)
        {
            if (handle == null) throw new ArgumentNullException(nameof(handle));
            if (apply == null) throw new ArgumentNullException(nameof(apply));
            CustomRegionEntry entry = handle.Entry;
            if (!Entries.Contains(entry))
            {
                Warn($"{label} was placed in region '{entry.Id}', which is no longer registered; it keeps its current region.");
                return;
            }
            var placement = new RegionPlacement(label, apply);
            entry.Placements.Add(placement);
            if (IsAssigned(entry)) ApplyPlacement(entry, placement);
            else Debug($"{label} is placed in region '{entry.Id}' once the region numbers are fixed.");
        }

        private static void ApplyPlacement(CustomRegionEntry entry, RegionPlacement placement)
        {
            try
            {
                placement.Apply(entry.Value);
                Debug($"{placement.Label} placed in region '{entry.Id}' ({entry.Value}).");
            }
            catch (Exception ex)
            {
                Error($"Placing {placement.Label} in region '{entry.Id}' failed; it keeps its last region: {ex}");
            }
        }

        /// <summary>Drops the entries that were unregistered while their world was built.</summary>
        internal static void RemovePendingEntries()
        {
            int removed = Entries.RemoveAll(e => e.RemovePending);
            if (removed > 0) Debug($"{removed} unregistered regions left the registry.");
        }

        /// <summary>The entries in number order, after fixing the numbers if that has not happened yet.</summary>
        internal static IReadOnlyList<CustomRegionEntry> Freeze()
        {
            if (!_frozen)
            {
                Entries.RemoveAll(e => e.RemovePending);
                AssignSorted();
                _frozen = true;
                Debug($"{Entries.Count} custom regions numbered from {FirstValue}: " +
                      string.Join(", ", Entries.OrderBy(e => e.Value).Select(e => $"{e.Id}={e.Value}")));
                foreach (CustomRegionEntry entry in Entries)
                    foreach (RegionPlacement placement in entry.Placements)
                        ApplyPlacement(entry, placement);
            }
            return Entries.OrderBy(e => e.Value).ToList();
        }

        internal static IReadOnlyList<CustomRegionEntry> Current() => Entries.OrderBy(e => e.Value).ToList();

        internal static bool IsAssigned(CustomRegionEntry entry) => _frozen && entry.Value >= 0;

        internal static bool HasEntries => Entries.Count > 0;

        /// <summary>Allows new numbers to be given when the next world loads.</summary>
        internal static void Unfreeze() => _frozen = false;

        internal static void ResetForTesting()
        {
            Entries.Clear();
            _frozen = false;
        }
    }
}
