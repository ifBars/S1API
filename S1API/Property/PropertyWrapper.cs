using S1API.GameAccess;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using S1API.Deliveries;
using S1API.Logging;
using UnityEngine;
using S1API.Internal.Utils;
#if IL2CPPMELON
using Il2CppTMPro;
using Il2CppScheduleOne.Money;
using S1Property = Il2CppScheduleOne.Property;
#elif MONOMELON
using TMPro;
using ScheduleOne.Money;
using S1Property = ScheduleOne.Property;
#endif

namespace S1API.Property
{
    /// <summary>
    /// Provides an abstraction for interacting with in game player properties.
    /// </summary>
    public partial class PropertyWrapper : BaseProperty
    {
        private static readonly Log Logger = new Log("PropertyWrapper");
        private static readonly IReadOnlyList<LoadingDock> EmptyLoadingDocks =
            new ReadOnlyCollection<LoadingDock>(System.Array.Empty<LoadingDock>());

        /// <summary>
        /// A readonly backing field encapsulating the core property instance
        /// used within the PropertyWrapper class. This field provides access
        /// to the underlying implementation of the property functionalities
        /// and is leveraged across multiple overriden members to delegate
        /// operations to the actual property instance.
        /// </summary>
#if IL2CPPMELON
        private Il2CppScheduleOne.Property.Property? _innerProperty;
        internal Il2CppScheduleOne.Property.Property InnerProperty => CurrentInnerProperty();
#else
        private ScheduleOne.Property.Property? _innerProperty;
        internal ScheduleOne.Property.Property InnerProperty => CurrentInnerProperty();
#endif

        // The cached property belongs to one world. Unity's == tells a destroyed object from a live one (??= does not), so
        // a registered wrapper that outlives its world looks the property up again by code.
        private S1Property.Property CurrentInnerProperty()
        {
            // A wrapper made from a game property hands back its stored reference, as it always did.
            if (_registeredCode == null)
                return _innerProperty!;
            return FindRegisteredInnerProperty()
                ?? throw new System.InvalidOperationException($"Property '{_registeredCode}' is not in the world yet. Check IsInWorld first.");
        }

        private S1Property.Property? FindRegisteredInnerProperty()
        {
            var cached = _innerProperty;
            if (cached == null)
            {
                cached = global::S1API.Internal.Properties.CustomPropertyWorld.Find(_registeredCode!);
                if (cached != null)
                    _innerProperty = cached;
            }
            return cached;
        }
        private readonly string? _registeredCode;

        /// <summary>
        /// Wrapper of a registered custom property that may not be in the world yet. The property is looked up by its code
        /// on first use.
        /// </summary>
        internal PropertyWrapper(string registeredCode)
        {
            _registeredCode = registeredCode;
        }

        /// <summary>
        /// True when the property object exists in the world. Always true for a wrapper made from an existing property;
        /// a wrapper returned by <see cref="PropertyManager.Register"/> is false until the mod has built the property.
        /// </summary>
        public bool IsInWorld => _registeredCode == null || global::S1API.Internal.Properties.CustomProperties.Exists(_registeredCode);

        /// <summary>
        /// A wrapper class that extends the functionality of <see cref="BaseProperty"/>
        /// and acts as a bridge to interact with an inner property implementation
        /// from the ScheduleOne.Property namespace.
        /// </summary>
#if IL2CPPMELON
        public PropertyWrapper(Il2CppScheduleOne.Property.Property property)
#else
        public PropertyWrapper(ScheduleOne.Property.Property property)
#endif
        {
            _innerProperty = property;
        }

        /// <summary>
        /// Gets the game's property that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>
        /// The wrapped game property, or <see langword="null"/> when this wrapper belongs to a registered custom property
        /// that is not in the world yet.
        /// </returns>
        [DirectGameAccess]
        public S1Property.Property? ToS1() =>
            _registeredCode == null ? _innerProperty : FindRegisteredInnerProperty();

        /// <summary>
        /// Gets the name of the property.
        /// Represents the underlying property name as defined by its implementation.
        /// </summary>
        public override string PropertyName => InnerProperty.PropertyName;

        /// <summary>
        /// Gets the unique code representing this property. This code serves as an identifier
        /// for distinguishing the property in the system and is typically defined in the internal
        /// implementation of the property.
        /// </summary>
        public override string PropertyCode => _registeredCode ?? InnerProperty.PropertyCode;

