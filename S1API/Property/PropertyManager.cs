using System.Collections.Generic;
#if IL2CPPMELON
using Il2CppScheduleOne.Property;
#elif MONOMELON
using ScheduleOne.Property;
#endif
namespace S1API.Property
{
    /// <summary>
    /// Provides methods for managing and retrieving property data within the application.
    /// </summary>
    public static class PropertyManager
    {
        /// <summary>
        /// Retrieves a list of all properties available.
        /// </summary>
        /// <returns>A list of <see cref="PropertyWrapper"/> objects representing all available properties.</returns>
        public static List<PropertyWrapper> GetAllProperties()
        {
            var list = new List<PropertyWrapper>();
#if IL2CPPMELON
            foreach (var prop in Il2CppScheduleOne.Property.Property.Properties)
#else
            foreach (var prop in ScheduleOne.Property.Property.Properties)
#endif
            {
                list.Add(new PropertyWrapper(prop));
            }
            return list;
        }

        /// Retrieves a list of all properties that are currently owned.
        /// <returns>
        /// A list of PropertyWrapper objects representing the owned properties.
        /// </returns>
        public static List<PropertyWrapper> GetOwnedProperties()
        {
            var list = new List<PropertyWrapper>();
#if IL2CPPMELON
            foreach (var prop in Il2CppScheduleOne.Property.Property.OwnedProperties)
#elif MONOMELON
            foreach (var prop in ScheduleOne.Property.Property.OwnedProperties)
#endif
            {
                list.Add(new PropertyWrapper(prop));
            }
            return list;
        }

        /// <summary>
        /// Finds a property with the given name from the list of available properties.
        /// </summary>
        /// <param name="name">The name of the property to search for.</param>
        /// <returns>
        /// A <see cref="PropertyWrapper"/> representing the property with the specified name if found; otherwise, null.
        /// </returns>
        public static PropertyWrapper? FindPropertyByName(string name)
        {
#if IL2CPPMELON
            foreach (var prop in Il2CppScheduleOne.Property.Property.Properties)
#elif MONOMELON
            foreach (var prop in ScheduleOne.Property.Property.Properties)
#endif
            {
                if (prop.PropertyName == name)
                {
                    return new PropertyWrapper(prop);
                }
            }
            return null;
        }

        /// <summary>
        /// Registers a property the vanilla game does not know and that the calling mod builds itself. S1API then keeps
        /// its save file when the property is not in the world, delays loading its saved objects and employees and the
        /// start of the heatmap until the property and its root exist, and raises <see cref="OnPropertyLoaded"/> for it.
        /// </summary>
        /// <param name="def">What to register. Register only properties the mod actually builds.</param>
        /// <returns>
        /// A wrapper for the property. It stays usable before the property exists: <see cref="PropertyWrapper.PropertyCode"/>
        /// and <see cref="PropertyWrapper.ContentCullingLocked"/> work at once, everything else needs
        /// <see cref="PropertyWrapper.IsInWorld"/>.
        /// </returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="def"/> is null.</exception>
        /// <exception cref="System.ArgumentException">The definition has no code.</exception>
        /// <remarks>
        /// Register once at mod startup (for example in <c>OnInitializeMelon</c>). The game starts its heatmap when the
        /// world scene loads, before <c>GameLifecycle.OnPreLoad</c>, so a property registered in <c>OnPreLoad</c> misses
        /// the heatmap wait in the first world of a session and has no temperature view until the next world load. Saved
        /// files and deferred loads are covered either way.
        /// Registering a code again replaces its definition (and its <c>Root</c>) and returns a wrapper for the same
        /// property.
        /// Co-op: S1API does not spawn or sync the property. The mod has to network-spawn the property object so
        /// clients get it; S1API only keeps the save data and defers loads on the peer that loads the save.
        /// Give-up: when the property or its <c>Root</c> is still missing 180 seconds after a load was deferred, S1API
        /// stops waiting. That property's objects and employees stay unloaded, its save file stays as it is, and the
        /// property is not saved until the next save load.
        /// Legacy folder saves: S1API defers the load of a property saved in the old folder layout too, but vanilla deletes
        /// every folder under <c>Properties</c> on each save, so a save before the property is built loses that folder.
        /// </remarks>
        public static PropertyWrapper Register(CustomPropertyDefinition def) =>
            global::S1API.Internal.Properties.CustomProperties.Register(def);

        /// <summary>
        /// Fired on the peer that loads the save (the host), once per saved property, after its base data is applied and before
        /// its objects and employees load. <see cref="PropertyLoadedEventArgs.SavedEmployeeCount"/> is the number of
        /// employees in the save data.
        /// </summary>
        /// <remarks>
        /// This is the last point to add build tiles, idle points or beds that saved objects and employees need. A
        /// handler that throws is logged and the other handlers still run.
        /// </remarks>
        public static event System.Action<PropertyLoadedEventArgs>? OnPropertyLoaded
        {
            add => global::S1API.Internal.Properties.PropertyHooks.Loaded += value;
            remove => global::S1API.Internal.Properties.PropertyHooks.Loaded -= value;
        }
    }
}
