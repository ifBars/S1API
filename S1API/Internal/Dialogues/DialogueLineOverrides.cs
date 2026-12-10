#if IL2CPPMELON
using S1Dialogue = Il2CppScheduleOne.Dialogue;
using NativeLineList = Il2CppSystem.Collections.Generic.List<string>;
#elif MONOMELON
using HarmonyLib;
using S1Dialogue = ScheduleOne.Dialogue;
using NativeLineList = System.Collections.Generic.List<string>;
#endif

using System;
using System.Collections.Generic;
using S1API.Logging;

namespace S1API.Internal.Dialogues
{
    /// <summary>
    /// INTERNAL: Dialogue lines that S1API injects into an NPC's native runtime dialogue collection.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Since game 0.4.8 an NPC's lines live in <c>DialogueHandler._runtimeDialogueCollection._dialogueLines</c>, a map
    /// from a lowercased key to its random variants. <c>DialogueHandler.Initialize</c> rebuilds that collection from the
    /// NPC's string tables every time the NPC is initialized, so the lines are kept here per handler and written again
    /// by the <c>Initialize</c> postfix in <c>S1API.Internal.Patches.DialogueHandlerPatches</c>.
    /// </para>
    /// <para>
    /// Lines are written into the handler's own collection only. The shared <c>DialogueManager.FallbackDialogue</c>
    /// is never touched, so one NPC's lines can't leak to another. A key that replaces native variants remembers them
    /// for that collection, and removing the key restores them. All access happens on the Unity main thread.
    /// </para>
    /// </remarks>
    internal static class DialogueLineOverrides
    {
        private static readonly Log Logger = new Log("DialogueLineOverrides");

        private sealed class HandlerLines
        {
            internal HandlerLines(S1Dialogue.DialogueHandler handler) => Handler = handler;

            internal readonly S1Dialogue.DialogueHandler Handler;

            /// <summary>Lowercased key to the variants S1API owns.</summary>
            internal readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>(StringComparer.Ordinal);

            /// <summary>Native variants a key replaced in <see cref="AppliedTo"/>; null when the key was absent.</summary>
            internal readonly Dictionary<string, string[]?> Replaced = new Dictionary<string, string[]?>(StringComparer.Ordinal);

            /// <summary>Identity of the native collection the lines were last written into.</summary>
            internal object? AppliedTo;
        }

        private static readonly Dictionary<int, HandlerLines> ByHandler = new Dictionary<int, HandlerLines>();
        private static bool _accessFailureLogged;

#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Dialogue.DialogueHandler, S1Dialogue.RuntimeDialogueCollection>? CollectionRef =
            TryFieldRef<S1Dialogue.DialogueHandler, S1Dialogue.RuntimeDialogueCollection>("_runtimeDialogueCollection");
        private static readonly AccessTools.FieldRef<S1Dialogue.RuntimeDialogueCollection, Dictionary<string, List<string>>>? LinesRef =
            TryFieldRef<S1Dialogue.RuntimeDialogueCollection, Dictionary<string, List<string>>>("_dialogueLines");

        private static AccessTools.FieldRef<TObject, TField>? TryFieldRef<TObject, TField>(string fieldName)
        {
            try
            {
                return AccessTools.FieldRefAccess<TObject, TField>(fieldName);
            }
            catch (Exception ex)
            {
                Logger.Error($"Native dialogue field '{typeof(TObject).Name}.{fieldName}' is unavailable; S1API dialogue lines are disabled: {ex.Message}");
                return null;
            }
        }
#endif

        /// <summary>True when no handler has S1API lines, so the <c>Initialize</c> postfix can return immediately.</summary>
        internal static bool IsEmpty => ByHandler.Count == 0;

        /// <summary>
        /// Normalizes a dialogue key the way the native collection does: every native lookup lowercases the key.
        /// </summary>
        internal static string NormalizeKey(string key) =>
            key.ToLower();