        /// <summary>
        /// Gets the price of the property.
        /// </summary>
        /// <remarks>
        /// The price represents a floating-point value that denotes the monetary
        /// value or cost associated with the property. This property is both
        /// readable and writable, allowing for dynamic adjustments to the property's price.
        /// </remarks>
        public override float Price
        {
            get => InnerProperty.Price;
            set
            {
                InnerProperty.Price = value;
                UpdatePriceDisplay(value);
            }
        }

        /// <summary>
        /// Gets a value indicating whether the property is currently owned.
        /// </summary>
        /// <remarks>
        /// This property reflects the ownership status of the property. Returns true if the property
        /// is owned and false otherwise. The ownership status is based on the internal state of the
        /// wrapped property implementation.
        /// </remarks>
        public override bool IsOwned => InnerProperty.IsOwned;

        /// <summary>
        /// Represents the maximum number of employees that can be allocated to the property.
        /// This property is both readable and writable, allowing for dynamic configuration
        /// of employee capacity based on the property's current requirements or constraints.
        /// Raising it above the property's idle point count first adds points that copy the last one, so every
        /// employee hired into the new slots has one (see <see cref="EnsureEmployeeIdlePoints"/>). Employees already
        /// assigned keep their points, and lowering it removes none.
        /// </summary>
        public override int EmployeeCapacity
        {
            get => InnerProperty.EmployeeCapacity;
            set
            {
                Internal.Properties.EmployeeIdlePointsRuntime.Ensure(InnerProperty, value, "EmployeeCapacity " + value);
                InnerProperty.EmployeeCapacity = value;
                if (_registeredCode != null)
                    SetOwnDisplayText("Employee/Text", value.ToString(), onSign: false);
            }
        }

        /// <summary>
        /// Marks the property as owned within the PropertyWrapper implementation.
        /// Updates the ownership status by delegating the operation to the underlying
        /// ScheduleOne.Property.Property instance.
        /// This is typically used to signify that the property has been acquired or purchased.
        /// </summary>
        public override void SetOwned()
        {
            InnerProperty.SetOwned();
        }

        /// <summary>
        /// Determines whether a specified point lies within the boundary of the property.
        /// </summary>
        /// <param name="point">The point to check, specified as a Vector3 coordinate.</param>
        /// <returns>true if the point is within the property's boundary; otherwise, false.</returns>
        public override bool IsPointInside(Vector3 point)
        {
            return InnerProperty.DoBoundsContainPoint(point);
        }

        /// <summary>
        /// Gets the exterior spawn point position of the property.
        /// This is typically used for spawning outside the property.
        /// </summary>
        public Vector3 ExteriorSpawnPosition =>
            InnerProperty.SpawnPoint.position;

        /// <summary>
        /// Gets the interior spawn point position of the property.
        /// This is typically used for spawning inside the property.
        /// </summary>
        public Vector3 InteriorSpawnPosition =>
            InnerProperty.InteriorSpawnPoint.position;

        /// <summary>
        /// Gets the number of loading docks available at this property.
        /// </summary>
        /// <remarks>
        /// Counts the reserved dock slots of <see cref="DeliveryRegistry.AddLoadingDock(PropertyWrapper, System.Func{Transform})"/> as well;
        /// see <see cref="LoadingDocks"/>.
        /// </remarks>
        public int LoadingDockCount =>
            InnerProperty.LoadingDockCount;

        /// <summary>
        /// Gets an immutable snapshot of the loading docks assigned to this property.
        /// </summary>
        /// <remarks>
        /// Docks added through <see cref="DeliveryRegistry.AddLoadingDock(PropertyWrapper, System.Func{Transform})"/> follow the property's
        /// own docks. A slot whose dock does not exist yet, or whose registration was disposed, holds a placeholder
        /// with <see cref="LoadingDock.IsDestroyed"/> set and an empty GUID that is never in use. Placeholders stay in
        /// the list so later docks keep their positions; skip docks with <see cref="LoadingDock.IsDestroyed"/> set when
        /// you need only usable docks. Null entries of the native array are left out, so a position here matches
        /// <see cref="Delivery.LoadingDockIndex"/> only while the property's dock array has no null entries.
        /// </remarks>
        public IReadOnlyList<LoadingDock> LoadingDocks
        {
            get
            {
                var nativeDocks = InnerProperty.LoadingDocks;
                if (nativeDocks == null || nativeDocks.Length == 0)
                    return EmptyLoadingDocks;

                var docks = new List<LoadingDock>(nativeDocks.Length);
                for (int i = 0; i < nativeDocks.Length; i++)
                {
                    if (nativeDocks[i] != null)
                        docks.Add(LoadingDock.Wrap(nativeDocks[i]));
                }

                return new ReadOnlyCollection<LoadingDock>(docks);
            }
        }

