using System;
using UnityEngine.Events;

#if  IL2CPPMELON
using Il2CppScheduleOne.Dialogue;
#elif MONOMELON
using ScheduleOne.Dialogue;
#endif

namespace S1API.Dialogues
{
    /// <summary>
    /// A static utility class that listens for and responds to specific dialogue choices in the game's dialogue system.
    /// </summary>
    public static class DialogueChoiceListener
    {
        /// <summary>
        /// Counts scene resets, so callbacks registered before one never run after it.
        /// </summary>
        private static int _generation;

        /// <summary>
        /// Resets static state so the listener works correctly across save loads.
        /// </summary>
        internal static void ResetState() => _generation++;

        /// Registers a specific dialogue choice with a callback to be invoked when the choice is selected.
        /// <param name="handlerRef">The reference to the DialogueHandler that manages dialogue choices.</param>
        /// <param name="label">The label identifying the specific dialogue choice to be registered.</param>
        /// <param name="action">The callback action to execute when the dialogue choice is selected.</param>
        public static void Register(DialogueHandler handlerRef, string label, Action action)
        {
            if (handlerRef == null)
                return;

            Action<string> listener = CreateListener(label, action);
            handlerRef.onDialogueChoiceChosen.AddListener((UnityAction<string>)delegate (string choice)
            {
                listener(choice);
            });
        }

        /// <summary>
        /// INTERNAL: Builds a listener that runs only its own callback, and only for its own label.
        /// </summary>
        internal static Action<string> CreateListener(string label, Action action)
        {
            int generation = _generation;
            return choice =>
            {
                if (generation == _generation && choice == label)
                    action?.Invoke();
            };
        }
    }
}
