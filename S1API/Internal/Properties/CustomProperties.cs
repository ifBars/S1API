#if IL2CPPMELON
using S1Property = Il2CppScheduleOne.Property;
#elif MONOMELON
using S1Property = ScheduleOne.Property;
#endif

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using S1API.Lifecycle;
using S1API.Property;

namespace S1API.Internal.Properties
{
    /// <summary>
    /// The registry behind <see cref="PropertyManager.Register"/>: which property codes are custom, what vanilla must keep
    /// of them, and which loads wait until the mod has built the property.
    /// </summary>
    /// <remarks>
    /// Vanilla knows the property list when the world loads. A mod that builds a property later would lose its save file
    /// (vanilla deletes files it did not list), see its objects fail to load (the property is not there yet) and get no
    /// heatmap (the heatmap reads the property list once). The patches in <c>CustomPropertyPatches</c> route those three
    /// cases through this class.
    /// </remarks>
    internal static class CustomProperties
    {
        /// <summary>Seconds a load or the heatmap waits for a registered property before it gives up.</summary>
        internal const float WaitSeconds = 180f;

        // How often the pump checks for built properties while no load or heatmap start waits (the menu, or a save that
        // never builds the property). Deferred loads and the heatmap start are still checked every frame.
        private const float IdlePollSeconds = 0.25f;

