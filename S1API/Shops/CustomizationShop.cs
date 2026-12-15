namespace S1API.Shops
{
    /// <summary>
    /// The character customization shops a mod can list options in.
    /// </summary>
    public enum CustomizationShop
    {
        /// <summary>
        /// The tattoo parlour.
        /// </summary>
        Tattoo = 0,

        /// <summary>
        /// The barbershop. Only the hair style and beard categories apply options to the character; an option for
        /// any other barber category is refused with a warning.
        /// </summary>
        Barber = 1
    }
}
