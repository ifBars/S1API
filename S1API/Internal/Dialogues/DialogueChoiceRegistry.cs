using System;
using System.Collections.Generic;
using S1API.Dialogues;
using S1API.Logging;

namespace S1API.Internal.Dialogues
{
    /// <summary>
    /// INTERNAL: Holds the <see cref="DialogueChoices"/> registrations and the rows bound to them while a menu is open.
    /// </summary>
    internal static class DialogueChoiceRegistry
    {
        private static readonly Log Logger = new Log("DialogueChoices");
        private static readonly List<DialogueChoiceRegistration> Choices = new List<DialogueChoiceRegistration>();
        private static readonly List<DialogueHideRegistration> Hides = new List<DialogueHideRegistration>();
        private static readonly List<RowBinding> Bindings = new List<RowBinding>();

        /// <summary>
        /// INTERNAL: Receives log lines instead of MelonLoader while set. Only for tests, which run without MelonLoader.
        /// </summary>
        internal static Action<string>? LogSinkForTesting { get; set; }

        internal static DialogueChoiceRegistration AddChoice(string npcId, string nodeLabel, DialogueChoiceSpec spec, string owner)
        {
            var registration = new DialogueChoiceRegistration(npcId, nodeLabel, spec, owner);
            Choices.Add(registration);
            Debug($"{owner} added choice '{registration.Label}' to {npcId}/{nodeLabel}.");
            return registration;
        }

        internal static void RemoveChoice(DialogueChoiceRegistration registration)
        {
            if (!Choices.Remove(registration))
                return;

            Bindings.RemoveAll(b => ReferenceEquals(b.Registration, registration));
            Debug($"{registration.Owner} removed choice '{registration.Label}' from {registration.NpcId}/{registration.NodeLabel}.");
        }

        internal static DialogueHideRegistration AddHide(string npcId, string choiceLabel, Func<bool> hidden, string owner)
        {
            var registration = new DialogueHideRegistration(npcId, choiceLabel, hidden, owner);
            Hides.Add(registration);
            Debug($"{owner} hides choice '{choiceLabel}' of {npcId} while its condition holds.");
            return registration;
        }

        internal static void RemoveHide(DialogueHideRegistration registration)
        {
            if (Hides.Remove(registration))
                Debug($"{registration.Owner} stopped hiding choice '{registration.ChoiceLabel}' of {registration.NpcId}.");
        }

        /// <summary>
        /// INTERNAL: Returns the registrations to add to this menu, in registration order, after their <c>IsShown</c> check.
        /// </summary>
        internal static List<DialogueChoiceRegistration> ShownChoices(string npcId, string? conversationName, string nodeLabel)
        {
            var shown = new List<DialogueChoiceRegistration>();
            foreach (DialogueChoiceRegistration registration in Choices.ToArray())
            {
                if (!registration.Matches(npcId, conversationName, nodeLabel))
                    continue;

                Func<bool>? isShown = registration.Spec.IsShown;
                if (isShown == null)
                {
                    shown.Add(registration);
                    continue;
                }

                try
                {
                    if (isShown())
                        shown.Add(registration);
                }
                catch (Exception ex)
                {
                    Fail($"{registration.Owner}: IsShown of choice '{registration.Label}' threw; the choice stays hidden. {ex}");
                }
            }

            return shown;
        }

        /// <summary>
        /// INTERNAL: True when a <c>DialogueChoices.Hide</c> registration hides this choice right now.
        /// </summary>
        internal static bool IsHidden(string npcId, string choiceLabel)
        {
            foreach (DialogueHideRegistration registration in Hides.ToArray())
            {
                if (registration.NpcId != npcId || registration.ChoiceLabel != choiceLabel)
                    continue;

                try
                {
                    if (registration.Hidden())
                        return true;
                }
                catch (Exception ex)
                {
                    Fail($"{registration.Owner}: hide condition of choice '{choiceLabel}' threw; the choice stays visible. {ex}");
                }
            }

            return false;
        }

        /// <summary>
        /// INTERNAL: Finds the index to insert <paramref name="spec"/> at, given the labels of the current menu.
        /// </summary>
        internal static int InsertIndex(IReadOnlyList<string?> labels, DialogueChoiceSpec spec)
        {
            if (!string.IsNullOrEmpty(spec.InsertAfterLabel))
            {
                for (int i = 0; i < labels.Count; i++)
                {
                    if (labels[i] == spec.InsertAfterLabel)
                        return i + 1;
                }
            }

            if (spec.InsertBeforeLastChoice && labels.Count > 0)
                return labels.Count - 1;

            return labels.Count;
        }

        /// <summary>
        /// INTERNAL: Forgets the rows bound for a handler. Called before its menu is built again.
        /// </summary>
        internal static void ClearBindings(object handlerKey) =>
            Bindings.RemoveAll(b => Equals(b.HandlerKey, handlerKey));