        /// <summary>
        /// Drops null and whitespace-only variants, which the native table loader also skips.
        /// </summary>
        internal static string[] CleanVariants(string[]? variants)
        {
            if (variants == null || variants.Length == 0)
                return Array.Empty<string>();

            var cleaned = new List<string>(variants.Length);
            for (int i = 0; i < variants.Length; i++)
            {
                string? variant = variants[i];
                if (!string.IsNullOrWhiteSpace(variant))
                    cleaned.Add(variant!);
            }
            return cleaned.ToArray();
        }

        /// <summary>
        /// Stores <paramref name="variants"/> for <paramref name="key"/> on <paramref name="handler"/> and writes them
        /// into its native collection when it is initialized. An empty array removes the key's S1API lines.
        /// </summary>
        internal static void Set(S1Dialogue.DialogueHandler handler, string key, string[] variants)
        {
            if (handler == null || string.IsNullOrEmpty(key))
                return;

            string normalized = NormalizeKey(key);
            if (variants.Length == 0)
            {
                Remove(handler, normalized);
                return;
            }

            HandlerLines entry = GetOrAdd(handler);
            entry.Lines[normalized] = variants;
            ApplyKey(entry, normalized);
        }

        /// <summary>
        /// Returns a random S1API-held variant for <paramref name="key"/>, ignoring native lines. Used when the
        /// handler's native collection does not exist yet.
        /// </summary>
        internal static bool TryGetLocalLine(S1Dialogue.DialogueHandler handler, string key, out string line)
        {
            line = string.Empty;
            if (handler == null || string.IsNullOrEmpty(key) || ByHandler.Count == 0)
                return false;
            if (!ByHandler.TryGetValue(handler.GetInstanceID(), out HandlerLines entry))
                return false;
            if (!entry.Lines.TryGetValue(NormalizeKey(key), out string[] variants) || variants.Length == 0)
                return false;

            line = variants[UnityEngine.Random.Range(0, variants.Length)];
            return true;
        }

        /// <summary>
        /// True when the handler has a native runtime dialogue collection, which exists once
        /// <c>DialogueHandler.Initialize</c> has run.
        /// </summary>
        internal static bool HasCollection(S1Dialogue.DialogueHandler handler) =>
            handler != null && GetCollection(handler) != null;

        /// <summary>
        /// Writes every S1API line for <paramref name="handler"/> into its freshly built native collection.
        /// </summary>
        internal static void Reapply(S1Dialogue.DialogueHandler handler)
        {
            if (handler == null || ByHandler.Count == 0)
                return;
            if (!ByHandler.TryGetValue(handler.GetInstanceID(), out HandlerLines entry) || entry.Lines.Count == 0)
                return;

            // A new collection holds only native lines, so the replaced variants of the old one no longer apply.
            entry.Replaced.Clear();
            entry.AppliedTo = null;
            foreach (string key in entry.Lines.Keys)
                ApplyKey(entry, key);
        }

        private static void Remove(S1Dialogue.DialogueHandler handler, string normalizedKey)
        {
            if (!ByHandler.TryGetValue(handler.GetInstanceID(), out HandlerLines entry))
                return;
            if (!entry.Lines.Remove(normalizedKey))
                return;

            if (entry.Replaced.TryGetValue(normalizedKey, out string[]? original))
            {
                entry.Replaced.Remove(normalizedKey);
                S1Dialogue.RuntimeDialogueCollection? collection = GetCollection(handler);
                if (collection != null && Equals(entry.AppliedTo, CollectionIdentity(collection)))
                    RestoreNative(collection, normalizedKey, original);
            }

            if (entry.Lines.Count == 0)
                ByHandler.Remove(handler.GetInstanceID());
        }

        private static HandlerLines GetOrAdd(S1Dialogue.DialogueHandler handler)
        {
            int id = handler.GetInstanceID();
            if (ByHandler.TryGetValue(id, out HandlerLines entry))
                return entry;

            PruneDestroyedHandlers();
            entry = new HandlerLines(handler);
            ByHandler[id] = entry;
            return entry;
        }

