using System;
using S1API.Internal.Lifecycle;

namespace S1API.Lifecycle
{
    public static partial class GameLifecycle
    {
        /// <summary>
        /// Registers a check that can block a save. Before every save that the game would run, S1API calls
        /// <paramref name="getBlockReason"/>; when it returns a non-empty text, the save does not run, a warning with
        /// owner and reason is logged and <see cref="OnSaveBlocked"/> fires. Return <c>null</c> to allow the save.
        /// </summary>
        /// <param name="owner">Name shown in the log and passed to <see cref="OnSaveBlocked"/>, usually the mod name.</param>
        /// <param name="getBlockReason">Returns why the save must not run, or <c>null</c>.</param>
        /// <returns>A handle that removes the veto when disposed.</returns>
        /// <remarks>
        /// Covers <c>SaveManager.Save()</c> and <c>SaveManager.Save(string)</c>, which write the world save, and the
        /// modded data S1API adds to it (saveables, quests, custom products). Saves the game ignores anyway (not the
        /// server, no game loaded, a save already running, the tutorial) are not asked, so neither the veto nor
        /// <see cref="OnSaveBlocked"/> sees them. Other writes are not gated, for example a client's player data
        /// (<c>Player.RequestSavePlayer</c>) and files that other mods write themselves. A veto that throws is
        /// logged once per loaded game and skipped. No notice is shown to the player; use
        /// <see cref="OnSaveBlocked"/>.
        /// </remarks>
        /// <example>
        /// <code>
        /// var veto = GameLifecycle.AddSaveVeto("MyMod", () => _worldBroken ? "the world change failed" : null);
        /// </code>
        /// </example>
        public static IDisposable AddSaveVeto(string owner, Func<string?> getBlockReason) =>
            SaveLoadGates.AddSaveVeto(owner, getBlockReason);

        /// <summary>
        /// Fired when a save veto blocks a save. The arguments carry the owner and the reason.
        /// </summary>
        public static event Action<SaveBlockedEventArgs>? OnSaveBlocked
        {
            add => SaveLoadGates.SaveBlocked += value;
            remove => SaveLoadGates.SaveBlocked -= value;
        }

        /// <summary>
        /// Registers a gate that the game start waits for. While <paramref name="ready"/> returns false,
        /// <c>LoadManager.StartGame</c> and <c>LoadManager.LoadAsClient</c> are deferred and started again with the
        /// same arguments once every gate is open. The loading screen shows while a load waits.
        /// </summary>
        /// <param name="owner">Name shown in the log, usually the mod name.</param>
        /// <param name="ready">Returns true once the mod is ready for the load. Checked every frame while a load waits.</param>
        /// <param name="timeoutSeconds">After this many seconds of waiting the gate is logged as an error and the load continues without it. Must be finite and greater than zero.</param>
        /// <returns>A handle that removes the gate when disposed. A deferred load continues if this was the last closed gate.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeoutSeconds"/> is NaN, infinite or not greater than zero.</exception>
        /// <remarks>
        /// A gate that throws is logged once per loaded game and treated as open. Patches of other mods on these two
        /// methods also run for the deferred call; they can check <c>__runOriginal</c> to see whether the load really
        /// starts. When the resume finds that another load started, a game is loaded, the main menu was left, the player
        /// joined someone else's lobby (a hosted load only), or the player left the lobby they were a client of, the
        /// deferred load is dropped and a warning is logged.
        /// </remarks>
        /// <example>
        /// <code>
        /// var gate = GameLifecycle.AddLoadGate("MyMod", () => !_captureRunning, 60f);
        /// </code>
        /// </example>
        public static IDisposable AddLoadGate(string owner, Func<bool> ready, float timeoutSeconds = 30f) =>
            SaveLoadGates.AddLoadGate(owner, ready, timeoutSeconds);
    }
}
