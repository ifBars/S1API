#if IL2CPPMELON
using S1Map = Il2CppScheduleOne.Map;
#elif MONOMELON
using HarmonyLib;
using S1Map = ScheduleOne.Map;
#endif

namespace S1API.Internal.Map
{
    /// <summary>
    /// INTERNAL: Stable lookup keys for native enterable buildings.
    /// </summary>
    /// <remarks>
    /// Before game 0.4.8, S1API keyed buildings by the public English <c>BuildingName</c> field, and mods look buildings
    /// up by those names. 0.4.8 replaced the field with a localized <c>Name</c> and kept the old serialized value in
    /// <c>_legacyName</c> (<c>[FormerlySerializedAs("BuildingName")]</c>). The legacy value is used as the key so keys
    /// do not change between game versions or languages; the localized name is the fallback when it is empty.
    /// </remarks>
    internal static class BuildingNames
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Map.NPCEnterableBuilding, string> LegacyNameField =
            AccessTools.FieldRefAccess<S1Map.NPCEnterableBuilding, string>("_legacyName");
#endif

        /// <summary>Returns the stable key for <paramref name="building"/>, or an empty string.</summary>
        internal static string GetKey(S1Map.NPCEnterableBuilding? building)
        {
            if (building == null)
                return string.Empty;

            var legacy = GetLegacyName(building);
            if (!string.IsNullOrWhiteSpace(legacy))
                return legacy;

            var display = GetDisplayName(building);
            if (!string.IsNullOrWhiteSpace(display))
                return display;

            return building.gameObject != null ? building.gameObject.name : string.Empty;
        }

        /// <summary>Returns the stable key for a building passed as an untyped object, or an empty string.</summary>
        internal static string GetKey(object? gameBuilding) => GetKey(AsBuilding(gameBuilding));

        /// <summary>Returns the localized display name, or an empty string.</summary>
        internal static string GetDisplayName(S1Map.NPCEnterableBuilding? building)
        {
            if (building == null)
                return string.Empty;
            try
            {
                return building.Name ?? string.Empty;
            }
            catch
            {
                // A building whose localized reference is missing can throw while resolving.
                return string.Empty;
            }
        }

        /// <summary>True when <paramref name="name"/> matches the building's key or its displayed name.</summary>
        internal static bool Matches(S1Map.NPCEnterableBuilding? building, string? name)
        {
            if (building == null || string.IsNullOrEmpty(name))
                return false;
            return string.Equals(GetKey(building), name, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(GetDisplayName(building), name, System.StringComparison.OrdinalIgnoreCase);
        }

        internal static S1Map.NPCEnterableBuilding? AsBuilding(object? gameBuilding)
        {
#if IL2CPPMELON
            if (gameBuilding is Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase il2CppObject)
                return il2CppObject.TryCast<S1Map.NPCEnterableBuilding>();
            return null;
#else
            return gameBuilding as S1Map.NPCEnterableBuilding;
#endif
        }

        private static string GetLegacyName(S1Map.NPCEnterableBuilding building)
        {
#if IL2CPPMELON
            return building._legacyName ?? string.Empty;
#else
            return LegacyNameField(building) ?? string.Empty;
#endif
        }
    }
}
