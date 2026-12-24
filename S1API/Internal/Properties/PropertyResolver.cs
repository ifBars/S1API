#if (IL2CPPMELON)
using S1Product = Il2CppScheduleOne.Product;
using S1Properties = Il2CppScheduleOne.Effects;
#elif MONOMELON
using S1Product = ScheduleOne.Product;
using S1Properties = ScheduleOne.Effects;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Properties;
using UnityEngine;
using S1API.Properties.Interfaces;

namespace S1API.Internal.Properties
{
    /// <summary>
    /// INTERNAL: Resolves API property wrappers/tokens to runtime game properties.
    /// </summary>
    internal static class PropertyResolver
    {
        private static readonly string[] SearchPaths =
        {
            "Properties/Tier1",
            "Properties/Tier2",
            "Properties/Tier3",
            "Properties/Tier4",
            "Properties/Tier5"
        };

        internal static List<S1Properties.Effect> ResolveToGameProperties(IEnumerable<PropertyBase> items)
        {
            var results = new List<S1Properties.Effect>();
            if (items == null)
                return results;

            foreach (var item in items)
            {
                if (item == null)
                    continue;

                // Direct wrapper around a game property
                if (item is ProductPropertyWrapper wrapper)
                {
                    var inner = wrapper.InnerProperty;
                    if (inner != null && !results.Contains(inner))
                        results.Add(inner);
                    continue;
                }

                // Token: resolve by ID first, then by Unity name
                var found = FindByIdOrName(item.ID, item.name);
                if (found != null && !results.Contains(found))
                    results.Add(found);
            }

            return results;
        }

        internal static List<S1Properties.Effect> ResolveToGamePropertiesById(IEnumerable<string> ids)
        {
            var results = new List<S1Properties.Effect>();
            if (ids == null)
                return results;

            foreach (string id in ids)
            {
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                var effect = FindByIdOrName(id, string.Empty);
                if (effect != null && !results.Contains(effect))
                    results.Add(effect);
            }

            return results;
        }

        private static S1Properties.Effect? FindByIdOrName(string id, string unityName)
        {
            var idNorm = (id ?? string.Empty).Trim();
            var nameNorm = (unityName ?? string.Empty).Trim();

            var productManager = S1Product.ProductManager.Instance;
            if (productManager != null)
            {
                var catalog = ProductEffectCatalog.Get(productManager);
                if (catalog != null)
                {
                    var match = FindIn(catalog, idNorm, nameNorm);
                    if (match != null)
                        return match;
                }
            }

            if (CustomEffectRegistry.TryGetExisting(idNorm, out var registered))
                return registered;

            foreach (var path in SearchPaths)
            {
                var props = Resources.LoadAll<S1Properties.Effect>(path);
                if (props == null || props.Length == 0)
                    continue;

                var match = FindIn(props, idNorm, nameNorm);
                if (match != null)
                    return match;
            }

            return null;
        }

        private static S1Properties.Effect? FindIn(
            IEnumerable<S1Properties.Effect> effects, string id, string unityName)
        {
            if (id.Length != 0)
            {
                var byId = effects.FirstOrDefault(effect =>
                    effect != null && string.Equals(effect.ID, id, StringComparison.OrdinalIgnoreCase));
                if (byId != null)
                    return byId;
            }

            return unityName.Length != 0
                ? effects.FirstOrDefault(effect =>
                    effect != null && string.Equals(effect.name, unityName, StringComparison.OrdinalIgnoreCase))
                : null;
        }
    }
}


