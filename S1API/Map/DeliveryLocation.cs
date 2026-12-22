using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Economy = Il2CppScheduleOne.Economy;
#elif MONOMELON
using HarmonyLib;
using S1Economy = ScheduleOne.Economy;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using S1API.Internal.Localization;
using S1API.Internal.Map;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;

namespace S1API.Map
{
    /// <summary>
    /// Wrapper for a base-game delivery location.
    /// </summary>
    public sealed class DeliveryLocation
    {
        // Registry (name-based)
        internal static readonly System.Collections.Generic.List<DeliveryLocation> All = new System.Collections.Generic.List<DeliveryLocation>();

        internal S1Economy.DeliveryLocation? S1Location;

        /// <summary>
        /// Gets the game's delivery location that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game delivery location, or <see langword="null"/> while this wrapper is a deferred lookup that has not been resolved.</returns>
        [DirectGameAccess]
        public S1Economy.DeliveryLocation? ToS1() =>
            this.S1Location;

        private bool _isDeferred;
        private Type? _deferredIdentifierType;

        internal DeliveryLocation(S1Economy.DeliveryLocation s1)
        {
            S1Location = s1;
            _isDeferred = false;
        }

        /// <summary>
        /// Creates a deferred delivery location wrapper that will be resolved later.
        /// </summary>
        internal DeliveryLocation(Type identifierType, string name)
        {
            S1Location = null;
            _isDeferred = true;
            _deferredIdentifierType = identifierType;
        }

        /// <summary>
        /// Location display name.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 this is localized and follows the game language. <see cref="GetByName"/> also accepts
        /// the English name.
        /// </remarks>
        public string Name
        {
            get
            {
                if (_isDeferred && S1Location == null)
                {
                    TryResolveDeferred();
                }
                return S1Location != null ? SourceText.GetDisplay(GetLocalizedName(S1Location)) : string.Empty;
            }
        }

        private void TryResolveDeferred()
        {
            if (!_isDeferred || S1Location != null)
                return;

            if (_deferredIdentifierType != null)
            {
                var name = TryGetNameFromIdentifier(_deferredIdentifierType);
                if (!string.IsNullOrEmpty(name))
                {
                    var resolved = GetByName(name);
                    if (resolved != null && !resolved._isDeferred && resolved.S1Location != null)
                    {
                        S1Location = resolved.S1Location;
                        _isDeferred = false;
                        return;
                    }
                }
                var byTypeName = GetByName(_deferredIdentifierType.Name);
                if (byTypeName != null && !byTypeName._isDeferred && byTypeName.S1Location != null)
                {
                    S1Location = byTypeName.S1Location;
                    _isDeferred = false;
                }
            }
        }

        /// <summary>
        /// Human-readable description for UI.
        /// </summary>
        /// <remarks>Since game 0.4.8 this is localized and follows the game language.</remarks>
        public string Description =>
            S1Location != null ? SourceText.GetDisplay(GetLocalizedDescription(S1Location)) : string.Empty;

#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Economy.DeliveryLocation, LocalizedString> LocalizedNameField =
            AccessTools.FieldRefAccess<S1Economy.DeliveryLocation, LocalizedString>("LocalizedName");
        private static readonly AccessTools.FieldRef<S1Economy.DeliveryLocation, LocalizedString> LocalizedDescriptionField =
            AccessTools.FieldRefAccess<S1Economy.DeliveryLocation, LocalizedString>("LocalizedDescription");
#endif

        // Game 0.4.8 keeps both references in private serialized fields.
        private static LocalizedString? GetLocalizedName(S1Economy.DeliveryLocation location)
        {
#if IL2CPPMELON
            return location.LocalizedName;
#else
            return LocalizedNameField(location);
#endif
        }

        private static LocalizedString? GetLocalizedDescription(S1Economy.DeliveryLocation location)
        {
#if IL2CPPMELON
            return location.LocalizedDescription;
#else
            return LocalizedDescriptionField(location);
#endif
        }

