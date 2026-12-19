namespace S1API.Property
{
    /// <summary>
    /// Event arguments for <see cref="PropertyManager.OnPropertyLoaded"/>.
    /// </summary>
    public class PropertyLoadedEventArgs
    {
        /// <summary>
        /// The property whose base data was just applied.
        /// </summary>
        public PropertyWrapper Property { get; }

        /// <summary>
        /// The number of employees in the saved data of the property.
        /// </summary>
        public int SavedEmployeeCount { get; }

        /// <summary>
        /// INTERNAL: Constructor used by S1API patches.
        /// </summary>
        internal PropertyLoadedEventArgs(PropertyWrapper property, int savedEmployeeCount)
        {
            Property = property;
            SavedEmployeeCount = savedEmployeeCount;
        }
    }
}
