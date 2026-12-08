using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using S1API.Internal.Dialogues;

namespace S1API.Dialogues
{
    /// <summary>
    /// Adds, hides and disables dialogue choices on vanilla NPC menus, evaluated each time a menu is built.
    /// </summary>
    /// <remarks>
    /// Only NPCs whose menu runs through a <c>ControlledDialogueHandler</c> are covered. Customers and other NPCs
    /// with a plain <c>DialogueHandler</c> are skipped.
    /// Several mods can add to the same menu: S1API applies every registration in one place, so no mod
    /// overwrites another one's entries. Each callback runs in its own try/catch; a failure is logged with the
    /// name of the mod that registered it and does not stop the other registrations.
    /// A choice whose label is already a row of the menu is not inserted, so one label always means one row.
    /// S1API logs a warning once per registration in that case.
    /// Registrations survive save loads. Register once, for example in <c>OnInitializeMelon</c>.
    /// </remarks>
    public static class DialogueChoices
    {
        /// <summary>
        /// Adds a choice to a node of an NPC's menu.
        /// </summary>
        /// <param name="npcId">ID of the NPC, for example <c>ray_hoffman</c>.</param>
        /// <param name="nodeLabel">Label of the dialogue node whose choices get the entry, for example <c>ENTRY</c>.</param>
        /// <param name="spec">The choice. The label is read when it is added. Text, position, <c>IsShown</c> and <c>TargetNodeLabel</c> are read each time the menu is built. <c>IsEnabled</c> and <c>DisabledReason</c> are read when the menu is shown and when a row is picked; <c>OnChosen</c> when it is picked.</param>
        /// <returns>Dispose it to remove the choice again.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IDisposable Add(string npcId, string nodeLabel, DialogueChoiceSpec spec)
        {
            if (string.IsNullOrEmpty(npcId))
                throw new ArgumentException("An NPC ID is required.", nameof(npcId));
            if (string.IsNullOrEmpty(nodeLabel))
                throw new ArgumentException("A node label is required.", nameof(nodeLabel));
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));
            if (string.IsNullOrWhiteSpace(spec.Label))
                throw new ArgumentException("The choice needs a label that is not blank.", nameof(spec));

            DialogueChoiceRegistration registration = DialogueChoiceRegistry.AddChoice(npcId, nodeLabel, spec, OwnerOf(Assembly.GetCallingAssembly()));
            return new Registration(() => DialogueChoiceRegistry.RemoveChoice(registration));
        }

        /// <summary>
        /// Hides a choice of an NPC's menu, vanilla or added, while <paramref name="hidden"/> returns true.
        /// </summary>
        /// <param name="npcId">ID of the NPC.</param>
        /// <param name="choiceLabel">Label of the choice to hide.</param>
        /// <param name="hidden">Evaluated each time the menu is built.</param>
        /// <returns>Dispose it to stop hiding the choice.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IDisposable Hide(string npcId, string choiceLabel, Func<bool> hidden)
        {
            if (string.IsNullOrEmpty(npcId))
                throw new ArgumentException("An NPC ID is required.", nameof(npcId));
            if (string.IsNullOrEmpty(choiceLabel))
                throw new ArgumentException("A choice label is required.", nameof(choiceLabel));
            if (hidden == null)
                throw new ArgumentNullException(nameof(hidden));

            DialogueHideRegistration registration = DialogueChoiceRegistry.AddHide(npcId, choiceLabel, hidden, OwnerOf(Assembly.GetCallingAssembly()));
            return new Registration(() => DialogueChoiceRegistry.RemoveHide(registration));
        }

        private static string OwnerOf(Assembly assembly) =>
            assembly.GetName().Name ?? "unknown mod";

        private sealed class Registration : IDisposable
        {
            private Action? _remove;

            internal Registration(Action remove) =>
                _remove = remove;

            public void Dispose()
            {
                _remove?.Invoke();
                _remove = null;
            }
        }
    }
}
