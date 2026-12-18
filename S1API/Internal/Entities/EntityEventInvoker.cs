using System;
using System.Collections.Generic;
using System.Reflection;
using S1API.Logging;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Runs the handlers of the NPC and player events, each in its own try/catch, so a throwing handler
    /// is logged and the others still run.
    /// </summary>
    /// <remarks>
    /// Callers check for handlers before they build arguments or log text, so an event without subscribers costs
    /// one null check. Routine lines go to the debug level and stay hidden unless verbose logging is on. A handler
    /// that keeps throwing (for example on every hit, on every peer) is logged with its stack once per event; its
    /// later failures go to the debug level only.
    /// </remarks>
    internal static class EntityEventInvoker
    {
        private static readonly Log Logger = new Log("EntityEvents");

        // Keyed by the handler's method rather than the delegate, so a closure over one NPC does not keep it alive
        // and the same handler failing for many NPCs is reported once.
        private static readonly HashSet<(MethodInfo Handler, string EventName)> ReportedFailures =
            new HashSet<(MethodInfo Handler, string EventName)>();

        /// <summary>Receives every log line instead of the logger when set; used by the tests.</summary>
        internal static Action<string, string>? LogSinkForTesting;

        /// <summary>Whether debug lines are written; callers check it before they build a debug message.</summary>
        internal static bool DebugEnabled =>
            LogSinkForTesting != null || S1APIPreferences.EnableVerboseLogging?.Value == true;

        internal static void Invoke(Action? handlers, string eventName, string owner)
        {
            if (handlers == null)
                return;
            foreach (var handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception ex)
                {
                    ReportFailure(handler, eventName, owner, ex);
                }
            }
        }

        internal static void Invoke<T>(Action<T>? handlers, T arg, string eventName, string owner)
        {
            if (handlers == null)
                return;
            foreach (var handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<T>)handler)(arg);
                }
                catch (Exception ex)
                {
                    ReportFailure(handler, eventName, owner, ex);
                }
            }
        }

        internal static void Invoke<T1, T2>(Action<T1, T2>? handlers, T1 arg1, T2 arg2, string eventName, string owner)
        {
            if (handlers == null)
                return;
            foreach (var handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<T1, T2>)handler)(arg1, arg2);
                }
                catch (Exception ex)
                {
                    ReportFailure(handler, eventName, owner, ex);
                }
            }
        }

        private static void ReportFailure(Delegate handler, string eventName, string owner, Exception ex)
        {
            if (ReportedFailures.Add((handler.Method, eventName)))
            {
                Error($"A handler of {eventName} of {owner} threw; later failures of this handler are logged at debug level only: {ex}");
                return;
            }
            if (DebugEnabled)
                Debug($"A handler of {eventName} of {owner} threw again: {ex.GetType().Name}: {ex.Message}");
        }

        internal static void Debug(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("debug", message);
            else Logger.Debug(message);
        }

        internal static void Warn(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("warn", message);
            else Logger.Warning(message);
        }

        internal static void Error(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("error", message);
            else Logger.Error(message);
        }
    }
}
