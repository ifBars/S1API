#if IL2CPPMELON
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI;
#elif MONOMELON
using ScheduleOne.DevUtilities;
using ScheduleOne.UI;
#endif

using System.Runtime.CompilerServices;
using S1API.Internal.Dialogues;
using S1API.Internal.Patches;

namespace S1API.Dialogues
{
    /// <summary>
    /// Reads and drives the open dialogue from code.
    /// </summary>
    public static class DialogueFlow
    {
        /// <summary>
        /// Whether the dialogue canvas currently shows a conversation.
        /// </summary>
        public static bool IsOpen => CanvasOpen();

        /// <summary>
        /// Presses continue for the open dialogue, the same as the player pressing the continue key.
        /// </summary>
        /// <remarks>
        /// The dialogue state is checked when this is called, and the press is applied on the next dialogue canvas
        /// update: it skips the text rollout or answers the continue prompt, as the player's key would. A continue
        /// hold (<see cref="global::S1API.Entities.NPCDialogue.HoldContinue"/>) applies at the continue prompt, not to
        /// skipping the rollout; a queued press that a hold blocks is dropped, not kept for later. The dialogue
        /// canvas is local UI, so this affects only the local player's dialogue and is safe to poll.
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> when the press was queued because a dialogue is open and its text is rolling out or
        /// its continue prompt is showing. <see langword="false"/> when no dialogue is open, or when the open dialogue
        /// is showing choices or otherwise not waiting for continue.
        /// </returns>
        public static bool TryContinue()
        {
            if (!AcceptsContinue())
                return false;
            DialogueHolds.PendingContinue = true;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CanvasOpen() =>
            Singleton<DialogueCanvas>.InstanceExists && Singleton<DialogueCanvas>.Instance.IsOpen;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AcceptsContinue() =>
            CanvasOpen() && DialogueFlowPatches.AcceptsContinue(Singleton<DialogueCanvas>.Instance);
    }
}