        /// <summary>
        /// Gets the default rotation value for the property.
        /// </summary>
        public float DefaultRotation =>
            InnerProperty.DefaultRotation;

        /// <summary>
        /// Gets a value indicating whether the property is available in the demo version of the game.
        /// </summary>
        /// <remarks>
        /// Game 0.4.8 removed the demo flag. This always returns <see langword="true"/>, the value the flag held for
        /// every property unless a scene overrode it.
        /// </remarks>
        [System.Obsolete("Game 0.4.8 removed the demo flag; this always returns true.", false)]
        public bool AvailableInDemo => true;

        /// <summary>
        /// Gets or sets a value indicating whether the property's content is currently culled.
        /// Content culling is used to optimize performance by hiding property contents when far away.
        /// </summary>
        /// <remarks>
        /// While <see cref="ContentCullingLocked"/> is set, setting this to true is refused and the content stays shown;
        /// setting it to false still shows the content.
        /// </remarks>
        public bool IsContentCulled
        {
            get => InnerProperty.IsContentCulled;
            set => InnerProperty.SetContentCulled(value);
        }

        /// <summary>
        /// When true, the game no longer culls this property's content. Use it for content that moves away from the
        /// property root, such as a property on a vehicle; vanilla culls by the distance to the root.
        /// </summary>
        /// <remarks>
        /// Applies to every wrapper of the same property. The lock is local to this peer: in co-op each peer sets it
        /// itself, the host's lock does not reach clients. A lock lasts until it is set to false or the scene changes.
        /// Content that is culled while the lock is set stays culled until vanilla shows it again; set the lock first.
        /// </remarks>
        public bool ContentCullingLocked
        {
            get => global::S1API.Internal.Properties.PropertyHooks.IsCullingLocked(PropertyCode);
            set => global::S1API.Internal.Properties.PropertyHooks.SetCullingLocked(PropertyCode, value);
        }

        /// <summary>
        /// Gets the number of employees currently assigned to this property.
        /// </summary>
        public int EmployeeCount =>
            InnerProperty.Employees.Count;

        /// <summary>
        /// Gets the number of buildable items currently placed in this property.
        /// </summary>
        public int BuildableItemCount =>
            GetCollectionCount(ReflectionUtils.TryGetFieldOrProperty(InnerProperty, "BuildableItems"), "BuildableItems");

        private int GetCollectionCount(object? collectionValue, string memberName)
        {
            if (collectionValue == null)
                return 0;

            if (collectionValue is IList list)
                return list.Count;

            Logger.Warning(
                $"{GetType().Name}.{memberName}: value of type '{collectionValue.GetType().FullName}' does not implement IList; using fallback count path.");

            var type = collectionValue.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;

            try
            {
                var countProperty = type.GetProperty("Count", flags);
                if (countProperty != null)
                {
                    var countValue = countProperty.GetValue(collectionValue, null);
                    if (countValue is int count)
                        return count;
                }

                var lengthProperty = type.GetProperty("Length", flags);
                if (lengthProperty != null)
                {
                    var lengthValue = lengthProperty.GetValue(collectionValue, null);
                    if (lengthValue is int length)
                        return length;
                }
            }
            catch (System.Exception ex)
            {
                Logger.Warning(
                    $"{GetType().Name}.{memberName}: failed reading Count/Length via reflection from '{type.FullName}': {ex.Message}");
            }

            if (collectionValue is IEnumerable enumerable)
            {
                int count = 0;
                var enumerator = enumerable.GetEnumerator();
                try
                {
                    while (enumerator.MoveNext())
                        count++;
                }
                finally
                {
                    if (enumerator is System.IDisposable disposable)
                        disposable.Dispose();
                }

                return count;
            }

            Logger.Warning(
                $"{GetType().Name}.{memberName}: unable to determine count for value of type '{type.FullName}'; returning 0.");
            return 0;
        }

        /// <summary>
        /// Gets the position of the NPC spawn point for this property.
        /// Returns Vector3.zero if no NPC spawn point is configured.
        /// </summary>
        public Vector3 NPCSpawnPosition =>
            InnerProperty.NPCSpawnPoint != null ? InnerProperty.NPCSpawnPoint.position : Vector3.zero;

        /// <summary>
        /// Gets the number of employee idle points configured for this property.
        /// </summary>
        public int EmployeeIdlePointCount =>
            InnerProperty.EmployeeIdlePoints?.Length ?? 0;

