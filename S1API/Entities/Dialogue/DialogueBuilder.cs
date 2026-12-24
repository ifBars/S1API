using System;
using System.Collections.Generic;

namespace S1API.Entities.Dialogue
{
    /// <summary>
    /// Builder for composing an NPC-specific dialogue database without requiring asset bundles.
    /// Public surface only accepts strings and arrays; no game types exposed.
    /// </summary>
    /// <remarks>
    /// Since game 0.4.8 there are no dialogue databases or modules. Entries are applied as dialogue keys through
    /// <see cref="NPCDialogue.SetDialogueLines"/>: a generic entry uses its key as given, and a module entry uses
    /// <c>Module/key</c> with the game's key prefix (<c>Greetings</c> becomes <c>Greeting/</c>, <c>Reactions</c>
    /// becomes <c>Reaction/</c>, other module names are used as given, and <c>Generic</c> adds no prefix).
    /// Every line becomes a random variant of its key.
    /// </remarks>
    public sealed class DialogueDatabaseBuilder
    {
        private readonly List<KeyValuePair<string, string[]>> _entries = new List<KeyValuePair<string, string[]>>();

        /// <summary>
        /// Adds a generic entry (available under the Generic module).
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 the entry is stored under the bare dialogue key <paramref name="key"/>, and every line
        /// is a random variant of it. Before 0.4.8 single-line uses showed only the first line. Game keys were
        /// renamed in 0.4.8 (for example <c>supplier_unlocked</c> is now <c>Supplier/unlocked</c>), and placeholders
        /// changed from <c>&lt;NAME&gt;</c> style to <c>{Name}</c> style, so overriding a native line needs the new key.
        /// </remarks>
        /// <param name="key">The dialogue key.</param>
        /// <param name="lines">The lines for the key. Each line is a random variant.</param>
        /// <returns>This builder.</returns>
        [Obsolete("Dialogue databases were removed in game 0.4.8. Use NPCDialogue.SetDialogueLines(key, variants) instead.", false)]
        public DialogueDatabaseBuilder WithGeneric(string key, params string[] lines)
        {
            if (!string.IsNullOrEmpty(key) && lines != null)
                _entries.Add(new KeyValuePair<string, string[]>(key, lines));
            return this;
        }

        /// <summary>
        /// Adds an entry to a named module (e.g., "Reactions", "SmallTalk").
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 the entry is stored under the dialogue key <c>Module/key</c>: <c>Greetings</c> maps to the
        /// game's <c>Greeting/</c> prefix, <c>Reactions</c> to <c>Reaction/</c>, <c>Generic</c> to no prefix, and any
        /// other module name is used as given. Every line is a random variant of the key; before 0.4.8 single-line
        /// uses showed only the first line.
        /// </remarks>
        /// <param name="moduleName">The module name, which becomes the key prefix.</param>
        /// <param name="key">The dialogue key inside the module.</param>
        /// <param name="lines">The lines for the key. Each line is a random variant.</param>
        /// <returns>This builder.</returns>
        [Obsolete("Dialogue modules were removed in game 0.4.8. Use NPCDialogue.SetDialogueLines(\"Module/key\", variants) instead.", false)]
        public DialogueDatabaseBuilder WithModuleEntry(string moduleName, string key, params string[] lines)
        {
            if (string.IsNullOrEmpty(moduleName) || string.IsNullOrEmpty(key) || lines == null)
                return this;
            _entries.Add(new KeyValuePair<string, string[]>(ToDialogueKey(moduleName, key), lines));
            return this;
        }

        /// <summary>
        /// INTERNAL: The entries in the order they were added, as dialogue key and lines.
        /// </summary>
        internal IReadOnlyList<KeyValuePair<string, string[]>> BuildInternal() => _entries;

        /// <summary>
        /// INTERNAL: Maps a legacy module name and key to a game 0.4.8 dialogue key.
        /// </summary>
        internal static string ToDialogueKey(string moduleName, string key)
        {
            string prefix = moduleName.Trim();
            if (string.Equals(prefix, "Generic", StringComparison.OrdinalIgnoreCase))
                return key;
            if (string.Equals(prefix, "Greetings", StringComparison.OrdinalIgnoreCase))
                prefix = "Greeting";
            else if (string.Equals(prefix, "Reactions", StringComparison.OrdinalIgnoreCase))
                prefix = "Reaction";
            return prefix + "/" + key;
        }
    }
}
