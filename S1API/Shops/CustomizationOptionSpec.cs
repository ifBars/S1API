namespace S1API.Shops
{
    /// <summary>
    /// Describes one option a mod lists in a character customization shop category.
    /// </summary>
    public sealed class CustomizationOptionSpec
    {
        /// <summary>
        /// English name of the shop category to list the option in, as the English shop shows it (for example
        /// "Chest", "Left Arm" or "Hair Style"). Compared ignoring case, spaces and underscores. Required.
        /// </summary>
        /// <remarks>
        /// Always pass the English name. Game 0.4.8 localizes the category names the shop shows, so how the name is
        /// matched may change there, but this property keeps taking the English name. A name the shop does not have
        /// is reported with one warning when the shop loads, and the option is not listed.
        /// </remarks>
        public string Category { get; set; } = string.Empty;

        /// <summary>
        /// Text shown on the option button. Required.
        /// </summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>
        /// Price in dollars. 0 shows "Free". Must not be negative.
        /// </summary>
        public float Price { get; set; }

        /// <summary>
        /// Id of the avatar object the shop adds to the previewed appearance when the option is selected.
        /// It must exist in the avatar object library when the shop is built (custom avatar objects registered
        /// through S1API are included). Required.
        /// </summary>
        public string AvatarObjectId { get; set; } = string.Empty;
    }
}
