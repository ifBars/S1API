#if (IL2CPPMELON)
using S1NPCs = Il2CppScheduleOne.NPCs;
#elif (MONOMELON)
using S1NPCs = ScheduleOne.NPCs;
#endif

using System;
using HarmonyLib;
using S1API.Entities;
using S1API.Internal.Entities;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Raises <see cref="NPC.OnInitializing"/> before the game initializes an NPC.
    /// </summary>
    [HarmonyPatch]
    internal static class NpcInitializePatches
    {
        /// <summary>
        /// Raises the event before the game applies the NPC data, then writes a changed mugshot back into the data.
        /// Does nothing while no handler is subscribed.
        /// </summary>
        [HarmonyPatch(typeof(S1NPCs.NPC), nameof(S1NPCs.NPC.InitializeNPC))]
        [HarmonyPrefix]
        private static void InitializeNpcPrefix(S1NPCs.Framework.NPCData data)
        {
            if (!NPC.HasInitializingHandlers)
                return;
            try
            {
                if (data == null)
                {
                    EntityEventInvoker.Warn("InitializeNPC without data; OnInitializing not raised.");
                    return;
                }
                var appearance = data.Appearance;
                var args = new NpcInitializingArgs(data.BasicInfo.ID, appearance?.Mugshot);
                var before = args.Mugshot;
                NPC.RaiseInitializing(args);
                if (args.Mugshot == before)
                    return;
                if (appearance == null)
                {
                    EntityEventInvoker.Warn($"{args.Id} has no appearance data; the replaced mugshot is not applied.");
                    return;
                }
                appearance.Mugshot = args.Mugshot;
                if (EntityEventInvoker.DebugEnabled)
                    EntityEventInvoker.Debug($"{args.Id} mugshot replaced.");
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnInitializing failed; the NPC initializes as vanilla: {ex}");
            }
        }
    }
}