        /// <summary>
        /// Gets the position of a specific employee idle point by index.
        /// </summary>
        /// <param name="index">The zero-based index of the idle point.</param>
        /// <returns>The position of the idle point, or Vector3.zero if the index is invalid.</returns>
        public Vector3 GetEmployeeIdlePointPosition(int index)
        {
            if (InnerProperty.EmployeeIdlePoints != null &&
                index >= 0 &&
                index < InnerProperty.EmployeeIdlePoints.Length &&
                InnerProperty.EmployeeIdlePoints[index] != null)
            {
                return InnerProperty.EmployeeIdlePoints[index].position;
            }
            return Vector3.zero;
        }

        /// <summary>
        /// Gets the number of unassigned beds currently available in this property.
        /// </summary>
        /// <returns>The count of beds that do not have an assigned employee.</returns>
        public int GetUnassignedBedCount() =>
            InnerProperty.GetUnassignedBeds().Count;

        /// <summary>
        /// INTERNAL: Prefix used for locating property signs in the scene hierarchy.
        /// </summary>
        internal virtual string SignPrefix => "@Properties/";

        /// <summary>
        /// INTERNAL: Path to the whiteboard text object in the scene hierarchy for updating the property price display.
        /// </summary>
        internal virtual string WhiteboardPath =>
            $"Map/Container/RE Office/Interior/Whiteboard/PropertyListing {PropertyName}/Price";

        /// <summary>
        /// INTERNAL: Collection of potential paths to the sign text objects in the scene hierarchy for updating the property price display.
        /// </summary>
        internal virtual IEnumerable<string> SignPaths
        {
            get
            {
                var baseName = PropertyName.Replace(" ", "");
                yield return $"{SignPrefix}{baseName}/ForSaleSign/Price";
                yield return $"{SignPrefix}{PropertyName}/ForSaleSign/Price";
                yield return $"{SignPrefix}{baseName}/ForSaleSign (1)/Price";
                yield return $"{SignPrefix}{PropertyName}/ForSaleSign (1)/Price";
            }
        }

        /// <summary>
        /// INTERNAL: Updates the price display on both the whiteboard and property signs in the game world.
        /// Will not update property sign for Sweatshop property, as it uses a Texture based sign.
        /// </summary>
        /// <param name="price">The new price to display.</param>
        internal void UpdatePriceDisplay(float price)
        {
            var formattedPrice = MoneyManager.FormatAmount(price);

            if (_registeredCode != null)
            {
                SetOwnDisplayText("Price", formattedPrice, onSign: true);
                return;
            }

            // Whiteboard update
            TrySetTMPText(WhiteboardPath, formattedPrice, "whiteboard");

            // Sign updates
            foreach (var path in SignPaths)
            {
                if (TrySetTMPText(path, formattedPrice, "sign"))
                    break;
            }
        }

        // A mod-built property carries its own for-sale sign and listing poster, which the vanilla scene paths miss. These
        // are the children vanilla fills when the property starts; only the listing shows the employee capacity.
        private void SetOwnDisplayText(string child, string text, bool onSign)
        {
            var inner = InnerProperty;
            bool shown = onSign && inner.ForSaleSign != null && TrySetChildText(inner.ForSaleSign.transform, child, text);
            if (inner.ListingPoster != null && TrySetChildText(inner.ListingPoster, child, text))
                shown = true;
            if (!shown)
                Logger.Debug($"Custom property '{_registeredCode}' has no for-sale sign or listing to show '{child}' on.");
        }

        private static bool TrySetChildText(Transform parent, string path, string text)
        {
            var child = parent.Find(path);
            var textComp = child != null ? child.GetComponent<TMP_Text>() : null;
            if (textComp == null)
                return false;
            textComp.text = text;
            return true;
        }

        /// <summary>
        /// INTERNAL: Attempts to find a TextMeshPro text component at the specified path and update its text to display the given price.
        /// </summary>
        /// <param name="path">The hierarchy path to the GameObject containing the TMP_Text component.</param>
        /// <param name="priceText">The formatted price text to set.</param>
        /// <param name="context">A string indicating the context (e.g., "whiteboard" or "sign") for logging purposes.</param>
        /// <returns>True if the text was successfully updated; otherwise, false.</returns>
        internal bool TrySetTMPText(string path, string priceText, string context)
        {
            var obj = GameObject.Find(path);
            if (obj != null)
            {
                var textComp = obj.GetComponent<TMP_Text>();
                if (textComp != null)
                {
                    textComp.text = priceText;
                    return true;
                }
                Debug.LogWarning($"TMP_Text not found on {context} price object.");
            }
            else
            {
                Debug.LogWarning($"{context} price object not found at path: {path}");
            }
            return false;
        }
    }
}
