using System;
using System.Collections.Generic;
using System.Globalization;
using S1API.Lifecycle;
using S1API.Logging;

namespace S1API.Internal.Lifecycle
{
    /// <summary>
    /// Save vetoes and load gates registered through <see cref="GameLifecycle"/>.
    /// </summary>
    /// <remarks>
    /// A veto is asked before every save that vanilla would run; the first one that returns a reason blocks it. A
    /// load gate defers <c>LoadManager.StartGame</c> and <c>JoinGame</c> until it opens or its timeout passes; the
    /// deferred call is then made again with the original arguments, unless the load state changed meanwhile.
    /// </remarks>
    internal static class SaveLoadGates
    {
        private static readonly Log Logger = new Log("SaveLoadGates");
        private static readonly List<VetoEntry> Vetoes = new List<VetoEntry>();
        private static readonly List<GateEntry> Gates = new List<GateEntry>();
        private static readonly HashSet<GateEntry> TimedOut = new HashSet<GateEntry>();
        private static readonly HashSet<object> Faulted = new HashSet<object>();

        private static PendingLoad? _pending;
        private static bool _resuming;
        private static bool _shortSaveAllowed;

        /// <summary>Raised when a veto blocks a save.</summary>
        internal static event Action<SaveBlockedEventArgs>? SaveBlocked;

        /// <summary>Test hook that receives every log line (level, message) in place of MelonLoader.</summary>
        internal static Action<string, string>? LogSinkForTesting;

