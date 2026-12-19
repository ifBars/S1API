using S1API.Logging;

namespace S1API.Internal.Properties
{
    /// <summary>
    /// The log of the custom property code. Routine lines go to <see cref="Log.Debug"/> and show only with verbose S1API
    /// logging; warnings and errors always show.
    /// </summary>
    internal sealed class PropertyLog
    {
        private readonly Log _log;

        internal PropertyLog(string source)
        {
            _log = new Log(source);
        }

        /// <summary>Receives every line with its level ("debug", "warn" or "error") in place of MelonLoader in unit tests.</summary>
        internal static System.Action<string, string>? Sink { get; set; }

        internal void Debug(string message)
        {
            if (Sink != null) { Sink("debug", message); return; }
            _log.Debug(message);
        }

        internal void Warning(string message)
        {
            if (Sink != null) { Sink("warn", message); return; }
            _log.Warning(message);
        }

        internal void Error(string message)
        {
            if (Sink != null) { Sink("error", message); return; }
            _log.Error(message);
        }
    }
}
