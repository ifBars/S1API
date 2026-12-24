#if IL2CPPMELON
using S1NPCs = Il2CppScheduleOne.NPCs;
#elif MONOMELON
using System.Reflection;
using HarmonyLib;
using S1NPCs = ScheduleOne.NPCs;
#endif

using System.Collections.Generic;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Plain-string first and last names for NPCs whose names S1API sets.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 replaced <c>BasicInfo.FirstName/LastName</c> with localized strings, copies them into the NPC's
    /// protected <c>FirstName/LastName</c> once in <c>ApplyNPCData</c>, and derives <c>HasLastName</c> from the
    /// localized reference. S1API keeps the names here, keyed by the native NPC's instance ID, and the patches in
    /// <c>NpcNamePatches</c> make every display-name path read them. A last name is present when it is not
    /// whitespace, which matches the pre-0.4.8 <c>FullName</c> rule.
    /// </remarks>
    internal static class NpcNames
    {
        private readonly struct Names
        {
            internal Names(string first, string last)
            {
                First = first;
                Last = last;
            }

            internal string First { get; }
            internal string Last { get; }
        }

        private static readonly Dictionary<int, Names> Overrides = new Dictionary<int, Names>();

#if MONOMELON
        private static readonly PropertyInfo FirstNameProperty = AccessTools.Property(typeof(S1NPCs.NPC), "FirstName");
        private static readonly PropertyInfo LastNameProperty = AccessTools.Property(typeof(S1NPCs.NPC), "LastName");
#endif

        internal static bool IsEmpty => Overrides.Count == 0;

        internal static void Set(S1NPCs.NPC npc, string? firstName, string? lastName)
        {
            if (npc == null)
                return;

            var current = TryGet(npc, out var first, out var last);
            var names = new Names(
                firstName ?? (current ? first : GetNativeFirstName(npc)),
                lastName ?? (current ? last : GetNativeLastName(npc)));
            Overrides[npc.GetInstanceID()] = names;
            WriteNative(npc, names.First, names.Last);
        }

        internal static bool TryGet(S1NPCs.NPC npc, out string firstName, out string lastName)
        {
            firstName = string.Empty;
            lastName = string.Empty;
            if (npc == null || Overrides.Count == 0 || !Overrides.TryGetValue(npc.GetInstanceID(), out var names))
                return false;

            firstName = names.First;
            lastName = names.Last;
            return true;
        }

        internal static string GetFirstName(S1NPCs.NPC npc) =>
            TryGet(npc, out var first, out _) ? first : GetNativeFirstName(npc);

        internal static string GetLastName(S1NPCs.NPC npc) =>
            TryGet(npc, out _, out var last) ? last : GetNativeLastName(npc);

        internal static bool HasLastName(string lastName) => !string.IsNullOrWhiteSpace(lastName);

        internal static string Join(string first, string last, string separator) =>
            HasLastName(last) ? first + separator + last : first;

        /// <summary>
        /// Returns the per-NPC folder name that S1API saves custom NPC data under.
        /// </summary>
        /// <remarks>
        /// Before game 0.4.8 this was the native <c>SaveFolderName</c>, which equalled <c>FullName</c>; 0.4.8 removed
        /// both. The same first-plus-last rule keeps existing saves loading. The ID is the fallback for an NPC with no
        /// name, so unnamed NPCs never share a folder.
        /// </remarks>
        internal static string GetSaveFolderName(S1NPCs.NPC npc)
        {
            if (npc == null)
                return "UnknownNPC";

            var name = Join(GetFirstName(npc), GetLastName(npc), " ").Trim();
            if (name.Length > 0)
                return name;
            return string.IsNullOrWhiteSpace(npc.ID) ? "UnknownNPC" : npc.ID.Trim();
        }

        /// <summary>Re-applies stored names after the game copies its localized names into the NPC.</summary>
        internal static void ReapplyNative(S1NPCs.NPC npc)
        {
            if (TryGet(npc, out var first, out var last))
                WriteNative(npc, first, last);
        }

        private static void WriteNative(S1NPCs.NPC npc, string first, string last)
        {
#if IL2CPPMELON
            npc.FirstName = first;
            npc.LastName = last;
#else
            FirstNameProperty.SetValue(npc, first, null);
            LastNameProperty.SetValue(npc, last, null);
#endif
        }

        private static string GetNativeFirstName(S1NPCs.NPC npc)
        {
            if (npc == null)
                return string.Empty;
#if IL2CPPMELON
            return npc.FirstName ?? string.Empty;
#else
            return FirstNameProperty.GetValue(npc, null) as string ?? string.Empty;
#endif
        }

        private static string GetNativeLastName(S1NPCs.NPC npc)
        {
            if (npc == null)
                return string.Empty;
#if IL2CPPMELON
            return npc.LastName ?? string.Empty;
#else
            return LastNameProperty.GetValue(npc, null) as string ?? string.Empty;
#endif
        }
    }
}