        private static void PruneDestroyedHandlers()
        {
            List<int>? destroyed = null;
            foreach (KeyValuePair<int, HandlerLines> pair in ByHandler)
            {
                if (pair.Value.Handler == null)
                    (destroyed ??= new List<int>()).Add(pair.Key);
            }

            if (destroyed == null)
                return;
            for (int i = 0; i < destroyed.Count; i++)
                ByHandler.Remove(destroyed[i]);
        }

        private static void ApplyKey(HandlerLines entry, string normalizedKey)
        {
            S1Dialogue.RuntimeDialogueCollection? collection = GetCollection(entry.Handler);
            if (collection == null)
                return; // Not initialized yet; the Initialize postfix writes the lines.

            object identity = CollectionIdentity(collection);
            if (!Equals(entry.AppliedTo, identity))
            {
                entry.Replaced.Clear();
                entry.AppliedTo = identity;
            }

            try
            {
                var lines = GetLines(collection);
                if (lines == null)
                    return;

                if (!entry.Replaced.ContainsKey(normalizedKey))
                    entry.Replaced[normalizedKey] = ReadNative(lines, normalizedKey);

                lines[normalizedKey] = ToNativeList(entry.Lines[normalizedKey]);
            }
            catch (Exception ex)
            {
                LogAccessFailure(ex);
            }
        }

        private static void RestoreNative(S1Dialogue.RuntimeDialogueCollection collection, string normalizedKey, string[]? original)
        {
            try
            {
                var lines = GetLines(collection);
                if (lines == null)
                    return;
                if (original == null)
                    lines.Remove(normalizedKey);
                else
                    lines[normalizedKey] = ToNativeList(original);
            }
            catch (Exception ex)
            {
                LogAccessFailure(ex);
            }
        }

        private static void LogAccessFailure(Exception ex)
        {
            if (_accessFailureLogged)
                return;
            _accessFailureLogged = true;
            Logger.Error($"Failed to write S1API dialogue lines into the native dialogue collection: {ex}");
        }

        private static NativeLineList ToNativeList(string[] variants)
        {
            var list = new NativeLineList();
            for (int i = 0; i < variants.Length; i++)
                list.Add(variants[i]);
            return list;
        }

#if IL2CPPMELON
        private static S1Dialogue.RuntimeDialogueCollection? GetCollection(S1Dialogue.DialogueHandler handler) =>
            handler._runtimeDialogueCollection;

        private static Il2CppSystem.Collections.Generic.Dictionary<string, NativeLineList>? GetLines(S1Dialogue.RuntimeDialogueCollection collection) =>
            collection._dialogueLines;

        // IL2CPP wrappers are not unique per native object; the native pointer is.
        private static object CollectionIdentity(S1Dialogue.RuntimeDialogueCollection collection) =>
            collection.Pointer;

        private static string[]? ReadNative(Il2CppSystem.Collections.Generic.Dictionary<string, NativeLineList> lines, string key)
        {
            if (!lines.ContainsKey(key))
                return null;
            return ToArray(lines[key]);
        }
#else
        private static S1Dialogue.RuntimeDialogueCollection? GetCollection(S1Dialogue.DialogueHandler handler) =>
            CollectionRef == null ? null : CollectionRef(handler);

        private static Dictionary<string, NativeLineList>? GetLines(S1Dialogue.RuntimeDialogueCollection collection) =>
            LinesRef == null ? null : LinesRef(collection);

        private static object CollectionIdentity(S1Dialogue.RuntimeDialogueCollection collection) =>
            collection;

        private static string[]? ReadNative(Dictionary<string, NativeLineList> lines, string key) =>
            lines.TryGetValue(key, out NativeLineList list) ? ToArray(list) : null;
#endif

        private static string[] ToArray(NativeLineList? list)
        {
            if (list == null)
                return Array.Empty<string>();
            var result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                result[i] = list[i];
            return result;
        }
    }
}
