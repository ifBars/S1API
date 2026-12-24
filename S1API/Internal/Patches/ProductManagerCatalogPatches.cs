#if (IL2CPPMELON)
using S1Product = Il2CppScheduleOne.Product;
using S1Properties = Il2CppScheduleOne.Effects;
using StringList = Il2CppSystem.Collections.Generic.List<string>;
using EffectList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>;
#elif MONOMELON
using S1Product = ScheduleOne.Product;
using S1Properties = ScheduleOne.Effects;
using StringList = System.Collections.Generic.List<string>;
using EffectList = System.Collections.Generic.List<ScheduleOne.Effects.Effect>;
#endif
using System;
using HarmonyLib;
using S1API.Internal.Products;
using S1API.Internal.Properties;
using S1API.Logging;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Reconciles registered metadata at manager startup and recovers effects omitted by native ID lookup.
    /// </summary>
    [HarmonyPatch(typeof(S1Product.ProductManager))]
    internal static class ProductManagerCatalogPatches
    {
        private static readonly Log Logger = new Log("ProductManagerCatalogPatches");

        private static readonly S1Product.EDrugType[] MixDrugs =
        {
            S1Product.EDrugType.Marijuana,
            S1Product.EDrugType.Methamphetamine,
            S1Product.EDrugType.Cocaine,
            S1Product.EDrugType.Shrooms
        };

        [HarmonyPatch(nameof(S1Product.ProductManager.Awake))]
        [HarmonyPostfix]
        private static void AwakePostfix(S1Product.ProductManager __instance)
        {
            CustomEffectRegistry.ApplyAll(__instance);
            ProductKindMetadataRegistrationRegistry.ApplyAll("ProductManager.Awake");
        }

        [HarmonyPatch("GetEffectsFromIDs", new[] { typeof(StringList) })]
        [HarmonyPostfix]
        private static void GetEffectsFromIdsPostfix(
            S1Product.ProductManager __instance, StringList __0, EffectList __result)
        {
            try
            {
                if (__0 == null || __result == null)
                    return;

                for (int i = 0; i < __0.Count; i++)
                {
                    var id = __0[i];
                    if (string.IsNullOrEmpty(id) || ContainsId(__result, id))
                        continue;

                    var effect = CustomEffectRegistry.TryGetExisting(id, out var registered)
                        ? registered
                        : FindInMixMaps(__instance, id) ?? FindInIngredients(__instance, id);
                    if (effect != null)
                        __result.Add(effect);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"GetEffectsFromIDs recovery failed: {ex}");
            }
        }

        private static bool ContainsId(EffectList list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var effect = list[i];
                if (effect != null && string.Equals(effect.ID, id, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static S1Properties.Effect? FindInMixMaps(S1Product.ProductManager productManager, string id)
        {
            foreach (var drug in MixDrugs)
            {
                var map = productManager.GetMixerMap(drug);
                if (map == null || map.Effects == null)
                    continue;

                for (int i = 0; i < map.Effects.Count; i++)
                {
                    var mixerMapEffect = map.Effects[i];
                    if (mixerMapEffect?.Property != null &&
                        string.Equals(mixerMapEffect.Property.ID, id, StringComparison.OrdinalIgnoreCase))
                        return mixerMapEffect.Property;
                }
            }

            return null;
        }

        private static S1Properties.Effect? FindInIngredients(S1Product.ProductManager productManager, string id)
        {
            var validMixIngredients = productManager.ValidMixIngredients;
            if (validMixIngredients == null)
                return null;

            for (int i = 0; i < validMixIngredients.Count; i++)
            {
                var properties = validMixIngredients[i]?.Properties;
                if (properties == null)
                    continue;

                for (int j = 0; j < properties.Count; j++)
                {
                    var effect = properties[j];
                    if (effect != null && string.Equals(effect.ID, id, StringComparison.OrdinalIgnoreCase))
                        return effect;
                }
            }

            return null;
        }
    }
}
