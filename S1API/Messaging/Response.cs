#if (IL2CPPMELON)
using Il2CppInterop.Runtime;
using S1Messaging = Il2CppScheduleOne.Messaging;
using NativeAction = Il2CppSystem.Action;
#elif MONOMELON
using S1Messaging = ScheduleOne.Messaging;
using NativeAction = System.Action;
#endif
using System;

namespace S1API.Messaging
{
    /// <summary>
    /// Represents a message response displayed for the player.
    /// </summary>
    /// <remarks>
    /// Since game 0.4.8 a native response can't be changed after it is created, so this object keeps its text,
    /// label and callback itself and creates the native response when it is shown. Changing <see cref="Text"/> or
    /// <see cref="Label"/> after a response is shown affects the next time it is shown, not the button already on
    /// screen. <see cref="OnTriggered"/> can be changed at any time.
    /// </remarks>
    public class Response
    {
        private string _text = null!;
        private string _label = null!;
        private Action? _onTriggered;

        private S1Messaging.Response? _native;
        private string? _nativeText;
        private string? _nativeLabel;

        /// <summary>
        /// Creates a new response for displaying in-game.
        /// </summary>
        public Response()
        {
        }

        /// <summary>
        /// INTERNAL: Wraps a response that the game created or loaded, with its resolved display text.
        /// </summary>
        /// <param name="response">The native response.</param>
        /// <param name="text">The native response's text, resolved for its conversation.</param>
        internal Response(S1Messaging.Response response, string text)
        {
            _native = response;
            _label = response.Label;
            _text = text;
            _nativeLabel = _label;
            _nativeText = _text ?? string.Empty;
            Hook(response);
        }

        /// <summary>
        /// INTERNAL: The native response to show. It is created from the current text and label, and created again
        /// when either changed since the last one.
        /// </summary>
        internal S1Messaging.Response S1Response
        {
            get
            {
                string text = _text ?? string.Empty;
                if (_native != null
                    && string.Equals(text, _nativeText, StringComparison.Ordinal)
                    && string.Equals(_label, _nativeLabel, StringComparison.Ordinal))
                {
                    return _native;
                }

                var resolvableText = new S1Messaging.ResolvableText(S1Messaging.Arg.Literal.Create(text));
                var native = new S1Messaging.Response(resolvableText, _label);
                Hook(native);

                _native = native;
                _nativeText = text;
                _nativeLabel = _label;
                return native;
            }
        }

        /// <summary>
        /// A callback for when the response is triggered.
        /// </summary>
        /// <remarks>
        /// The callback runs on the client that showed the response, as before game 0.4.8.
        /// </remarks>
        public Action? OnTriggered
        {
            get => _onTriggered;
            set => _onTriggered = value;
        }

        /// <summary>
        /// The unique identifier for this response.
        /// </summary>
        public string Label
        {
            get => _label;
            set => _label = value;
        }

        /// <summary>
        /// The text displayed in-game for the player.
        /// </summary>
        public string Text
        {
            get => _text;
            set => _text = value;
        }

        // Each native response gets one dispatcher that reads OnTriggered when chosen, so the callback can change
        // after the response was created; the native event offers no way to clear earlier subscribers.
        private void Hook(S1Messaging.Response native)
        {
#if IL2CPPMELON
            native.add_OnResponseChosen(DelegateSupport.ConvertDelegate<NativeAction>(global::S1API.Internal.Lifecycle.SceneReferences.Relay(Dispatch)));
            // Its listener stops at the unload, so a response a mod keeps is created again for the next save.
            global::S1API.Internal.Lifecycle.SceneReferences.ReleaseOnUnload(() => _native = null);
#else
            native.OnResponseChosen += Dispatch;
#endif
        }

        private void Dispatch() =>
            _onTriggered?.Invoke();
    }
}