        /// <summary>
        /// INTERNAL: Forgets every bound row, so destroyed handlers are not kept alive.
        /// </summary>
        internal static void ClearAllBindings() =>
            Bindings.Clear();

        /// <summary>
        /// INTERNAL: Binds the row inserted for <paramref name="registration"/> to the handler's current menu.
        /// </summary>
        internal static void Bind(object handlerKey, DialogueChoiceRegistration registration) =>
            Bindings.Add(new RowBinding(handlerKey, registration));

        /// <summary>
        /// INTERNAL: Finds the registration behind a row of the handler's current menu. Null for vanilla rows.
        /// The menu holds no label twice, because a label that is already in the menu is not inserted.
        /// </summary>
        internal static DialogueChoiceRegistration? FindBound(object handlerKey, string label)
        {
            foreach (RowBinding binding in Bindings.ToArray())
            {
                if (Equals(binding.HandlerKey, handlerKey) && binding.Registration.Label == label)
                    return binding.Registration;
            }

            return null;
        }

        /// <summary>
        /// INTERNAL: Evaluates <c>IsEnabled</c> of an added choice. Returns false with the reason when it is disabled.
        /// </summary>
        internal static bool CheckEnabled(DialogueChoiceRegistration registration, out string reason)
        {
            reason = string.Empty;
            Func<bool>? isEnabled = registration.Spec.IsEnabled;
            if (isEnabled == null)
                return true;

            try
            {
                if (isEnabled())
                    return true;
            }
            catch (Exception ex)
            {
                Fail($"{registration.Owner}: IsEnabled of choice '{registration.Label}' threw; the choice stays enabled. {ex}");
                return true;
            }

            reason = registration.Spec.DisabledReason ?? string.Empty;
            return false;
        }

        /// <summary>
        /// INTERNAL: Runs <c>OnChosen</c> of an added choice.
        /// </summary>
        internal static void RunChosen(DialogueChoiceRegistration registration)
        {
            Action? onChosen = registration.Spec.OnChosen;
            if (onChosen == null)
                return;

            try
            {
                onChosen();
            }
            catch (Exception ex)
            {
                Fail($"{registration.Owner}: OnChosen of choice '{registration.Label}' threw. {ex}");
            }
        }

        /// <summary>
        /// INTERNAL: Removes every registration. Only for tests.
        /// </summary>
        internal static void ResetForTesting()
        {
            Choices.Clear();
            Hides.Clear();
            Bindings.Clear();
        }

        internal static void Debug(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("debug: " + message);
            else
                Logger.Debug(message);
        }

        internal static void Warn(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("warn: " + message);
            else
                Logger.Warning(message);
        }

        internal static void Fail(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("error: " + message);
            else
                Logger.Error(message);
        }

        private sealed class RowBinding
        {
            internal RowBinding(object handlerKey, DialogueChoiceRegistration registration)
            {
                HandlerKey = handlerKey;
                Registration = registration;
            }

            internal object HandlerKey { get; }
            internal DialogueChoiceRegistration Registration { get; }
        }
    }

    /// <summary>
    /// INTERNAL: One <c>DialogueChoices.Add</c> call.
    /// </summary>
    internal sealed class DialogueChoiceRegistration
    {
        internal DialogueChoiceRegistration(string npcId, string nodeLabel, DialogueChoiceSpec spec, string owner)
        {
            NpcId = npcId;
            NodeLabel = nodeLabel;
            Spec = spec;
            Owner = owner;
            Label = spec.Label;
        }

        internal string NpcId { get; }
        internal string NodeLabel { get; }
        internal DialogueChoiceSpec Spec { get; }
        internal string Owner { get; }

        /// <summary>
        /// The label the spec had when it was added. Later changes to the spec's label are not applied.
        /// </summary>
        internal string Label { get; }

        /// <summary>
        /// Set once the warning about a label that is already in the menu was logged for this registration.
        /// </summary>
        internal bool LabelCollisionReported { get; set; }

        /// <summary>
        /// Set once the warning about a missing target node was logged for this registration.
        /// </summary>
        internal bool MissingTargetReported { get; set; }

        internal bool Matches(string npcId, string? conversationName, string nodeLabel) =>
            NpcId == npcId &&
            NodeLabel == nodeLabel &&
            (Spec.ConversationName == null || Spec.ConversationName == conversationName);
    }

    /// <summary>
    /// INTERNAL: One <c>DialogueChoices.Hide</c> call.
    /// </summary>
    internal sealed class DialogueHideRegistration
    {
        internal DialogueHideRegistration(string npcId, string choiceLabel, Func<bool> hidden, string owner)
        {
            NpcId = npcId;
            ChoiceLabel = choiceLabel;
            Hidden = hidden;
            Owner = owner;
        }

        internal string NpcId { get; }
        internal string ChoiceLabel { get; }
        internal Func<bool> Hidden { get; }
        internal string Owner { get; }
    }
}
