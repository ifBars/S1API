#if IL2CPPMELON
using S1Temperature = Il2CppScheduleOne.Temperature;
#elif MONOMELON
using S1Temperature = ScheduleOne.Temperature;
#endif

namespace S1API.Temperature
{
    /// <summary>
    /// Formats and converts temperatures with the game's native temperature helpers.
    /// </summary>
    public static class TemperatureUtility
    {
        /// <summary>
        /// Gets whether the game's temperature system is currently enabled.
        /// </summary>
        public static bool TemperatureSystemEnabled =>
            S1Temperature.TemperatureUtility.TemperatureSystemEnabled;

        /// <summary>
        /// Converts a Celsius temperature to Fahrenheit.
        /// </summary>
        /// <param name="celsius">The temperature in degrees Celsius.</param>
        /// <returns>The temperature in degrees Fahrenheit.</returns>
        public static float ToFahrenheit(float celsius) =>
            S1Temperature.TemperatureUtility.ToFahrenheit(celsius);

        /// <summary>
        /// Formats a Celsius temperature with the game's Celsius unit display.
        /// </summary>
        /// <param name="celsius">The temperature in degrees Celsius.</param>
        /// <param name="decimalPoints">The number of decimal places to display.</param>
        /// <returns>The formatted Celsius temperature.</returns>
        /// <remarks>
        /// Game 0.4.8 removed the native helper. S1API keeps the 0.4.7 output: the rounding step is
        /// <c>1 / (decimalPoints + 1)</c>, the number uses the current culture, and the unit is <c>" °C"</c>.
        /// </remarks>
        public static string FormatCelsiusTemperature(float celsius, int decimalPoints) =>
            FormatLegacy(celsius, decimalPoints, "C");

        /// <summary>
        /// Formats a Fahrenheit temperature with the game's Fahrenheit unit display.
        /// </summary>
        /// <param name="fahrenheit">The temperature in degrees Fahrenheit.</param>
        /// <param name="decimalPoints">The number of decimal places to display.</param>
        /// <returns>The formatted Fahrenheit temperature.</returns>
        /// <remarks>
        /// Game 0.4.8 removed the native helper. S1API keeps the 0.4.7 output, like
        /// <see cref="FormatCelsiusTemperature"/>, with the unit <c>" °F"</c>.
        /// </remarks>
        public static string FormatFahrenheitTemperature(float fahrenheit, int decimalPoints) =>
            FormatLegacy(fahrenheit, decimalPoints, "F");

        private static string FormatLegacy(float value, int decimalPoints, string unit)
        {
            float steps = decimalPoints + 1;
            float rounded = UnityEngine.Mathf.RoundToInt(value * steps) / steps;
            return $"{rounded} °{unit}";
        }

        /// <summary>
        /// Formats a Celsius temperature with the unit selected by the game.
        /// </summary>
        /// <param name="celsius">The temperature in degrees Celsius.</param>
        /// <param name="decimalPoints">The number of decimal places to display.</param>
        /// <returns>The formatted temperature.</returns>
        public static string FormatTemperatureWithAppropriateUnit(
            float celsius,
            int decimalPoints = 1) =>
            S1Temperature.TemperatureUtility.FormatTemperatureWithAppropriateUnit(celsius, decimalPoints);

        /// <summary>
        /// Normalizes a Celsius temperature with the game's native temperature range.
        /// </summary>
        /// <param name="celsius">The temperature in degrees Celsius.</param>
        /// <returns>The normalized temperature.</returns>
        public static float NormalizeTemperature(float celsius) =>
            S1Temperature.TemperatureUtility.NormalizeTemperature(celsius);
    }
}
