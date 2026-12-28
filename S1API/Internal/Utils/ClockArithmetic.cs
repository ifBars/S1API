namespace S1API.Internal.Utils
{
    /// <summary>
    /// INTERNAL: Arithmetic on the game's 24-hour HHMM times, where 2155 means 21:55.
    /// </summary>
    internal static class ClockArithmetic
    {
        private const int MinutesPerDay = 1440;

        /// <summary>
        /// Minutes from one time to the next occurrence of another, across midnight if needed.
        /// </summary>
        internal static int MinutesBetween(int from, int to)
        {
            int minutes = ToMinutes(to) - ToMinutes(from);
            return minutes < 0 ? minutes + MinutesPerDay : minutes;
        }

        /// <summary>
        /// The time a number of minutes (up to a day) before another one.
        /// </summary>
        internal static int Subtract(int time, int minutes)
        {
            int total = (ToMinutes(time) - minutes + MinutesPerDay) % MinutesPerDay;
            return total / 60 * 100 + total % 60;
        }

        private static int ToMinutes(int time) => time / 100 * 60 + time % 100;
    }
}
