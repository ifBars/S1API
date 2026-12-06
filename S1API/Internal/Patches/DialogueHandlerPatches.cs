#if IL2CPPMELON
using S1Dialogue = Il2CppScheduleOne.Dialogue;
#elif MONOMELON
using S1Dialogue = ScheduleOne.Dialogue;
#endif

using System;
using HarmonyLib;
using S1API.Internal.Dialogues;
using S1API.Logging;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Re-applies S1API dialogue lines after the game rebuilds an NPC's dialogue collection.
    /// </summary>
    /// <remarks>
    /// <c>DialogueHandler.Initialize(NPCData)</c> replaces the handler's runtime dialogue collection on every NPC
    /// initialization (native <c>Awake</c> and pooled re-initialization), which drops injected lines.
    /// </remarks>
    [HarmonyPatch(typeof(S1Dialogue.DialogueHandler), nameof(S1Dialogue.DialogueHandler.Initialize))]
    internal static class DialogueHandlerPatches
    {
        private static readonly Log Logger = new Log("DialogueHandlerPatches");

        [HarmonyPostfix]
        private static void InitializePostfix(S1Dialogue.DialogueHandler __instance)
        {
            if (DialogueLineOverrides.IsEmpty)
                return;
            try
            {
                DialogueLineOverrides.Reapply(__instance);
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to re-apply S1API dialogue lines after DialogueHandler.Initialize: {ex}");
            }
        }
    }
}