        private static string Num(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>True while a deferred load waits for its gates.</summary>
        internal static bool HasPendingLoad => _pending != null;

        internal static IDisposable AddSaveVeto(string owner, Func<string?> getBlockReason)
        {
            if (string.IsNullOrWhiteSpace(owner))
                throw new ArgumentException("A save veto needs an owner name.", nameof(owner));
            if (getBlockReason == null)
                throw new ArgumentNullException(nameof(getBlockReason));

            var entry = new VetoEntry(owner, getBlockReason);
            Vetoes.Add(entry);
            Debug($"Save veto registered by {owner}.");
            return new Registration(() =>
            {
                if (!Vetoes.Remove(entry))
                    return;
                Faulted.Remove(entry);
                Debug($"Save veto from {owner} removed.");
            });
        }

        internal static IDisposable AddLoadGate(string owner, Func<bool> ready, float timeoutSeconds)
        {
            if (string.IsNullOrWhiteSpace(owner))
                throw new ArgumentException("A load gate needs an owner name.", nameof(owner));
            if (ready == null)
                throw new ArgumentNullException(nameof(ready));
            if (float.IsNaN(timeoutSeconds) || float.IsInfinity(timeoutSeconds) || timeoutSeconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds), "The timeout must be a finite number greater than zero.");

            var entry = new GateEntry(owner, ready, timeoutSeconds);
            Gates.Add(entry);
            Debug($"Load gate registered by {owner} (timeout {Num(timeoutSeconds, "0.#")} s).");
            return new Registration(() =>
            {
                if (!Gates.Remove(entry))
                    return;
                TimedOut.Remove(entry);
                Faulted.Remove(entry);
                Debug($"Load gate from {owner} removed.");
            });
        }

        /// <summary>
        /// Asks the vetoes about the save that <c>SaveManager.Save()</c> starts and holds the answer until
        /// <see cref="EndSave"/>, so the nested <c>Save(string)</c> call does not ask again.
        /// </summary>
        /// <param name="vanillaRejection">Why vanilla ignores this save, or null when it runs. Nothing is asked then.</param>
        internal static bool BeginSave(string? vanillaRejection)
        {
            _shortSaveAllowed = false;
            if (vanillaRejection != null)
            {
                Debug($"Save vetoes not asked: vanilla ignores the save ({vanillaRejection}).");
                return true;
            }

            bool allowed = AllowSave("Save");
            _shortSaveAllowed = allowed;
            return allowed;
        }

        /// <summary>Ends the hold that <see cref="BeginSave"/> set.</summary>
        internal static void EndSave() => _shortSaveAllowed = false;

        /// <summary>
        /// Asks the vetoes about a direct <c>SaveManager.Save(string)</c> call. A call made by <c>Save()</c> was
        /// already answered by <see cref="BeginSave"/>.
        /// </summary>
        /// <param name="vanillaRejection">Why vanilla ignores this save, or null when it runs. Nothing is asked then.</param>
        internal static bool AllowSaveToFolder(string? vanillaRejection)
        {
            if (_shortSaveAllowed)
                return true;
            if (vanillaRejection != null)
            {
                Debug($"Save vetoes not asked: vanilla ignores the save ({vanillaRejection}).");
                return true;
            }
            return AllowSave("Save");
        }

        /// <summary>
        /// Asks every veto. Returns false, logs a warning and raises <see cref="SaveBlocked"/> when one returns a
        /// reason. A veto that throws is logged and skipped.
        /// </summary>
        internal static bool AllowSave(string what)
        {
            // A veto may dispose registrations while it runs; walk a snapshot and skip entries removed meanwhile.
            foreach (var veto in Vetoes.ToArray())
            {
                if (!Vetoes.Contains(veto))
                    continue;

                string? reason;
                try
                {
                    reason = veto.GetBlockReason();
                }
                catch (Exception ex)
                {
                    if (Faulted.Add(veto))
                        Error($"Save veto from {veto.Owner} threw and is skipped: {ex}");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(reason))
                    continue;

                Warning($"{what} blocked by {veto.Owner}: {reason}");
                RaiseSaveBlocked(new SaveBlockedEventArgs(veto.Owner, reason!));
                return false;
            }
            return true;
        }

        /// <summary>
        /// Defers a load while a gate is closed. Returns true when the call was taken over; <paramref name="resume"/>
        /// makes the same call again once every gate is open or timed out.
        /// </summary>
        /// <param name="what">Name of the deferred call, for the log.</param>
        /// <param name="resume">Makes the call again with the original arguments.</param>
        /// <param name="now">Current time in seconds; the gate timeouts count from it.</param>
        /// <param name="staleReason">Checked before the resume; a returned text drops the load instead.</param>
        /// <param name="onAbandoned">Called when the load is dropped, replaced or fails to resume.</param>
        internal static bool TryDefer(string what, Action resume, float now, Func<string?>? staleReason = null, Action? onAbandoned = null)
        {
            if (resume == null)
                throw new ArgumentNullException(nameof(resume));
            if (_resuming)
                return false;

            // A new load starts a new session: a faulty veto or gate is reported again.
            TimedOut.Clear();
            Faulted.Clear();
            var closed = ClosedGates(0f);
            if (closed.Count == 0)
            {
                Debug($"{what} is not deferred: no load gate is closed.");
                return false;
            }

            var replaced = _pending;
            if (replaced != null)
            {
                Warning($"{what} replaces the deferred {replaced.What}.");
                Abandon(replaced);
            }

            _pending = new PendingLoad(what, resume, now, staleReason, onAbandoned);
            Debug($"{what} deferred until the load gate of {string.Join(", ", closed)} opens.");
            return true;
        }

        /// <summary>
        /// Checks the gates of the deferred load once and starts it when none is closed. Called every frame while a
        /// load waits.
        /// </summary>
        /// <returns>True when no load is waiting any more.</returns>
        internal static bool Poll(float now)
        {
            var pending = _pending;
            if (pending == null)
                return true;

            var closed = ClosedGates(now - pending.Since);
            if (closed.Count > 0)
                return false;

            _pending = null;
            float waited = now - pending.Since;
            string why = TimedOut.Count > 0 ? $"waited {Num(waited, "0.0")} s, {TimedOut.Count} gate(s) timed out" : $"gates open after {Num(waited, "0.0")} s";
            Resume(pending, why);
            TimedOut.Clear();
            return true;
        }

        /// <summary>Starts the deferred load now, for a gate check that failed.</summary>
        internal static void ForceResume()
        {
            var pending = _pending;
            _pending = null;
            if (pending != null)
                Resume(pending, "gate check failed");
        }

        private static void Resume(PendingLoad pending, string why)
        {
            string? stale = null;
            if (pending.StaleReason != null)
            {
                try { stale = pending.StaleReason(); }
                catch (Exception ex) { Error($"State check for the deferred {pending.What} failed, it starts anyway: {ex}"); }
            }

            if (!string.IsNullOrEmpty(stale))
            {
                Warning($"Deferred {pending.What} dropped: {stale}.");
                Abandon(pending);
                return;
            }

            _resuming = true;
            try
            {
                Debug($"Deferred {pending.What} starts now ({why}).");
                pending.Resume();
            }
            catch (Exception ex)
            {
                Error($"Deferred {pending.What} failed: {ex}");
                Abandon(pending);
            }
            finally
            {
                _resuming = false;
            }
        }

        private static void Abandon(PendingLoad pending)
        {
            if (pending.OnAbandoned == null)
                return;
            try { pending.OnAbandoned(); }
            catch (Exception ex) { Error($"Cleanup of the deferred {pending.What} failed: {ex}"); }
        }

        /// <summary>Owners of the gates that are still closed after <paramref name="waited"/> seconds.</summary>
        private static List<string> ClosedGates(float waited)
        {
            var closed = new List<string>();
            foreach (var gate in Gates.ToArray())
            {
                if (!Gates.Contains(gate))
                    continue;
                if (TimedOut.Contains(gate))
                    continue;

                bool ready;
                try
                {
                    ready = gate.Ready();
                }
                catch (Exception ex)
                {
                    if (Faulted.Add(gate))
                        Error($"Load gate from {gate.Owner} threw and is treated as open: {ex}");
                    continue;
                }

                if (ready)
                    continue;

                if (waited >= gate.TimeoutSeconds)
                {
                    TimedOut.Add(gate);
                    Error($"Load gate from {gate.Owner} did not open within {Num(gate.TimeoutSeconds, "0.#")} s. The load continues without it.");
                    continue;
                }
                closed.Add(gate.Owner);
            }
            return closed;
        }

        private static void RaiseSaveBlocked(SaveBlockedEventArgs args)
        {
            var handlers = SaveBlocked;
            if (handlers == null)
                return;
            foreach (var handler in handlers.GetInvocationList())
            {
                try { ((Action<SaveBlockedEventArgs>)handler)(args); }
                catch (Exception ex) { Error($"OnSaveBlocked handler {handler.Method.DeclaringType?.FullName}.{handler.Method.Name} threw: {ex}"); }
            }
        }

        internal static void ResetForTesting()
        {
            Vetoes.Clear();
            Gates.Clear();
            TimedOut.Clear();
            Faulted.Clear();
            _pending = null;
            _resuming = false;
            _shortSaveAllowed = false;
            SaveBlocked = null;
            LogSinkForTesting = null;
        }

        private static void Debug(string message)
        {
            if (LogSinkForTesting != null) { LogSinkForTesting("debug", message); return; }
            Logger.Debug(message);
        }

        private static void Warning(string message)
        {
            if (LogSinkForTesting != null) { LogSinkForTesting("warn", message); return; }
            Logger.Warning(message);
        }

        private static void Error(string message)
        {
            if (LogSinkForTesting != null) { LogSinkForTesting("error", message); return; }
            Logger.Error(message);
        }

        private sealed class VetoEntry
        {
            internal VetoEntry(string owner, Func<string?> getBlockReason) { Owner = owner; GetBlockReason = getBlockReason; }
            internal string Owner { get; }
            internal Func<string?> GetBlockReason { get; }
        }

        private sealed class GateEntry
        {
            internal GateEntry(string owner, Func<bool> ready, float timeoutSeconds) { Owner = owner; Ready = ready; TimeoutSeconds = timeoutSeconds; }
            internal string Owner { get; }
            internal Func<bool> Ready { get; }
            internal float TimeoutSeconds { get; }
        }

        private sealed class PendingLoad
        {
            internal PendingLoad(string what, Action resume, float since, Func<string?>? staleReason, Action? onAbandoned)
            {
                What = what;
                Resume = resume;
                Since = since;
                StaleReason = staleReason;
                OnAbandoned = onAbandoned;
            }

            internal string What { get; }
            internal Action Resume { get; }
            internal float Since { get; }
            internal Func<string?>? StaleReason { get; }
            internal Action? OnAbandoned { get; }
        }

        private sealed class Registration : IDisposable
        {
            private Action? _dispose;
            internal Registration(Action dispose) { _dispose = dispose; }
            public void Dispose()
            {
                var dispose = _dispose;
                _dispose = null;
                dispose?.Invoke();
            }
        }
    }
}
