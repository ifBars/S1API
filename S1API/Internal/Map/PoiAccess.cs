#if IL2CPPMELON
using S1Map = Il2CppScheduleOne.Map;
using S1UI = Il2CppScheduleOne;
#elif MONOMELON
using System.Reflection;
using HarmonyLib;
using S1Map = ScheduleOne.Map;
using S1UI = ScheduleOne;
#endif

using UnityEngine;
using UnityEngine.UI;

namespace S1API.Internal.Map
{
    /// <summary>
    /// INTERNAL: Writes the serialized settings of native map points of interest.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 made <c>MainTextVisibility</c>, <c>DefaultMainText</c>, <c>AutoUpdatePosition</c> and
    /// <c>Rotate</c> private serialized fields, like <c>UIPrefab</c> before them. Il2CppInterop still exposes them as
    /// properties; Mono writes them through cached field references.
    /// </remarks>
    internal static class PoiAccess
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Map.POI, S1Map.POI.TextShowMode> MainTextVisibilityField =
            AccessTools.FieldRefAccess<S1Map.POI, S1Map.POI.TextShowMode>("MainTextVisibility");
        private static readonly AccessTools.FieldRef<S1Map.POI, string> DefaultMainTextField =
            AccessTools.FieldRefAccess<S1Map.POI, string>("DefaultMainText");
        private static readonly AccessTools.FieldRef<S1Map.POI, bool> AutoUpdatePositionField =
            AccessTools.FieldRefAccess<S1Map.POI, bool>("AutoUpdatePosition");
        private static readonly AccessTools.FieldRef<S1Map.POI, bool> RotateField =
            AccessTools.FieldRefAccess<S1Map.POI, bool>("Rotate");
        private static readonly AccessTools.FieldRef<S1Map.POI, GameObject> UIPrefabField =
            AccessTools.FieldRefAccess<S1Map.POI, GameObject>("UIPrefab");
        private static readonly FieldInfo? MapItemButtonField = AccessTools.Field(typeof(S1UI.UIMapItem), "button");
#endif

        internal static void SetMainTextVisibility(S1Map.POI poi, S1Map.POI.TextShowMode mode)
        {
#if IL2CPPMELON
            poi.MainTextVisibility = mode;
#else
            MainTextVisibilityField(poi) = mode;
#endif
        }

        internal static void SetDefaultMainText(S1Map.POI poi, string text)
        {
#if IL2CPPMELON
            poi.DefaultMainText = text;
#else
            DefaultMainTextField(poi) = text;
#endif
        }

        internal static void SetAutoUpdatePosition(S1Map.POI poi, bool value)
        {
#if IL2CPPMELON
            poi.AutoUpdatePosition = value;
#else
            AutoUpdatePositionField(poi) = value;
#endif
        }

        internal static void SetRotate(S1Map.POI poi, bool value)
        {
#if IL2CPPMELON
            poi.Rotate = value;
#else
            RotateField(poi) = value;
#endif
        }

        internal static void SetUIPrefab(S1Map.POI poi, GameObject uiPrefab)
        {
#if IL2CPPMELON
            poi.UIPrefab = uiPrefab;
#else
            UIPrefabField(poi) = uiPrefab;
#endif
        }

        /// <summary>
        /// Sets the button a map item forwards gamepad hover and click events to (the private serialized
        /// <c>UIMapItem.button</c>).
        /// </summary>
        internal static void SetMapItemButton(S1UI.UIMapItem mapItem, Button button)
        {
#if IL2CPPMELON
            mapItem.button = button;
#else
            MapItemButtonField?.SetValue(mapItem, button);
#endif
        }
    }
}
