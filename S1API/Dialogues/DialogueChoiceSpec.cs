using System;

namespace S1API.Dialogues
{
    /// <summary>
    /// Describes a dialogue choice that S1API adds to a vanilla NPC menu each time the menu is built.
    /// </summary>
    /// <remarks>
    /// Register a spec with <see cref="DialogueChoices.Add"/>. <see cref="Label"/> is read once, when the spec is
    /// added. <see cref="Text"/>, the insert position, <see cref="IsShown"/> and <see cref="TargetNodeLabel"/> are
    /// read each time the menu is built. <see cref="IsEnabled"/> and <see cref="DisabledReason"/> are read when the
    /// menu is shown and when the player picks the row, not on hover. <see cref="OnChosen"/> runs when the player
    /// picks the row.
    /// </remarks>
    public sealed class DialogueChoiceSpec
    {
        /// <summary>
        /// Label of the choice. Must not be blank. It is read when the spec is added; a later change has no effect.
        /// A choice whose label is already a row of the menu, from the game or from another registration, is not
        /// inserted and the existing row stays as it is. A row the game hides at that moment, such as an owned
        /// property, does not block the label.
        /// </summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>
        /// Text shown for the choice.
        /// </summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// Name of the conversation the node belongs to, for example <c>Realtor_SellProperty</c>.
        /// Null matches every conversation of the NPC.
        /// </summary>
        public string? ConversationName { get; set; }

        /// <summary>
        /// Label of a dialogue node in the same conversation to show after the choice.
        /// Null ends the dialogue after <see cref="OnChosen"/>, unless <see cref="OnChosen"/> started another one.
        /// To keep the menu open, set it to the label of the node the choice is on.
        /// A label that is not in the conversation also ends the dialogue; S1API logs a warning once.
        /// </summary>
        public string? TargetNodeLabel { get; set; }

        /// <summary>
        /// Label of the choice to insert after. When it is missing from the menu, the choice goes before the last one
        /// if <see cref="InsertBeforeLastChoice"/> is true, otherwise at the end.
        /// </summary>
        public string? InsertAfterLabel { get; set; }

        /// <summary>
        /// Inserts the choice before the last one, which most vanilla menus use for the farewell.
        /// Ignored when <see cref="InsertAfterLabel"/> is found.
        /// </summary>
        public bool InsertBeforeLastChoice { get; set; }

        /// <summary>
        /// Evaluated each time the menu is built. Null always shows the choice.
        /// </summary>
        public Func<bool>? IsShown { get; set; }

        /// <summary>
        /// Evaluated when the menu is shown and when the player picks the choice. Null always enables it.
        /// A disabled row cannot be picked.
        /// </summary>
        public Func<bool>? IsEnabled { get; set; }

        /// <summary>
        /// Reason the game shows while <see cref="IsEnabled"/> returns false.
        /// </summary>
        public string? DisabledReason { get; set; }

        /// <summary>
        /// Called when the player picks the choice.
        /// </summary>
        public Action? OnChosen { get; set; }
    }
}
