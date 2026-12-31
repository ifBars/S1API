using System.Collections;
using MelonLoader;

namespace S1API.Internal.Lifecycle
{
    /// <summary>
    /// INTERNAL: Starts coroutines that use scene objects, and lets go of their routine once it finished or was stopped.
    /// </summary>
    /// <remarks>
    /// On IL2CPP, MelonLoader's native wrapper around a coroutine is never freed. Its routine would stay in memory with
    /// every scene object it used, and so would the whole unloaded scene.
    /// </remarks>
    internal static class SceneCoroutines
    {
        /// <summary>Starts a routine. The result is for <see cref="Stop"/>.</summary>
        internal static object Start(IEnumerator routine)
        {
            var started = new Routine(routine);
            started.Handle = MelonCoroutines.Start(started);
            return started;
        }

        internal static void Stop(object started)
        {
            var routine = (Routine)started;
            try
            {
                if (routine.Handle != null)
                    MelonCoroutines.Stop(routine.Handle);
            }
            finally
            {
                routine.Release();
            }
        }

        internal sealed class Routine : IEnumerator
        {
            private IEnumerator? _inner;
            private Routine? _nested;

            internal Routine(IEnumerator inner) => _inner = inner;

            internal object? Handle { get; set; }

            // MelonLoader wraps a yielded routine in the same way, so it gets the same treatment.
            public object? Current
            {
                get
                {
                    if (!(_inner?.Current is IEnumerator nested))
                        return _inner?.Current;

                    if (_nested == null || _nested._inner != nested)
                        _nested = new Routine(nested);
                    return _nested;
                }
            }

            public bool MoveNext()
            {
                bool running = false;
                try
                {
                    running = _inner != null && _inner.MoveNext();
                }
                finally
                {
                    if (!running)
                        Release();
                }

                return running;
            }

            public void Reset() => _inner?.Reset();

            internal void Release()
            {
                _nested?.Release();
                _nested = null;
                _inner = null;
                Handle = null;
            }
        }
    }
}
