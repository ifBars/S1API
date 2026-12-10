#if IL2CPPMELON
using S1Dialogue = Il2CppScheduleOne.Dialogue;
using S1UI = Il2CppScheduleOne.UI;
#elif MONOMELON
using HarmonyLib;
using S1Dialogue = ScheduleOne.Dialogue;
using S1UI = ScheduleOne.UI;
#endif

using System;
using S1API.Logging;

namespace S1API.Internal.Dialogues
{
    /// <summary>
    /// INTERNAL: Shows raw worldspace text above an NPC for an exact duration.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 <c>DialogueHandler.ShowWorldspaceDialogue(string, float)</c> takes a dialogue key, and
    /// <c>ShowRawWorldspaceText(string, float)</c> ignores its duration (it clamps from the text length to 2-5 s).
    /// The handler's private <c>WorldspaceRend</c> renderer still honors an exact duration, so S1API calls it
    /// directly with the same conscious-NPC guard the native method uses. Worldspace text is local UI on both
    /// game versions; nothing here is networked.
    /// </remarks>
    internal static class WorldspaceText
    {
        private static readonly Log Logger = new Log("WorldspaceText");
        private static bool _fallbackLogged;

#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Dialogue.DialogueHandler, S1UI.WorldspaceDialogueRenderer>? RendererRef =
            TryRendererRef();

        private static AccessTools.FieldRef<S1Dialogue.DialogueHandler, S1UI.WorldspaceDialogueRenderer>? TryRendererRef()
        {
            try
            {
                return AccessTools.FieldRefAccess<S1Dialogue.DialogueHandler, S1UI.WorldspaceDialogueRenderer>("WorldspaceRend");
            }
            catch (Exception ex)
            {
                Logger.Warning($"DialogueHandler.WorldspaceRend is unavailable; worldspace text durations will be clamped by the game: {ex.Message}");
                return null;
            }
        }
#endif

        /// <summary>
        /// Shows <paramref name="text"/> above the handler's NPC for <paramref name="durationSeconds"/>. A duration
        /// of zero or less keeps the text until it is hidden or replaced, as in game 0.4.7.
        /// </summary>
        internal static void Show(S1Dialogue.DialogueHandler handler, string text, float durationSeconds)
        {
            if (handler == null || text == null)
                return;

            var npc = handler.NPC;
            if (npc != null && !npc.IsConscious)
                return;

            S1UI.WorldspaceDialogueRenderer? renderer = GetRenderer(handler);
            if (renderer != null)
            {
                renderer.ShowText(text, durationSeconds);
                return;
            }

            if (!_fallbackLogged)
            {
                _fallbackLogged = true;
                Logger.Warning("Worldspace renderer is unavailable; falling back to ShowRawWorldspaceText, which clamps the duration to 2-5 seconds.");
            }
            handler.ShowRawWorldspaceText(text, durationSeconds);
        }

        private static S1UI.WorldspaceDialogueRenderer? GetRenderer(S1Dialogue.DialogueHandler handler)
        {
#if IL2CPPMELON
            return handler.WorldspaceRend;
#else
            return RendererRef == null ? null : RendererRef(handler);
#endif
        }
    }
}