        private static readonly PropertyLog Logger = new PropertyLog("CustomProperties");
        // The value is a JSON string, so it may hold escaped quotes and backslashes.
        private static readonly Regex SavedCode = new Regex("\"PropertyCode\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

        private sealed class Registration
        {
            public CustomPropertyDefinition Def = null!;
            public bool Bound;
            public bool RootErrorLogged;
        }

        private sealed class DeferredLoad
        {
            public string Code = string.Empty;
            public string What = string.Empty;
            public Action Replay = null!;
            public float Deadline;
        }

        private static readonly Dictionary<string, Registration> Registrations = new Dictionary<string, Registration>(StringComparer.Ordinal);
        private static readonly List<DeferredLoad> Loads = new List<DeferredLoad>();
        // Loads that left the queue because their property is ready and whose replay has not returned yet.
        private static readonly List<DeferredLoad> InFlight = new List<DeferredLoad>();
        private static readonly HashSet<string> TimedOut = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> SaveSkipWarned = new HashSet<string>(StringComparer.Ordinal);
        private static Action? _heatmapStart;
        private static Func<bool>? _heatmapAlive;
        private static float _heatmapDeadline;
        private static bool _loadComplete;
        private static bool _startingHeatmap;
        private static bool _pumpRunning;
        private static bool _lifecycleHooked;

        /// <summary>The parts of the game the registry reads, replaceable so unit tests run without Unity.</summary>
        internal sealed class Environment
        {
            /// <summary>Answers "is this property in the world".</summary>
            internal Func<string, bool>? Exists { get; set; }
            /// <summary>The clock, in seconds.</summary>
            internal Func<float>? Now { get; set; }
            /// <summary>Replaces starting the per-frame pump.</summary>
            internal Action? StartPump { get; set; }
        }

        /// <summary>Null in the game; unit tests set it.</summary>
        internal static Environment? TestEnvironment { get; set; }

        internal static int RegisteredCount => Registrations.Count;
        internal static int DeferredLoadCount => Loads.Count;
        internal static bool HeatmapDeferred => _heatmapStart != null;

        internal static bool IsRegistered(string? code) => code != null && Registrations.ContainsKey(code);

        internal static PropertyWrapper Register(CustomPropertyDefinition def)
        {
            if (def == null)
                throw new ArgumentNullException(nameof(def));
            if (string.IsNullOrEmpty(def.Code))
            {
                Logger.Error("Register needs a property code; the definition was refused.");
                throw new ArgumentException("A custom property needs a Code.", nameof(def));
            }
            // A copy, so later edits of the caller's object do not change what was registered.
            var copy = new CustomPropertyDefinition
            {
                Code = def.Code,
                Name = def.Name,
                Price = def.Price,
                Root = def.Root,
                EmployeeCapacity = def.EmployeeCapacity,
                KeepSaveWhenMissing = def.KeepSaveWhenMissing,
            };
            if (Registrations.TryGetValue(def.Code, out var existing))
            {
                // A mod that registers again for every world it builds gets the latest definition (and its Root, which
                // usually captures the new world) in place of the old one.
                var old = existing.Def;
                if (old.Name != copy.Name || old.Price != copy.Price || old.EmployeeCapacity != copy.EmployeeCapacity || old.KeepSaveWhenMissing != copy.KeepSaveWhenMissing)
                    Logger.Warning($"Property '{def.Code}' is registered again with a different definition; the new one replaces the old one.");
                else
                    Logger.Debug($"Property '{def.Code}' is registered again; its root is replaced.");
                existing.Def = copy;
                existing.RootErrorLogged = false;
                return new PropertyWrapper(def.Code);
            }
            Registrations[def.Code] = new Registration { Def = copy };
            Logger.Debug($"Registered custom property '{def.Code}' (save kept while missing: {def.KeepSaveWhenMissing}, waits for root: {def.Root != null}).");
            EnsureLifecycleHook();
            StartPump();
            return new PropertyWrapper(def.Code);
        }

        // ---- save keeping ----

        /// <summary>
        /// Lists the saved property files vanilla must not delete: those of registered properties that are not in the
        /// world right now. Vanilla writes the file of every property that is in the world itself.
        /// </summary>
        /// <param name="kind">"property" or "business", for the log.</param>
        /// <param name="saveFolderName">Folder name of the manager inside the save.</param>
        /// <param name="parentFolderPath">Save folder the manager writes into.</param>
        /// <param name="keep">Receives the file names to keep.</param>
        internal static void KeepSavedFiles(string kind, string saveFolderName, string parentFolderPath, Action<string> keep)
        {
            try
            {
                if (Registrations.Count == 0)
                    return;
                var folder = Path.Combine(parentFolderPath, saveFolderName);
                if (!Directory.Exists(folder))
                    return;
                foreach (var file in Directory.GetFiles(folder, "*.json"))
                {
                    var name = Path.GetFileName(file);
                    string text;
                    try
                    {
                        text = File.ReadAllText(file);
                    }
                    catch (Exception ex)
                    {
                        // Unreadable: keeping the file is safer than letting vanilla delete data that may belong to a registered property.
                        Logger.Warning($"Could not read '{file}' to check it before the save; it is kept: {ex.Message}");
                        keep(name);
                        continue;
                    }
                    var match = SavedCode.Match(text);
                    if (!match.Success)
                        continue;
                    var code = DecodeSavedCode(match.Groups[1].Value);
                    if (!Registrations.TryGetValue(code, out var reg))
                        continue;
                    if (IsLoadUnfinished(code))
                    {
                        keep(name);
                        Logger.Debug($"Custom {kind} '{code}' has a load that has not finished; its saved file '{name}' is kept unchanged.");
                    }
                    else if (reg.Def.KeepSaveWhenMissing && !Exists(code))
                    {
                        keep(name);
                        Logger.Debug($"Custom {kind} '{code}' is not in the world; its saved file '{name}' is kept unchanged.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Checking the saved {kind} files of custom properties failed; the save may delete them: {ex}");
            }
        }

        // ---- deferred loads and heatmap ----

        /// <summary>
        /// True while a load of this registered property is deferred or was given up. The save must neither rewrite nor
        /// delete the property then, because the world holds only part of what the file contains.
        /// </summary>
        internal static bool IsLoadUnfinished(string? code)
        {
            if (code == null || Registrations.Count == 0)
                return false;
            return TimedOut.Contains(code) || HasPendingLoad(code);
        }

        /// <summary>True while any registered property has a deferred or given-up load.</summary>
        internal static bool HasUnfinishedLoads() => Registrations.Count > 0 && (TimedOut.Count > 0 || Loads.Count > 0 || InFlight.Count > 0);

        /// <summary>
        /// True the first time a property is left out of a save in the current world, so the warning is not repeated on
        /// every autosave. A new world resets it.
        /// </summary>
        internal static bool IsFirstSaveSkip(string code) => SaveSkipWarned.Add(code);

        /// <summary>
        /// Called when the save has finished loading. From then on a property that is still absent and has no pending
        /// load is not part of this save, and the heatmap stops waiting for it.
        /// </summary>
        internal static void MarkLoadComplete() => _loadComplete = true;

        /// <summary>The property code in a legacy property folder, read from its Property or Business file; null when there is none.</summary>
        internal static string? ReadSavedCode(string mainPath)
        {
            foreach (var file in new[] { "Property.json", "Business.json" })
            {
                var path = Path.Combine(mainPath, file);
                if (!File.Exists(path))
                    continue;
                var match = SavedCode.Match(File.ReadAllText(path));
                if (match.Success)
                    return DecodeSavedCode(match.Groups[1].Value);
            }
            return null;
        }

        // The file holds the code as a JSON string, so an escaped quote or backslash is decoded before it is compared
        // with the registered code.
        private static string DecodeSavedCode(string raw)
        {
            if (raw.IndexOf('\\') < 0)
                return raw;
            try
            {
                return JsonConvert.DeserializeObject<string>("\"" + raw + "\"") ?? raw;
            }
            catch (JsonException ex)
            {
                Logger.Warning($"Could not decode the saved property code '{raw}'; it is used as written: {ex.Message}");
                return raw;
            }
        }

        /// <summary>
        /// Holds a load back when its property is registered and not ready. Returns true when the load was deferred and the
        /// caller must skip the original; <paramref name="replay"/> runs it once the property is ready.
        /// </summary>
        internal static bool TryDeferLoad(string? code, string what, Action replay)
        {
            if (code == null || !Registrations.TryGetValue(code, out var reg) || IsReady(reg))
                return false;
            Loads.Add(new DeferredLoad { Code = code, What = what, Replay = replay, Deadline = Now() + WaitSeconds });
            Logger.Debug($"Loading '{code}' waits until the property and its root exist ({what}).");
            StartPump();
            return true;
        }

        /// <summary>
        /// Holds the heatmap start back while a registered property is not ready, because the heatmap reads the property
        /// list once. Returns true when the start was deferred; <paramref name="start"/> runs it later.
        /// </summary>
        internal static bool TryDeferHeatmap(Action start, Func<bool>? isAlive = null)
        {
            if (_startingHeatmap || Registrations.Count == 0)
                return false;
            var waiting = HeatmapWaitList(out var unready);
            if (waiting.Count == 0)
            {
                LogHeatmapWithout(unready);
                return false;
            }
            _heatmapStart = start;
            _heatmapAlive = isAlive;
            _heatmapDeadline = Now() + WaitSeconds;
            Logger.Debug($"Heatmap start waits for {waiting.Count} custom propert(ies): {string.Join(", ", waiting)}.");
            StartPump();
            return true;
        }

        // Registered properties the heatmap start still waits for. Once the save has loaded, a property that is absent and
        // has no saved data pending is not part of this save, so waiting longer would only delay the heatmap.
        private static List<string> HeatmapWaitList(out List<string> unready)
        {
            var waiting = new List<string>();
            unready = new List<string>();
            // A copy, because a Root callback may register another property.
            foreach (var reg in new List<Registration>(Registrations.Values))
            {
                var code = reg.Def.Code;
                bool ready = IsReady(reg);
                if (!ready)
                    unready.Add(code);
                // A ready property whose saved load is still queued or replaying holds the heatmap back as well.
                if (HasPendingLoad(code) || (!ready && (!_loadComplete || Exists(code))))
                    waiting.Add(code);
            }
            return waiting;
        }

        private static bool HasPendingLoad(string code)
        {
            for (int i = 0; i < Loads.Count; i++)
                if (Loads[i].Code == code)
                    return true;
            for (int i = 0; i < InFlight.Count; i++)
                if (InFlight[i].Code == code)
                    return true;
            return false;
        }

        // The heatmap sets up a temperature view only for the properties that exist when it starts; vanilla skips the
        // others when a view is switched on.
        private static void LogHeatmapWithout(List<string> unready)
        {
            if (unready.Count > 0)
                Logger.Debug($"Heatmap starts without {string.Join(", ", unready)}; their temperature view is not available.");
        }

        /// <summary>
        /// One step of the wait: binds properties that appeared, runs deferred loads and the heatmap start whose properties
        /// are ready, and gives up on those past their deadline. Returns true while something is still waiting.
        /// </summary>
        internal static bool Pump()
        {
            bool waiting = false;
            foreach (var reg in Registrations.Values)
            {
                if (reg.Bound)
                    continue;
                if (Exists(reg.Def.Code))
                    Bind(reg);
                else
                    waiting = true;
            }

            // Ready loads run in the order they arrived, so a property loads before the business that depends on it.
            var ready = new List<DeferredLoad>();
            for (int i = 0; i < Loads.Count; i++)
            {
                var load = Loads[i];
                if (Registrations.TryGetValue(load.Code, out var reg) && IsReady(reg))
                {
                    Loads.RemoveAt(i--);
                    ready.Add(load);
                }
                else if (Now() >= load.Deadline)
                {
                    Loads.RemoveAt(i--);
                    TimedOut.Add(load.Code);
                    Logger.Error($"Gave up loading '{load.Code}' ({load.What}) after {WaitSeconds:0} s: the property was not built. Its objects and employees are not loaded; the saved file is kept and the property is not saved until the next load.");
                }
            }
            // The batch counts as unfinished until each replay has returned, so a save written during a replay does not
            // write a property that has not been loaded yet.
            InFlight.AddRange(ready);
            foreach (var load in ready)
            {
                Logger.Debug($"Loading '{load.Code}' runs now ({load.What}).");
                try { load.Replay(); }
                catch (Exception ex)
                {
                    // The replay may have stopped half way, so the property must not overwrite its saved file.
                    TimedOut.Add(load.Code);
                    Logger.Error($"Deferred load of '{load.Code}' ({load.What}) threw; the saved file is kept and the property is not saved until the next load: {ex}");
                }
                finally { InFlight.Remove(load); }
            }

            if (_heatmapStart != null)
            {
                bool alive;
                try { alive = _heatmapAlive == null || _heatmapAlive(); }
                catch (Exception ex)
                {
                    Logger.Warning($"Could not check whether the deferred heatmap still exists; it is dropped: {ex.Message}");
                    alive = false;
                }
                if (!alive)
                {
                    _heatmapStart = null;
                    _heatmapAlive = null;
                    Logger.Warning("The deferred heatmap start was dropped because its heatmap no longer exists.");
                }
            }

            if (_heatmapStart != null)
            {
                var pending = HeatmapWaitList(out var unready);
                if (pending.Count == 0 || Now() >= _heatmapDeadline)
                {
                    var start = _heatmapStart;
                    _heatmapStart = null;
                    _heatmapAlive = null;
                    LogHeatmapWithout(unready);
                    if (pending.Count > 0)
                        Logger.Warning($"Heatmap starts after {WaitSeconds:0} s without {string.Join(", ", pending)}; those properties have no temperature view.");
                    else if (unready.Count == 0)
                        Logger.Debug("Heatmap starts now; every custom property is ready.");
                    _startingHeatmap = true;
                    try { start(); }
                    catch (Exception ex) { Logger.Error($"Starting the heatmap failed; temperature views are missing: {ex}"); }
                    finally { _startingHeatmap = false; }
                }
            }

            return waiting || Loads.Count > 0 || _heatmapStart != null;
        }

        /// <summary>True while the heatmap start is being replayed, so its patch lets it through.</summary>
        internal static bool IsStartingHeatmap => _startingHeatmap;

        private static void Bind(Registration reg)
        {
            reg.Bound = true;
            var code = reg.Def.Code;
            if (TestEnvironment?.Exists != null)
            {
                Logger.Debug($"Custom property '{code}' is in the world.");
                return;
            }
            var property = CustomPropertyWorld.Find(code);
            if (property == null)
                return;
            try
            {
                // Through the wrapper, so the property's own for-sale sign and listing show the price and the capacity.
                // The registered wrapper stays quiet about a sign or listing the mod never built.
                var wrapper = new PropertyWrapper(code);
                if (reg.Def.Price > 0f)
                    wrapper.Price = reg.Def.Price;
                if (reg.Def.EmployeeCapacity > 0)
                    wrapper.EmployeeCapacity = reg.Def.EmployeeCapacity;
                if (!string.IsNullOrEmpty(reg.Def.Name) && wrapper.PropertyName != reg.Def.Name)
                    Logger.Warning($"Custom property '{code}' is named '{wrapper.PropertyName}' in the world, the definition says '{reg.Def.Name}'. The save file follows the world name.");
                Logger.Debug($"Custom property '{code}' is in the world (price {wrapper.Price}, {wrapper.EmployeeCapacity} employee(s)).");
            }
            catch (Exception ex)
            {
                Logger.Error($"Applying the definition of custom property '{code}' failed: {ex}");
            }
        }

        internal static bool Exists(string code) =>
            TestEnvironment?.Exists != null ? TestEnvironment.Exists(code) : CustomPropertyWorld.Find(code) != null;

        private static bool IsReady(Registration reg) => Exists(reg.Def.Code) && RootReady(reg);

        private static bool RootReady(Registration reg)
        {
            var root = reg.Def.Root;
            if (root == null)
                return true;
            try
            {
                // The plain null check first skips Unity's lifetime check, a native call on IL2CPP, for an unbuilt root.
                var built = root();
                return !(built is null) && built != null;
            }
            catch (Exception ex)
            {
                if (!reg.RootErrorLogged)
                {
                    reg.RootErrorLogged = true;
                    Logger.Error($"Root of custom property '{reg.Def.Code}' threw, so the property counts as not ready: {ex}");
                }
                return false;
            }
        }

        private static float Now() => TestEnvironment?.Now != null ? TestEnvironment.Now() : UnityNow();

        // Kept apart so that the unit tests, which have no Unity runtime, never compile the Unity call.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float UnityNow() => UnityEngine.Time.unscaledTime;

        // ---- pump ----

        private static void StartPump()
        {
            if (_pumpRunning)
                return;
            _pumpRunning = true;
            if (TestEnvironment?.StartPump != null)
            {
                TestEnvironment.StartPump();
                return;
            }
            MelonLoader.MelonCoroutines.Start(PumpRoutine());
        }

        private static IEnumerator PumpRoutine()
        {
            while (true)
            {
                bool more;
                try
                {
                    more = Pump();
                }
                catch (Exception ex)
                {
                    Logger.Error($"Waiting for custom properties failed and stopped: {ex}");
                    more = false;
                }
                if (!more)
                    break;
                if (Loads.Count == 0 && _heatmapStart == null)
                {
                    float next = Now() + IdlePollSeconds;
                    // A load or heatmap start deferred meanwhile ends the wait early.
                    while (Now() < next && Loads.Count == 0 && _heatmapStart == null)
                        yield return null;
                }
                else
                {
                    yield return null;
                }
            }
            _pumpRunning = false;
        }

        private static void EnsureLifecycleHook()
        {
            if (_lifecycleHooked)
                return;
            _lifecycleHooked = true;
            GameLifecycle.OnPreSceneChange += ClearSceneState;
            // OnPreSceneChange shares one try/catch with every other subscriber, so a throwing subscriber can skip the
            // cleanup. The next world's OnPreLoad repeats the part that is safe at that point.
            GameLifecycle.OnPreLoad += ClearLoadState;
            GameLifecycle.OnLoadComplete += MarkLoadComplete;
        }

        // Property objects, deferred loads and the heatmap belong to the loaded world; registrations belong to the mod.
        private static void ClearSceneState()
        {
            if (Loads.Count > 0 || _heatmapStart != null)
                Logger.Warning($"Scene change dropped {Loads.Count} deferred load(s){(_heatmapStart != null ? " and the deferred heatmap start" : string.Empty)}.");
            _heatmapStart = null;
            _heatmapAlive = null;
            ClearLoadState();
        }

        // The state a load of a new world must not inherit. The heatmap start is not touched: the game starts the heatmap
        // when the world scene loads, before OnPreLoad, so the one of the new world may already be waiting; a stale one is
        // dropped by its liveness check.
        private static void ClearLoadState()
        {
            if (Loads.Count > 0)
                Logger.Warning($"A new world loads; {Loads.Count} deferred load(s) of the previous one were dropped.");
            Loads.Clear();
            TimedOut.Clear();
            SaveSkipWarned.Clear();
            _loadComplete = false;
            foreach (var reg in Registrations.Values)
                reg.Bound = false;
            if (Registrations.Count > 0)
                StartPump();
        }

        internal static void ResetForTesting()
        {
            Registrations.Clear();
            Loads.Clear();
            InFlight.Clear();
            TimedOut.Clear();
            SaveSkipWarned.Clear();
            _heatmapStart = null;
            _heatmapAlive = null;
            _loadComplete = false;
            _startingHeatmap = false;
            _pumpRunning = false;
            _lifecycleHooked = true;
            TestEnvironment = new Environment { StartPump = () => { } };
        }
    }
}