        private bool MatchesName(string name)
        {
            if (string.Equals(Name, name, StringComparison.OrdinalIgnoreCase))
                return true;
            if (S1Location == null)
                return false;
            return string.Equals(SourceText.GetSource(GetLocalizedName(S1Location)), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(S1Location.LocationId, name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// GUID string identifier used by the base game.
        /// </summary>
        public string GUID
        {
            get
            {
                try
                {
                    return S1Location != null ? S1Location.GUID.ToString() : string.Empty;
                }
                catch
                {
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// Customer standing position.
        /// </summary>
        public Transform? CustomerStandPoint =>
            S1Location != null ? S1Location.CustomerStandPoint : null;

        /// <summary>
        /// Teleport target point near the location.
        /// </summary>
        public Transform? TeleportPoint =>
            S1Location != null ? S1Location.TeleportPoint : null;

        /// <summary>
        /// Returns all known delivery locations (sorted by name).
        /// </summary>
        public static DeliveryLocation[] GetAll()
        {
            return All.OrderBy(l => l.Name).ToArray();
        }

        /// <summary>
        /// Returns a delivery location by case-insensitive name match.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 <paramref name="name"/> can be the English name, the name in the current game language,
        /// or the game's location ID.
        /// </remarks>
        public static DeliveryLocation? GetByName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            var found = All.FirstOrDefault(l => l != null && l.MatchesName(name));
            if (found != null)
                return found;

            // If not found and we're in Menu scene, create deferred wrapper
            if (DeferredMapResolver.IsMenuScene())
            {
                var deferredWrapper = new DeliveryLocation(typeof(object), name);
                DeferredMapResolver.RegisterDeferredLookup(new DeferredLookup(name, (resolved) =>
                {
                    if (resolved is DeliveryLocation location && location != null && location.S1Location != null)
                    {
                        deferredWrapper.S1Location = location.S1Location;
                        deferredWrapper._isDeferred = false;
                    }
                }));
                return deferredWrapper;
            }

            return null;
        }

        /// <summary>
        /// Returns a delivery location by GUID string.
        /// </summary>
        public static DeliveryLocation? GetByGuid(string guid)
        {
            if (string.IsNullOrEmpty(guid))
                return null;
            return All.FirstOrDefault(l => string.Equals(l?.GUID, guid, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// INTERNAL: Registers a delivery location with the S1API system.
        /// Called automatically by Harmony patches when delivery locations are created.
        /// </summary>
        /// <param name="gameDeliveryLocation">The game's DeliveryLocation instance.</param>
        internal static void Register(object gameDeliveryLocation)
        {
            if (gameDeliveryLocation == null)
                return;
            try
            {
                var type = gameDeliveryLocation.GetType();
                var guidProp = type.GetProperty("GUID", BindingFlags.Public | BindingFlags.Instance);
                var rawGuid = guidProp?.GetValue(gameDeliveryLocation);
                // Support both System.Guid and Il2CppSystem.Guid by using ToString()
                string guid = rawGuid?.ToString() ?? string.Empty;
                if (string.IsNullOrEmpty(guid)) return;
                if (All.Any(l => string.Equals(l?.GUID, guid, StringComparison.OrdinalIgnoreCase)))
                    return;
                All.Add(new DeliveryLocation((S1Economy.DeliveryLocation)gameDeliveryLocation));
            }
            catch { }
        }

        /// <summary>
        /// INTERNAL: Unregisters a delivery location from the S1API system.
        /// Called automatically by Harmony patches when delivery locations are destroyed.
        /// </summary>
        /// <param name="gameDeliveryLocation">The game's DeliveryLocation instance.</param>
        internal static void Unregister(object gameDeliveryLocation)
        {
            if (gameDeliveryLocation == null)
                return;
            try
            {
                for (int i = All.Count - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(All[i]?.S1Location, gameDeliveryLocation))
                        All.RemoveAt(i);
                }
            }
            catch { }
        }

        /// <summary>
        /// INTERNAL: Clears all registered delivery locations. Used during scene cleanup.
        /// </summary>
        internal static void Clear()
        {
            All.Clear();
        }

        /// <summary>
        /// Resolves a delivery location using a typed identifier T.
        /// Declare an identifier class annotated with [DeliveryLocations.DeliveryLocationName("...")].
        /// </summary>
        public static DeliveryLocation? Get<T>() where T : DeliveryLocations.IDeliveryLocationIdentifier
        {
            var t = typeof(T);
            string? name = TryGetNameFromIdentifier(t);
            if (!string.IsNullOrEmpty(name))
            {
                var found = GetByName(name);
                if (found != null)
                    return found;
            }

            // Try type name as fallback
            var byTypeName = GetByName(t.Name);
            if (byTypeName != null)
                return byTypeName;

            // If still not found and we're in Menu scene, create deferred wrapper
            if (DeferredMapResolver.IsMenuScene())
            {
                string deferredName = !string.IsNullOrEmpty(name) ? name : t.Name;
                var deferredWrapper = new DeliveryLocation(t, deferredName);
                DeferredMapResolver.RegisterDeferredLookup(new DeferredLookup(t, (resolved) =>
                {
                    if (resolved is DeliveryLocation location && location != null && location.S1Location != null)
                    {
                        deferredWrapper.S1Location = location.S1Location;
                        deferredWrapper._isDeferred = false;
                    }
                }));
                return deferredWrapper;
            }

            return null;
        }

        private static string? TryGetNameFromIdentifier(Type t)
        {
            try
            {
                var attr = t.GetCustomAttributes(false).FirstOrDefault(a => a.GetType().FullName == typeof(DeliveryLocations.DeliveryLocationNameAttribute).FullName);
                if (attr != null)
                {
                    var prop = attr.GetType().GetProperty("Name", BindingFlags.Public | BindingFlags.Instance);
                    return prop?.GetValue(attr) as string;
                }
            }
            catch { }
            return null;
        }
    }
}


