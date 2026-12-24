#if IL2CPPMELON
using EffectArray = Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppScheduleOne.Effects.Effect>;
using S1Effects = Il2CppScheduleOne.Effects;
using S1Product = Il2CppScheduleOne.Product;
#elif MONOMELON
using HarmonyLib;
using EffectArray = ScheduleOne.Effects.Effect[];
using S1Effects = ScheduleOne.Effects;
using S1Product = ScheduleOne.Product;
#endif

using System;

namespace S1API.Internal.Properties
{
    internal static class ProductEffectCatalog
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Product.ProductManager, EffectArray> AllEffectsField =
            AccessTools.FieldRefAccess<S1Product.ProductManager, EffectArray>("_allEffects");
#endif

        internal static EffectArray? Get(S1Product.ProductManager manager)
        {
#if IL2CPPMELON
            return manager._allEffects;
#elif MONOMELON
            return AllEffectsField(manager);
#endif
        }

        internal static void EnsureRegistered(S1Product.ProductManager manager, S1Effects.Effect effect)
        {
            var current = Get(manager);
            int count = current?.Length ?? 0;
            for (int i = 0; i < count; i++)
            {
                var existing = current![i];
                if (existing != null && string.Equals(existing.ID, effect.ID, StringComparison.OrdinalIgnoreCase))
                    return;
            }

#if IL2CPPMELON
            var updated = new EffectArray(count + 1);
#elif MONOMELON
            var updated = new S1Effects.Effect[count + 1];
#endif
            for (int i = 0; i < count; i++)
                updated[i] = current![i];
            updated[count] = effect;

#if IL2CPPMELON
            manager._allEffects = updated;
#elif MONOMELON
            AllEffectsField(manager) = updated;
#endif
        }
    }
}
