#if (IL2CPPMELON)
using S1Properties = Il2CppScheduleOne.Effects;
using S1MixMaps = Il2CppScheduleOne.Effects.MixMaps;
using S1Product = Il2CppScheduleOne.Product;
#elif MONOMELON
using S1Properties = ScheduleOne.Effects;
using S1MixMaps = ScheduleOne.Effects.MixMaps;
using S1Product = ScheduleOne.Product;
#endif
using System;
using System.Collections.Generic;
using S1API.Lifecycle;
using S1API.Logging;
using UnityEngine;

namespace S1API.Internal.Properties
{
    /// <summary>
    /// INTERNAL: Tracks mod-created effects so they can be (re)applied to the game each load.
    /// Effects are added to the native product effect catalog and given a position
    /// on each relevant per-drug MixerMap so they survive being mixed again without crashing the game.
    /// </summary>
    internal static class CustomEffectRegistry
    {
        private sealed class Entry
        {
            internal S1Properties.Effect S1Effect { get; set; } = null!;
            internal S1Product.EDrugType[] S1Drugs { get; set; } = Array.Empty<S1Product.EDrugType>();
            internal Vector2? MixMapPosition { get; set; }
            internal float MixMapRadius { get; set; }
        }

        private static readonly Log Logger = new Log("CustomEffectRegistry");
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Entry> Effects =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private static bool _hooked;

        /// <summary>
        /// Records a custom effect and its mixing placement, and applies it immediately if the game is running.
        /// </summary>
        internal static void Register(
            S1Properties.Effect effect,
            S1Product.EDrugType[] drugs,
            Vector2? mixMapPosition,
            float mixMapRadius)
        {
            if (effect == null)
                return;

            var id = effect.ID;
            if (string.IsNullOrWhiteSpace(id))
            {
                Logger.Warning("Custom effect has no ID; it will not be tracked.");
                return;
            }

            var entry = new Entry
            {
                S1Effect = effect,
                S1Drugs = drugs ?? Array.Empty<S1Product.EDrugType>(),
                MixMapPosition = mixMapPosition,
                MixMapRadius = mixMapRadius
            };

            lock (Gate)
            {
                Effects[id] = entry;
                EnsureHooked();
            }

            var productManager = S1Product.ProductManager.Instance;
            if (productManager != null)
                Apply(productManager, entry);
        }

        /// <summary>
        /// Returns the effect already registered under the given ID, if any. Used to keep repeated builds of
        /// the same ID idempotent instead of injecting a second object the game's lookups would not resolve to.
        /// </summary>
        internal static bool TryGetExisting(string id, out S1Properties.Effect effect)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                effect = null!;
                return false;
            }

            lock (Gate)
            {
                if (Effects.TryGetValue(id, out var entry))
                {
                    effect = entry.S1Effect;
                    return true;
                }
            }

            effect = null!;
            return false;
        }

        private static void EnsureHooked()
        {
            if (_hooked)
                return;

            // Apply on pre-load so saved products that reference a custom effect can resolve its ID during load,
            // and again on load-complete once the mixing systems (MixerMaps) are available.
            GameLifecycle.OnPreLoad += ApplyAll;
            GameLifecycle.OnLoadComplete += ApplyAll;
            _hooked = true;
        }

        private static void ApplyAll()
        {
            var productManager = S1Product.ProductManager.Instance;
            if (productManager != null)
                ApplyAll(productManager);
        }

        internal static void ApplyAll(S1Product.ProductManager productManager)
        {
            foreach (var entry in Snapshot())
                Apply(productManager, entry);
        }

        private static Entry[] Snapshot()
        {
            lock (Gate)
            {
                var snapshot = new Entry[Effects.Count];
                Effects.Values.CopyTo(snapshot, 0);
                return snapshot;
            }
        }

        private static void Apply(S1Product.ProductManager productManager, Entry entry)
        {
            if (entry.S1Effect == null)
                return;

            try
            {
                ProductEffectCatalog.EnsureRegistered(productManager, entry.S1Effect);
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to add custom effect '{entry.S1Effect.ID}' to ProductManager: {ex}");
            }

            EnsureInMixMaps(productManager, entry);
        }

        private static void EnsureInMixMaps(S1Product.ProductManager productManager, Entry entry)
        {
            try
            {
                foreach (var drug in entry.S1Drugs)
                {
                    var map = productManager.GetMixerMap(drug);
                    if (map == null || map.Effects == null)
                        continue;

                    if (ContainsEffect(map, entry.S1Effect.ID))
                        continue;

                    var mixerMapEffect = new S1MixMaps.MixerMapEffect();
                    mixerMapEffect.Property = entry.S1Effect;
                    mixerMapEffect.Position = entry.MixMapPosition ?? DefaultPosition(entry.S1Effect, map.MapRadius);
                    mixerMapEffect.Radius = entry.MixMapRadius > 0f ? entry.MixMapRadius : 0.01f;

                    map.Effects.Add(mixerMapEffect);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to place custom effect '{entry.S1Effect?.ID}' on a MixerMap: {ex}");
            }
        }

        private static bool ContainsEffect(S1MixMaps.MixerMap map, string effectId)
        {
            for (int i = 0; i < map.Effects.Count; i++)
            {
                var existing = map.Effects[i];
                if (existing?.Property != null &&
                    string.Equals(existing.Property.ID, effectId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Places the effect just outside the map so it never captures an incoming mix by default,
        /// while still giving it a valid position so re-mixing does not throw.
        /// </summary>
        private static Vector2 DefaultPosition(S1Properties.Effect effect, float mapRadius)
        {
            var hash = (effect.ID ?? string.Empty).GetHashCode() & 0x7fffffff;
            var angle = (hash % 360) * Mathf.Deg2Rad;
            var radius = (mapRadius > 0f ? mapRadius : 5f) + 1f;
            return new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }
    }
}
