#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1Registry = Il2CppScheduleOne.Registry;
using S1Storage = Il2CppScheduleOne.Storage;
using S1Tiles = Il2CppScheduleOne.Tiles;
#elif (MONOMELON)
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1Registry = ScheduleOne.Registry;
using S1Storage = ScheduleOne.Storage;
using S1Tiles = ScheduleOne.Tiles;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using S1API.Internal.Utils;
using S1API.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace S1API.Internal.Items
{
    /// <summary>
    /// INTERNAL: The StoredItem an item gets when its builder was given none through <c>WithStoredItem</c>.
    /// </summary>
    /// <remarks>
    /// Storage visualizers read the StoredItem footprint, which a bare StoredItem lacks. The placeholder is a copy of
    /// a small vanilla StoredItem with its model replaced by the item icon as two crossed sprites.
    /// </remarks>
    internal static class StoredItemPlaceholder
    {
        private static readonly Log Logger = new Log("StoredItemPlaceholder");

        /// <summary>
        /// Vanilla items whose StoredItem fills one storage tile. The first one found with footprint tiles and a
        /// build point is copied.
        /// </summary>
        internal static readonly string[] TemplateIds =
        {
            "cuke", "energydrink", "iodine", "paracetamol", "banana", "donut", "megabean", "mouthwash"
        };

        private const string IconChildName = "S1API_StoredItemIcon";

        private static GameObject? _root;
        private static bool _loggedMissingTemplate;

        // Placeholder GameObject instance ID -> the definition it was made for and the spot of the removed model.
        // A cloned definition can share the prefab, so only the owner may change its icon.
        private static readonly Dictionary<int, (int OwnerId, Bounds Spot)> Placeholders =
            new Dictionary<int, (int OwnerId, Bounds Spot)>();

        /// <summary>
        /// INTERNAL: Builds the placeholder StoredItem prefab for a definition. Returns null, with an error logged,
        /// when no vanilla template is available or the copy fails.
        /// </summary>
        internal static S1Storage.StoredItem? Create(S1ItemFramework.ItemDefinition definition)
        {
            string itemId = definition.ID;
            string? displayName = definition.Name;
            Sprite? icon = definition.Icon;
            var template = FindTemplate(out string templateId);
            if (template == null)
            {
                string message =
                    $"No vanilla StoredItem to copy for '{itemId}' (tried {string.Join(", ", TemplateIds)}). " +
                    "Items built without WithStoredItem(...) will throw when put into a shelf or closet; " +
                    "give them a StoredItem with WithStoredItem(...).";
                if (_loggedMissingTemplate)
                {
                    Logger.Debug(message);
                }
                else
                {
                    _loggedMissingTemplate = true;
                    Logger.Error(message);
                }

                return null;
            }

            GameObject? copy = null;
            try
            {
                copy = Object.Instantiate(template.gameObject, EnsureRoot().transform);
                copy.name = $"{(string.IsNullOrEmpty(displayName) ? itemId : displayName)}_StoredItem";

                Bounds spot = StripModel(copy);
                AddIcon(copy.transform, spot, icon);

                var storedItem = copy.GetComponent<S1Storage.StoredItem>();
                Placeholders[copy.GetInstanceID()] = (definition.GetInstanceID(), spot);
                Logger.Debug(
                    $"'{itemId}' has no StoredItem of its own; using a copy of '{templateId}' " +
                    (icon != null ? "with the item icon." : "without a model until the item gets an icon."));
                return storedItem;
            }
            catch (Exception ex)
            {
                if (copy != null)
                    Object.Destroy(copy);
                Logger.Error($"Building the StoredItem placeholder for '{itemId}' from '{templateId}' failed: {ex}");
                return null;
            }
        }

        /// <summary>
        /// INTERNAL: Puts <paramref name="icon"/> on the definition's StoredItem when it is the placeholder
        /// <see cref="Create"/> made for that definition. Only shelf copies made from the prefab after the change get
        /// the new icon: the game pools and reuses earlier copies, so those keep the old icon until the scene reloads.
        /// </summary>
        /// <returns>True when the definition holds its own placeholder; otherwise false.</returns>
        internal static bool RefreshIcon(S1ItemFramework.ItemDefinition definition, Sprite? icon)
        {
            if (definition == null ||
                !CrossType.Is(definition, out S1ItemFramework.StorableItemDefinition storable))
                return false;

            var storedItem = storable.StoredItem;
            if (storedItem == null ||
                !Placeholders.TryGetValue(storedItem.gameObject.GetInstanceID(), out var placeholder) ||
                placeholder.OwnerId != definition.GetInstanceID())
                return false;

            Transform root = storedItem.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name != IconChildName)
                    continue;

                var renderer = child.GetComponent<SpriteRenderer>();
                if (renderer == null)
                    continue;
                renderer.sprite = icon;
                PlaceIcon(child, placeholder.Spot, icon);
            }

            return true;
        }

        /// <summary>
        /// INTERNAL: Uniform scale that fits a sprite of <paramref name="spriteWidth"/> by
        /// <paramref name="spriteHeight"/> world units into a spot of <paramref name="spotWidth"/> by
        /// <paramref name="spotHeight"/>. Returns 0 when either side is empty.
        /// </summary>
        internal static float FitScale(float spriteWidth, float spriteHeight, float spotWidth, float spotHeight)
        {
            if (spriteWidth <= 0f || spriteHeight <= 0f || spotWidth <= 0f || spotHeight <= 0f)
                return 0f;
            return Math.Min(spotWidth / spriteWidth, spotHeight / spriteHeight);
        }

        private static S1Storage.StoredItem? FindTemplate(out string templateId)
        {
            templateId = string.Empty;
            for (int i = 0; i < TemplateIds.Length; i++)
            {
                var definition = S1Registry.GetItem(TemplateIds[i]);
                if (definition == null)
                    continue;
                if (!CrossType.Is(definition, out S1ItemFramework.StorableItemDefinition storable) ||
                    storable.StoredItem == null)
                    continue;

                var stored = storable.StoredItem;
                if (FootprintTileCount(stored) <= 0 || BuildPoint(stored) == null)
                {
                    Logger.Debug($"Vanilla '{TemplateIds[i]}' StoredItem has no footprint tiles or build point; trying the next one.");
                    continue;
                }

                templateId = TemplateIds[i];
                return stored;
            }

            return null;
        }

        private static GameObject EnsureRoot()
        {
            if (_root != null)
                return _root;

            // Inactive, so the copies never run Awake themselves; storages instantiate them as prefabs.
            _root = new GameObject("S1API_StoredItemPlaceholders");
            _root.SetActive(false);
            _root.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(_root);
            return _root;
        }

        /// <summary>
        /// Removes the vanilla model from the copy and returns where it stood, in the copy's local space. Footprint
        /// tiles are placement markers, not model, and stay.
        /// </summary>
        private static Bounds StripModel(GameObject copy)
        {
            Transform root = copy.transform;
            Bounds spot = default;
            bool hasSpot = false;

            foreach (var filter in copy.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter == null || filter.sharedMesh == null || filter.GetComponent<S1Tiles.FootprintTile>() != null)
                    continue;
                Encapsulate(ref spot, ref hasSpot, root.worldToLocalMatrix * filter.transform.localToWorldMatrix,
                    filter.sharedMesh.bounds);
            }

            foreach (var lod in copy.GetComponentsInChildren<LODGroup>(true))
            {
                if (lod != null)
                    Object.DestroyImmediate(lod);
            }

            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer.GetComponent<S1Tiles.FootprintTile>() != null)
                    continue;
                Object.DestroyImmediate(renderer);
            }

            if (!hasSpot)
                spot = new Bounds(new Vector3(0f, 0.05f, 0f), new Vector3(0.1f, 0.1f, 0.1f));
            return spot;
        }

        /// <summary>
        /// Stands the icon on the spot of the removed model as two crossed sprites.
        /// </summary>
        private static void AddIcon(Transform root, Bounds spot, Sprite? icon)
        {
            for (int i = 0; i < 2; i++)
            {
                var child = new GameObject(IconChildName);
                child.transform.SetParent(root, false);
                child.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                var sprite = child.AddComponent<SpriteRenderer>();
                sprite.sprite = icon;
                PlaceIcon(child.transform, spot, icon);
            }
        }

        private static void PlaceIcon(Transform iconTransform, Bounds spot, Sprite? icon)
        {
            Vector2 spriteSize = icon != null ? (Vector2)icon.bounds.size : Vector2.one;
            // The sprites cross on X and Z, so the narrower side bounds both.
            float scale = FitScale(spriteSize.x, spriteSize.y, Mathf.Min(spot.size.x, spot.size.z), spot.size.y);
            if (scale <= 0f)
                scale = 0.1f;

            // Bottom of the sprite on the bottom of the removed model.
            iconTransform.localPosition =
                new Vector3(spot.center.x, spot.min.y + spriteSize.y * scale * 0.5f, spot.center.z);
            iconTransform.localScale = Vector3.one * scale;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool has, Matrix4x4 toRoot, Bounds local)
        {
            Vector3 c = local.center;
            Vector3 e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    c.x + ((i & 1) == 0 ? -e.x : e.x),
                    c.y + ((i & 2) == 0 ? -e.y : e.y),
                    c.z + ((i & 4) == 0 ? -e.z : e.z));
                Vector3 p = toRoot.MultiplyPoint3x4(corner);
                if (!has)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(p);
                }
            }
        }

#if (IL2CPPMELON)
        private static int FootprintTileCount(S1Storage.StoredItem stored) =>
            stored._coordinateFootprintTilePairs?.Count ?? 0;

        private static Transform? BuildPoint(S1Storage.StoredItem stored) => stored.buildPoint;
#elif (MONOMELON)
        // Both fields are private in the Mono assembly; the IL2CPP interop exposes them directly.
        private static int FootprintTileCount(S1Storage.StoredItem stored) =>
            ReflectionUtils.TryGetFieldOrProperty(stored, "_coordinateFootprintTilePairs") is ICollection pairs
                ? pairs.Count
                : 0;

        private static Transform? BuildPoint(S1Storage.StoredItem stored) =>
            ReflectionUtils.TryGetFieldOrProperty(stored, "buildPoint") as Transform;
#endif
    }
}
