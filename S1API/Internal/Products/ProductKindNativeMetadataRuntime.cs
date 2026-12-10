#if IL2CPPMELON
using DrugTypeInfoArray = Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppScheduleOne.Product.DrugTypeInfo>;
using S1Product = Il2CppScheduleOne.Product;
#elif MONOMELON
using HarmonyLib;
using DrugTypeInfoArray = ScheduleOne.Product.DrugTypeInfo[];
using S1Product = ScheduleOne.Product;
#endif

using System.Collections.Generic;
using S1API.Products;
using UnityEngine;
using UnityEngine.Localization;

namespace S1API.Internal.Products
{
    internal static class ProductKindNativeMetadataRuntime
    {
        // One literal per registered native compatibility type, shared by all scenes and name forms.
        private static readonly Dictionary<S1Product.EDrugType, (LocalizedString Text, string Value)> LiteralNames =
            new Dictionary<S1Product.EDrugType, (LocalizedString, string)>();

#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Product.ProductManager, DrugTypeInfoArray> InfosField =
            AccessTools.FieldRefAccess<S1Product.ProductManager, DrugTypeInfoArray>("_drugTypeInfos");
        private static readonly AccessTools.StructFieldRef<S1Product.DrugTypeInfo, S1Product.EDrugType> DrugTypeField =
            AccessTools.StructFieldRefAccess<S1Product.DrugTypeInfo, S1Product.EDrugType>("_drugType");
        private static readonly AccessTools.StructFieldRef<S1Product.DrugTypeInfo, Color> ColorField =
            AccessTools.StructFieldRefAccess<S1Product.DrugTypeInfo, Color>("_color");
        private static readonly AccessTools.StructFieldRef<S1Product.DrugTypeInfo, LocalizedString> CommonNameField =
            AccessTools.StructFieldRefAccess<S1Product.DrugTypeInfo, LocalizedString>("_commonName");
        private static readonly AccessTools.StructFieldRef<S1Product.DrugTypeInfo, LocalizedString> StreetNameField =
            AccessTools.StructFieldRefAccess<S1Product.DrugTypeInfo, LocalizedString>("_streetName");
        private static readonly AccessTools.StructFieldRef<S1Product.DrugTypeInfo, LocalizedString> FormalNameField =
            AccessTools.StructFieldRefAccess<S1Product.DrugTypeInfo, LocalizedString>("_formalName");
#endif

        internal static void Apply(IReadOnlyList<ProductKindMetadata> metadata)
        {
            var manager = S1Product.ProductManager.Instance;
            if (manager == null || metadata.Count == 0)
                return;

#if IL2CPPMELON
            var current = manager._drugTypeInfos;
#elif MONOMELON
            var current = InfosField(manager);
#endif
            // The default struct returned by GetDrugTypeInfo has no names. Consult the backing
            // array to distinguish it from an actual native row before adding a fallback.
            var additions = new List<S1Product.DrugTypeInfo>();
            var present = new HashSet<S1Product.EDrugType>();
            int count = current?.Length ?? 0;
            for (int i = 0; i < count; i++)
                present.Add(current![i].DrugType);

            for (int i = 0; i < metadata.Count; i++)
            {
                ProductKindMetadata item = metadata[i];
                if (!item.ProductKind.CompatibilityDrugType.HasValue)
                    continue;

                DrugType compatibilityType =
                    item.ProductKind.CompatibilityDrugType.Value;
                if (!ProductKindNativeMetadataTypes.RequiresFallback(
                        compatibilityType))
                {
                    continue;
                }

                S1Product.EDrugType nativeType =
                    compatibilityType.ToInternal();
                if (!present.Add(nativeType))
                    continue;

                if (!LiteralNames.TryGetValue(nativeType, out var name))
                {
                    name = (new LocalizedString(), item.DisplayName);
                    LiteralNames.Add(nativeType, name);
                }
                additions.Add(CreateInfo(nativeType, name.Text, item.Color));
            }

            if (additions.Count == 0)
                return;

#if IL2CPPMELON
            var updated = new DrugTypeInfoArray(count + additions.Count);
#elif MONOMELON
            var updated = new S1Product.DrugTypeInfo[count + additions.Count];
#endif
            for (int i = 0; i < count; i++)
                updated[i] = current![i];
            for (int i = 0; i < additions.Count; i++)
                updated[count + i] = additions[i];

#if IL2CPPMELON
            manager._drugTypeInfos = updated;
#elif MONOMELON
            InfosField(manager) = updated;
#endif
        }

        internal static bool TryGetLiteral(LocalizedString text, out string value)
        {
            foreach (var name in LiteralNames.Values)
            {
#if IL2CPPMELON
                if (name.Text.Pointer != text.Pointer)
#elif MONOMELON
                if (!ReferenceEquals(name.Text, text))
#endif
                    continue;

                value = name.Value;
                return true;
            }

            value = string.Empty;
            return false;
        }

        private static S1Product.DrugTypeInfo CreateInfo(
            S1Product.EDrugType drugType, LocalizedString name, Color color)
        {
            var info = new S1Product.DrugTypeInfo();
#if IL2CPPMELON
            info._drugType = drugType;
            info._commonName = name;
            info._streetName = name;
            info._formalName = name;
            info._color = color;
#elif MONOMELON
            DrugTypeField(ref info) = drugType;
            CommonNameField(ref info) = name;
            StreetNameField(ref info) = name;
            FormalNameField(ref info) = name;
            ColorField(ref info) = color;
#endif
            return info;
        }
    }
}
