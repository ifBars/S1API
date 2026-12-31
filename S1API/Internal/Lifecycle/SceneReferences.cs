using System;
using System.Collections.Generic;
using UnityEngine.Events;
#if IL2CPPMELON
using Il2CppInterop.Runtime;
#endif

namespace S1API.Internal.Lifecycle
{
    /// <summary>
    /// INTERNAL: Lets listeners drop the scene objects they captured when the scene unloads.
    /// </summary>
    /// <remarks>
    /// On IL2CPP, Il2CppInterop never frees a delegate that was converted for the game, not even after it is removed
    /// from its event. Whatever the delegate still captures then keeps the whole unloaded scene in memory.
    /// </remarks>
    internal static class SceneReferences
    {
        private static List<(Action Release, UnityEngine.Object? Owner)> _releases =
            new List<(Action Release, UnityEngine.Object? Owner)>();

        /// <summary>
        /// Runs <paramref name="release"/> once, after the current scene has unloaded. With an
        /// <paramref name="owner"/>, it waits for the first unload that destroyed the owner.
        /// </summary>
        internal static void ReleaseOnUnload(Action release, UnityEngine.Object? owner = null) =>
            _releases.Add((release, owner));

        /// <summary>
        /// Stands in for a listener of a scene object's event. After the scene unloaded it does nothing and no longer
        /// holds the listener.
        /// </summary>
        internal static Action Relay(Action listener, UnityEngine.Object? owner = null)
        {
            var held = Hold(listener, owner);
            return () => held.Listener?.Invoke();
        }

        /// <inheritdoc cref="Relay(Action, UnityEngine.Object)"/>
        internal static Action<T> Relay<T>(Action<T> listener, UnityEngine.Object? owner = null)
        {
            var held = Hold(listener, owner);
            return value => held.Listener?.Invoke(value);
        }

        /// <inheritdoc cref="Relay(Action, UnityEngine.Object)"/>
        internal static Action<T1, T2> Relay<T1, T2>(Action<T1, T2> listener)
        {
            var held = Hold(listener, null);
            return (first, second) => held.Listener?.Invoke(first, second);
        }

        private sealed class Held<T> where T : Delegate
        {
            internal T? Listener;
        }

        // Only the stand-in holds the listener. A listener that is removed early on Mono can then be collected right
        // away, instead of waiting here for the unload.
        private static Held<T> Hold<T>(T listener, UnityEngine.Object? owner) where T : Delegate
        {
            var held = new Held<T> { Listener = listener };
            var waiting = new WeakReference<Held<T>>(held);
            ReleaseOnUnload(() =>
            {
                if (waiting.TryGetTarget(out var target))
                    target.Listener = null;
            }, owner);
            return held;
        }

#if IL2CPPMELON
        private static readonly Dictionary<Delegate, Il2CppSystem.Delegate> GameListeners =
            new Dictionary<Delegate, Il2CppSystem.Delegate>();

        /// <summary>
        /// The game's delegate for a listener of a plain game event. It is the same one until the scene unloads,
        /// because an event only removes the exact delegate it was given.
        /// </summary>
        internal static Il2CppSystem.Action? GameListener(Action listener) =>
            GameListener<Il2CppSystem.Action>(listener, () => Relay(listener));

        /// <inheritdoc cref="GameListener(Action)"/>
        internal static Il2CppSystem.Action<T>? GameListener<T>(Action<T> listener) =>
            GameListener<Il2CppSystem.Action<T>>(listener, () => Relay(listener));

        private static TNative? GameListener<TNative>(Delegate listener, Func<Delegate> relay)
            where TNative : Il2CppSystem.Delegate
        {
            if (listener == null)
                return null;

            if (!GameListeners.TryGetValue(listener, out var native))
            {
                native = DelegateSupport.ConvertDelegate<TNative>(relay())!;
                GameListeners.Add(listener, native);
                ReleaseOnUnload(() => GameListeners.Remove(listener));
            }

            return (TNative)native;
        }
#else
        /// <summary>Mono hands the listener to the game as it is.</summary>
        internal static Action GameListener(Action listener) => listener;

        /// <inheritdoc cref="GameListener(Action)"/>
        internal static Action<T> GameListener<T>(Action<T> listener) => listener;
#endif

        /// <summary>The same stand-in as the delegate type Unity events take.</summary>
        internal static UnityAction UnityRelay(Action listener)
        {
#if IL2CPPMELON
            return Relay(listener);
#else
            return new UnityAction(Relay(listener));
#endif
        }

        /// <inheritdoc cref="UnityRelay(Action)"/>
        internal static UnityAction<T> UnityRelay<T>(Action<T> listener)
        {
#if IL2CPPMELON
            return Relay(listener);
#else
            return new UnityAction<T>(Relay(listener));
#endif
        }

        internal static void ReleaseAll()
        {
            var releases = _releases;
            _releases = new List<(Action Release, UnityEngine.Object? Owner)>();
            foreach (var (release, owner) in releases)
            {
                if (!(owner is null) && IsAlive(owner))
                    _releases.Add((release, owner));
                else
                    release();
            }
        }

        // The Unity null check stays in a method of its own so tests can release without an engine.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsAlive(UnityEngine.Object owner) => owner != null;
    }
}
