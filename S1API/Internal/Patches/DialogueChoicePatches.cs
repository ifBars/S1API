#if (IL2CPPMELON)
using S1Dialogue = Il2CppScheduleOne.Dialogue;
using ChoiceList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Dialogue.DialogueChoiceData>;
#elif MONOMELON
using S1Dialogue = ScheduleOne.Dialogue;
using ChoiceList = System.Collections.Generic.List<ScheduleOne.Dialogue.DialogueChoiceData>;
#endif

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using S1API.Internal.Dialogues;
using S1API.Lifecycle;
using S1API.Logging;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Applies <see cref="S1API.Dialogues.DialogueChoices"/> registrations to vanilla NPC menus.
    /// </summary>
    /// <remarks>
    /// Only NPCs on a <c>ControlledDialogueHandler</c> are covered, the only handler that overrides
    /// <c>ModifyChoiceList</c>. The small base bodies of <c>DialogueHandler</c> are not patched: IL2CPP builds can
    /// inline them into the overrides, so a detour on the base never runs, and trivial ones such as
    /// <c>ShouldChoiceBeShown</c> can be folded into one native function shared with unrelated methods. Hidden
    /// choices are therefore removed from the built list, and <c>CheckChoice</c> and <c>ChoiceCallback</c> are
    /// patched on each override, which the game reaches through virtual dispatch.
    /// Both receive only the label. A label that is already in the menu is not inserted again, so a label in the
    /// current menu belongs to exactly one row and each inserted row is bound to its registration by label.
    /// The target node of a choice is a temporary link the game follows after <c>ChoiceCallback</c> when
    /// <c>OnChosen</c> did not open another node. The game clears its temporary links right before it calls
    /// <c>ModifyChoiceList</c>, so the links are created in the postfix of that method.
    /// </remarks>
    [HarmonyPatch]
    internal static class DialogueChoicePatches
    {
        private static readonly Log Logger = new Log("DialogueChoicePatches");
        private static bool _lifecycleHooked;

#if MONOMELON
        // CreateTempLink is protected in the game assembly; the IL2CPP interop assembly exposes it as public.
        private static readonly MethodInfo? CreateTempLinkMethod = AccessTools.Method(
            typeof(S1Dialogue.DialogueHandler),
            "CreateTempLink",
            new[] { typeof(string), typeof(string), typeof(string) });
#endif

        /// <summary>
        /// Adds and hides choices after the controller and the handler built the list of a node.
        /// </summary>
        [HarmonyPatch(typeof(S1Dialogue.ControlledDialogueHandler), "ModifyChoiceList")]
        [HarmonyPostfix]
        private static void ModifyChoiceList_Postfix(
            S1Dialogue.ControlledDialogueHandler __instance,
            string dialogueLabel,
            ref ChoiceList existingChoices)
        {
            if (existingChoices == null)
                return;

            string? npcId = NpcIdOf(__instance);
            if (npcId == null)
                return;

            try
            {
                EnsureLifecycleHooked();
                object handlerKey = KeyOf(__instance);
                DialogueChoiceRegistry.ClearBindings(handlerKey);
                string? conversationName = S1Dialogue.DialogueHandler.ActiveDialogue?.name;
                AddShown(__instance, handlerKey, npcId, conversationName, dialogueLabel, existingChoices);
                RemoveHidden(npcId, existingChoices);
            }
            catch (Exception ex)
            {
                Logger.Error($"Choice list of {npcId}/{dialogueLabel} could not be changed: {ex}");
            }
        }

        /// <summary>
        /// INTERNAL: <c>ControlledDialogueHandler</c> and each subclass that declares <paramref name="name"/>.
        /// </summary>
        internal static IEnumerable<MethodBase> ControlledOverrides(string name)
        {
            Type root = typeof(S1Dialogue.ControlledDialogueHandler);
            var found = new List<MethodBase>();
            foreach (Type type in AccessTools.GetTypesFromAssembly(root.Assembly))
            {
                try
                {
                    if (type != root && !type.IsSubclassOf(root))
                        continue;

                    MethodInfo? method = AccessTools.DeclaredMethod(type, name);
                    if (method != null && !method.IsAbstract)
                        found.Add(method);
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Type {type.FullName} skipped while looking for {name} overrides: {ex.Message}");
                }
            }

            if (found.Count == 0)
                Logger.Error($"No {name} override found on {root.Name}; added dialogue choices will not react to it.");
            else
                Logger.Debug($"Patching {name} on {string.Join(", ", found.ConvertAll(m => m.DeclaringType?.Name ?? "?"))}.");

            return found;
        }

        internal static object KeyOf(S1Dialogue.DialogueHandler handler)
        {
#if (IL2CPPMELON)
            return handler.Pointer;
#else
            return handler;
#endif
        }

        // Handlers are destroyed with their scene; dropping the references lets them be collected.
        private static void EnsureLifecycleHooked()
        {
            if (_lifecycleHooked)
                return;

            _lifecycleHooked = true;
            GameLifecycle.OnPreSceneChange += ClearSceneState;
        }

        private static void ClearSceneState()
        {
            DialogueChoiceRegistry.ClearAllBindings();
            DialogueChoiceCallbackPatches.ResetState();
        }

        private static void RemoveHidden(string npcId, ChoiceList choices)
        {
            for (int i = choices.Count - 1; i >= 0; i--)
            {
                string? label = choices[i]?.ChoiceLabel;
                if (!string.IsNullOrEmpty(label) && DialogueChoiceRegistry.IsHidden(npcId, label!))
                    choices.RemoveAt(i);
            }
        }

        private static void AddShown(
            S1Dialogue.DialogueHandler handler,
            object handlerKey,
            string npcId,
            string? conversationName,
            string nodeLabel,
            ChoiceList choices)
        {
            foreach (DialogueChoiceRegistration registration in DialogueChoiceRegistry.ShownChoices(npcId, conversationName, nodeLabel))
            {
                var labels = new List<string?>(choices.Count);
                bool labelInMenu = false;
                for (int i = 0; i < choices.Count; i++)
                {
                    string? label = choices[i]?.ChoiceLabel;
                    labels.Add(label);
                    if (label == registration.Label)
                        labelInMenu = true;
                }

                // CheckChoice and ChoiceCallback receive only the label, so two rows with one label could not be told apart.
                if (labelInMenu)
                {
                    if (!registration.LabelCollisionReported)
                    {
                        registration.LabelCollisionReported = true;
                        DialogueChoiceRegistry.Warn($"{registration.Owner}: choice '{registration.Label}' is already a row of {npcId}/{nodeLabel}; the added choice is skipped and the existing row stays unchanged.");
                    }

                    continue;
                }

                var choice = new S1Dialogue.DialogueChoiceData
                {
                    Guid = Guid.NewGuid().ToString(),
                    ChoiceLabel = registration.Label,
                    ChoiceText = registration.Spec.Text
                };
                choices.Insert(DialogueChoiceRegistry.InsertIndex(labels, registration.Spec), choice);
                DialogueChoiceRegistry.Bind(handlerKey, registration);
                CreateTargetLink(handler, registration, choice.Guid);
            }
        }

        // The game follows the link of the picked row after ChoiceCallback, unless OnChosen already opened another node.
        // Without a link it ends the dialogue.
        private static void CreateTargetLink(S1Dialogue.DialogueHandler handler, DialogueChoiceRegistration registration, string rowGuid)
        {
            string? targetLabel = registration.Spec.TargetNodeLabel;
            if (string.IsNullOrEmpty(targetLabel))
                return;

            S1Dialogue.Conversation? conversation = S1Dialogue.DialogueHandler.ActiveDialogue;
            S1Dialogue.DialogueNodeData? target = conversation?.GetDialogueNodeByLabel(targetLabel);
            if (target == null)
            {
                if (!registration.MissingTargetReported)
                {
                    registration.MissingTargetReported = true;
                    DialogueChoiceRegistry.Warn($"{registration.Owner}: choice '{registration.Label}': node '{targetLabel}' is not in conversation '{conversation?.name ?? "none"}'; the dialogue ends when it is picked.");
                }

                return;
            }

            string baseNodeGuid = S1Dialogue.DialogueHandler.ActiveDialogueNode?.Guid ?? string.Empty;
            try
            {
#if (IL2CPPMELON)
                handler.CreateTempLink(baseNodeGuid, rowGuid, target.Guid);
#else
                if (CreateTempLinkMethod == null)
                {
                    Logger.Error("DialogueHandler.CreateTempLink was not found; added choices cannot open a target node.");
                    return;
                }

                CreateTempLinkMethod.Invoke(handler, new object[] { baseNodeGuid, rowGuid, target.Guid });
#endif
            }
            catch (Exception ex)
            {
                Logger.Error($"{registration.Owner}: choice '{registration.Label}': link to node '{targetLabel}' could not be created: {ex}");
            }
        }

        private static string? NpcIdOf(S1Dialogue.DialogueHandler handler)
        {
            if (handler == null || handler.NPC == null)
                return null;

            return handler.NPC.ID;
        }
    }

    /// <summary>
    /// INTERNAL: Disables added choices whose <c>IsEnabled</c> returns false.
    /// </summary>
    [HarmonyPatch]
    internal static class DialogueChoiceCheckPatches
    {
        private static IEnumerable<MethodBase> TargetMethods() =>
            DialogueChoicePatches.ControlledOverrides("CheckChoice");

        // Runs once per override in the call chain; a choice already refused stays refused.
        [HarmonyPostfix]
        private static void Postfix(
            S1Dialogue.DialogueHandler __instance,
            string choiceLabel,
            ref string invalidReason,
            ref bool __result)
        {
            if (!__result)
                return;

            if (string.IsNullOrEmpty(choiceLabel))
                return;

            // A vanilla row has no binding and stays untouched.
            DialogueChoiceRegistration? bound = DialogueChoiceRegistry.FindBound(DialogueChoicePatches.KeyOf(__instance), choiceLabel);
            if (bound == null)
                return;

            if (DialogueChoiceRegistry.CheckEnabled(bound, out string reason))
                return;

            __result = false;
            invalidReason = reason;
        }
    }

    /// <summary>
    /// INTERNAL: Runs <c>OnChosen</c> of an added choice. The node it leads to is a temporary link of the menu.
    /// </summary>
    [HarmonyPatch]
    internal static class DialogueChoiceCallbackPatches
    {
        private static object? _lastHandler;
        private static string? _lastLabel;
        private static int _lastFrame = -1;

        private static IEnumerable<MethodBase> TargetMethods() =>
            DialogueChoicePatches.ControlledOverrides("ChoiceCallback");

        // Where an override calls base without inlining it, this runs once per level; only the first one acts.
        [HarmonyPostfix]
        private static void Postfix(S1Dialogue.DialogueHandler __instance, string choiceLabel)
        {
            if (string.IsNullOrEmpty(choiceLabel))
                return;

            object handlerKey = DialogueChoicePatches.KeyOf(__instance);
            DialogueChoiceRegistration? bound = DialogueChoiceRegistry.FindBound(handlerKey, choiceLabel);
            if (bound == null)
                return;

            int frame = UnityEngine.Time.frameCount;
            if (frame == _lastFrame && choiceLabel == _lastLabel && Equals(handlerKey, _lastHandler))
                return;

            _lastHandler = handlerKey;
            _lastLabel = choiceLabel;
            _lastFrame = frame;

            DialogueChoiceRegistry.RunChosen(bound);
        }

        /// <summary>
        /// INTERNAL: Drops the handler reference of the last pick.
        /// </summary>
        internal static void ResetState()
        {
            _lastHandler = null;
            _lastLabel = null;
            _lastFrame = -1;
        }
    }
}
