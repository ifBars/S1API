#if (IL2CPPMELON)
using Il2CppInterop.Runtime;
using S1Dialogue = Il2CppScheduleOne.Dialogue;
using NativeAction = Il2CppSystem.Action;
#elif MONOMELON
using S1Dialogue = ScheduleOne.Dialogue;
using NativeAction = System.Action;
#endif

using System;
using System.Collections.Generic;
using System.Reflection;
using Object = UnityEngine.Object;
using S1API.Entities.Dialogue;
using S1API.Internal.Abstraction;
using S1API.Internal.Dialogues;
using S1API.Internal.Utils;
using S1API.Logging;

namespace S1API.Entities
{
    /// <summary>
    /// Modder-facing dialogue wrapper for an NPC. Provides helpers to create interactive conversations with branching dialogue trees,
    /// choice-based interactions, and dynamic responses. Use <see cref="BuildAndRegisterContainer"/> to define custom conversations.
    /// </summary>
    /// <remarks>
    /// Dialogue configuration is done in <see cref="NPC.OnCreated"/>. Use <see cref="SetDialogueLines"/> for keyed dialogue lines and <see cref="BuildAndRegisterContainer"/> for conversation flows.
    /// Subscribe to choice, node, and completion events for dynamic dialogue behavior.
    /// </remarks>
    public sealed class NPCDialogue
    {
        /// <summary>
        /// INTERNAL: Reference to the NPC on API side.
        /// </summary>
        internal readonly NPC NPC;

        internal NPCDialogue(NPC npc)
        {
            NPC = npc;
        }

        /// <summary>
        /// Whether a dialogue is currently in progress for this NPC.
        /// </summary>
        public bool IsDialogueInProgress => Handler != null && Handler.IsDialogueInProgress;

        /// <summary>
        /// Register a callback to run when a choice with the given label is selected.
        /// Label must match the DialogueChoiceData.ChoiceLabel in your container.
        /// </summary>
        public NPCDialogue OnChoiceSelected(string choiceLabel, Action callback)
        {
            if (string.IsNullOrEmpty(choiceLabel) || callback == null)
                return this;
            EnsureHandler();
            EnsureEventHooks();
            _choiceCallbacks.Add(choiceLabel, callback);
            return this;
        }

        /// <summary>
        /// Register a callback to run when a dialogue node with the given label is displayed.
        /// </summary>
        public NPCDialogue OnNodeDisplayed(string nodeLabel, Action callback)
        {
            if (string.IsNullOrEmpty(nodeLabel) || callback == null)
                return this;
            EnsureHandler();
            EnsureEventHooks();
            _nodeCallbacks.Add(nodeLabel, callback);
            return this;
        }

        /// <summary>
        /// Register a callback to run when a conversation starts with this NPC.
        /// This fires before the dialogue is displayed, allowing you to prepare or rebuild dialogue containers.
        /// </summary>
        public NPCDialogue OnConversationStart(Action callback)
        {
            if (callback == null)
                return this;
            EnsureHandler();
            EnsureEventHooks();
            _conversationStartCallbacks.Add(callback);
            return this;
        }

        /// <summary>
        /// Register a callback to run when any dialogue interaction handled by this NPC ends.
        /// </summary>
        /// <remarks>
        /// The callback is handler-wide and does not identify the ending container. It runs when the native
        /// handler ends an interaction, including explicit calls to <see cref="End"/>. Register it against
        /// the active NPC handler; it does not persist through destruction and recreation of the handler.
        /// </remarks>
        /// <param name="callback">The callback to invoke when the dialogue handler ends an interaction.</param>
        /// <returns>This dialogue wrapper.</returns>
        public NPCDialogue OnDialogueEnded(Action callback)
        {
            if (callback == null)
                return this;
            EnsureHandler();
            EnsureEventHooks();
            _dialogueEndedCallbacks.Add(callback);
            return this;
        }

        /// <summary>
        /// Removes all registered dialogue callbacks for this NPC.
        /// </summary>
        public void ClearCallbacks()
        {
            _choiceCallbacks.Clear();
            _nodeCallbacks.Clear();
            _conversationStartCallbacks.Clear();
            _dialogueEndedCallbacks.Clear();
            RemoveEventHooks();
        }

        /// <summary>
        /// Enables or disables a controller-level dialogue choice by its destination container name.
        /// </summary>
        /// <remarks>
        /// This changes only the live <c>DialogueController</c> choice state. It does not modify node choices,
        /// save data, or network state. The name is matched case-insensitively against the choice's destination
        /// container, and the method returns <see langword="false"/> when that controller choice is unavailable.
        /// </remarks>
        /// <param name="dialogueContainerName">The name of the dialogue container opened by the choice.</param>
        /// <param name="enabled">Whether the choice should be enabled.</param>
        /// <returns><see langword="true"/> when a matching controller choice was updated; otherwise <see langword="false"/>.</returns>
        public bool SetChoiceEnabled(string dialogueContainerName, bool enabled)
        {
            if (string.IsNullOrEmpty(dialogueContainerName))
                return false;

            var controller = Handler?.GetComponent<S1Dialogue.DialogueController>();
            var choices = controller?.Choices;
            if (choices == null)
                return false;

            for (int i = 0; i < choices.Count; i++)
            {
                var choice = choices[i];
                if (choice == null || choice.Conversation == null)
                    continue;

                if (!NPCDialoguePolicy.MatchesChoiceContainer(choice.Conversation.name, dialogueContainerName))
                    continue;

                choice.Enabled = enabled;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Starts a dialogue by container name present on the NPC's handler.
        /// </summary>
        public void Start(string containerName, bool enableBehaviour = true, string entryNodeLabel = "ENTRY")
        {
            if (string.IsNullOrEmpty(containerName))
                return;
            EnsureHandler();
            StartDialogueCompat(containerName, enableBehaviour, entryNodeLabel);
        }

        /// <summary>
        /// Ends any active dialogue.
        /// </summary>
        public void End()
        {
            Handler?.EndDialogue();
        }

        /// <summary>
        /// Keeps this NPC's dialogue from advancing or ending on continue while <paramref name="hold"/> returns true.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Applies to the player's continue key and to
        /// <see cref="global::S1API.Dialogues.DialogueFlow.TryContinue"/> at the continue prompt; skipping the text
        /// rollout still works, and so do choices. The continue prompt stays while held, and the first press after
        /// <paramref name="hold"/> returns false advances the dialogue.
        /// </para>
        /// <para>
        /// The hold applies only to conversations with this NPC, and only on this client: the dialogue canvas is local
        /// UI and holds are not synchronized. Several holds may be active at once; any one returning true holds the
        /// dialogue. A hold that throws is logged once and removed. Holds are removed when a save loads or the game
        /// exits to the menu; dispose the result to remove the hold earlier.
        /// </para>
        /// </remarks>
        /// <param name="hold">Asked on every continue press at this NPC's continue prompt; return true to hold.</param>
        /// <returns>A handle that removes the hold when disposed. Disposing it more than once has no effect.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="hold"/> is null.</exception>
        public IDisposable HoldContinue(Func<bool> hold)
        {
            if (hold == null)
                throw new ArgumentNullException(nameof(hold));
            return global::S1API.Internal.Dialogues.DialogueHolds.Add(this, NPC?.ID ?? "an NPC", hold);
        }

        /// <summary>
        /// Shows worldspace dialogue text at the NPC for a duration.
        /// </summary>
        /// <remarks>
        /// The text is shown as given, not looked up as a dialogue key, and stays for exactly
        /// <paramref name="durationSeconds"/>; zero or less keeps it until it is replaced. Nothing is shown while the
        /// NPC is unconscious. Worldspace text is local to this client.
        /// </remarks>
        /// <param name="text">The raw text to show. Unity rich text is allowed.</param>
        /// <param name="durationSeconds">How long the text stays visible, in seconds.</param>
        public void ShowWorldText(string text, float durationSeconds)
        {
            if (string.IsNullOrEmpty(text))
                return;
            EnsureHandler();
            var handler = Handler;
            if (handler != null)
                WorldspaceText.Show(handler, text, durationSeconds);
        }

        /// <summary>
        /// Plays a reaction by key. If duration is -1 the underlying system decides duration.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Since game 0.4.8 reactions are dialogue lines under the <c>Reaction/</c> key prefix, so a key without a
        /// <c>/</c> is looked up as <c>Reaction/&lt;key&gt;</c> (for example <c>hurt</c> becomes
        /// <c>Reaction/hurt</c>); a key that contains <c>/</c> is used as given. A random variant is shown. A duration
        /// of -1 uses the line length (1.5-5 seconds), as before. An empty key hides the current text. Nothing is
        /// shown while the NPC is unconscious or when the key has no line.
        /// </para>
        /// <para>
        /// Since game 0.4.8 <paramref name="network"/> is ignored and the reaction shows only on this client: the
        /// game removed its worldspace dialogue RPC. Call this on every client that should see the reaction.
        /// </para>
        /// </remarks>
        /// <param name="key">The reaction key, such as <c>hurt</c> or <c>Reaction/hurt</c>.</param>
        /// <param name="durationSeconds">How long the line stays visible, or -1 to derive it from the line length.</param>
        /// <param name="network">Ignored since game 0.4.8; reactions are local to this client.</param>
        public void PlayReaction(string key, float durationSeconds = -1f, bool network = false)
        {
            if (string.IsNullOrEmpty(key))
            {
                Handler?.HideWorldspaceDialogue();
                return;
            }
            EnsureHandler();
            var handler = Handler;
            if (handler == null)
                return;

            string dialogueKey = key.IndexOf('/') >= 0 ? key : "Reaction/" + key;
            string line = GetDialogueLine(dialogueKey);
            if (string.IsNullOrEmpty(line))
                return;

            if (durationSeconds == -1f)
                durationSeconds = UnityEngine.Mathf.Clamp(line.Length * 0.2f, 1.5f, 5f);
            WorldspaceText.Show(handler, line, durationSeconds);
        }

        /// <summary>
        /// Overrides the shown dialogue text (e.g., for temporary notifications).
        /// You generally won't want to use this
        /// </summary>
        /// <remarks>
        /// This does nothing. The game stopped supporting dialogue text overrides in 0.4.7 (the native method only
        /// logged an error), and removed the method in 0.4.8. Use <see cref="ShowWorldText"/> to show text above the
        /// NPC.
        /// </remarks>
        /// <param name="text">Ignored.</param>
        [Obsolete("Dialogue text overrides have done nothing since game 0.4.7 and were removed in 0.4.8. Use ShowWorldText(text, durationSeconds) instead.", false)]
        public void OverrideText(string text)
        {
            WarnOnce(ref _overrideTextWarned, "NPCDialogue.OverrideText does nothing since game 0.4.7. Use ShowWorldText instead.");
        }

        /// <summary>
        /// Stops any active override and resumes normal dialogue display.
        /// </summary>
        /// <remarks>
        /// Clears the container override set by <see cref="UseContainerOnInteract"/> or
        /// <see cref="UseContainerOnInteractOnce"/>. The text-override half has done nothing since game 0.4.7, because
        /// <see cref="OverrideText"/> no longer has a native counterpart.
        /// </remarks>
        public void StopOverride()
        {
            Handler?.GetComponent<S1Dialogue.DialogueController>()?.ClearOverrideContainer();
        }

        /// <summary>
        /// Sets this NPC's lines for a dialogue key. Each line is a random variant of the key.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Keys use the game's dialogue key format, for example <c>Greeting/generic_greeting</c>,
        /// <c>Reaction/hurt</c>, <c>Customer/deal_request</c>, or a bare key such as <c>my_intro</c>. Keys are
        /// case-insensitive. Lines for a key the game already defines replace that NPC's native lines; a new key adds
        /// lines that <see cref="GetDialogueLine"/>, <see cref="PlayReaction"/> and native code can read. Native
        /// placeholders use <c>{Name}</c> style.
        /// </para>
        /// <para>
        /// The lines apply only to this NPC and survive the game re-initializing the NPC. Calling this again for the
        /// same key replaces its lines. Passing no non-empty lines removes this NPC's S1API lines for the key and
        /// restores the native ones. Lines are not saved or synchronized: set them on every client, for example in
        /// <see cref="NPC.OnCreated"/>, because the game resolves dialogue-key text messages on each client.
        /// </para>
        /// </remarks>
        /// <param name="key">The dialogue key.</param>
        /// <param name="variants">The lines for the key. Null and whitespace-only lines are skipped.</param>
        /// <returns>This dialogue wrapper.</returns>
        /// <exception cref="ArgumentException"><paramref name="key"/> is null or empty.</exception>
        public NPCDialogue SetDialogueLines(string key, params string[] variants)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("A dialogue key is required.", nameof(key));
            SetDialogueLinesInternal(key, variants);
            return this;
        }

        /// <summary>
        /// Returns a random line for a dialogue key from this NPC's dialogue, or an empty string when the key has no
        /// line.
        /// </summary>
        /// <remarks>
        /// Looks up lines set with <see cref="SetDialogueLines"/>, then the NPC's native lines, then the game's shared
        /// role dialogue (for example <c>Supplier/*</c> and <c>Dealer/*</c> keys). Keys are case-insensitive.
        /// Placeholders such as <c>{Name}</c> are returned unreplaced.
        /// </remarks>
        /// <param name="key">The dialogue key, such as <c>Greeting/generic_greeting</c>.</param>
        /// <returns>A random variant for the key, or an empty string.</returns>
        public string GetDialogueLine(string key)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            var handler = Handler;
            if (handler == null)
                return string.Empty;

            if (DialogueLineOverrides.HasCollection(handler))
                return handler.TryGetDialogueLine(key, out string line) && line != null ? line : string.Empty;

            // The native collection is built when the NPC initializes; until then only S1API lines exist.
            return DialogueLineOverrides.TryGetLocalLine(handler, key, out string localLine) ? localLine : string.Empty;
        }

        internal void SetDialogueLinesInternal(string key, string[]? variants)
        {
            EnsureHandler();
            var handler = Handler;
            if (handler == null)
                return;
            DialogueLineOverrides.Set(handler, key, DialogueLineOverrides.CleanVariants(variants));
        }

        private static void WarnOnce(ref bool warned, string message)
        {
            if (warned)
                return;
            warned = true;
            Logger.Warning(message);
        }

        /// <summary>
        /// INTERNAL: Returns the DialogueHandler instance, if present.
        /// </summary>
        internal S1Dialogue.DialogueHandler? Handler
        {
            get
            {
                var handler = FindHandler();
                if (handler != null && HasCallbacks)
                    EnsureEventHooks(handler);
                return handler;
            }
        }

        /// <summary>
        /// INTERNAL: Ensures there is a DialogueHandler component attached.
        /// </summary>
        internal void EnsureHandler()
        {
            if (Handler == null)
                NPC.gameObject.AddComponent<S1Dialogue.DialogueHandler>();
        }

        private void EnsureEventHooks()
        {
            EnsureEventHooks(FindHandler());
        }

        private void EnsureEventHooks(S1Dialogue.DialogueHandler? handler)
        {
            if (handler == null)
                return;

            if (_hookedHandler == handler)
                return;

            RemoveEventHooks();

            NativeAction? dialogueEndedDispatcher = CreateDialogueEndedDispatcher();
            if (dialogueEndedDispatcher == null)
                return;

            _hookedHandler = handler;
            _nativeDialogueEndedDispatcher = dialogueEndedDispatcher;

            // Handler events are invoked from DialogueHandler.ChoiceCallback and DialogueCallback
            try
            {
                global::S1API.Utils.EventHelper.AddSceneListener(Internal_OnChoice, handler.onDialogueChoiceChosen);
                global::S1API.Utils.EventHelper.AddSceneListener(Internal_OnNode, handler.onDialogueNodeDisplayed);
                global::S1API.Utils.EventHelper.AddSceneListener(Internal_OnConversationStart, handler.onConversationStart);
                handler.OnDialogueEnd += dialogueEndedDispatcher;
            }
            catch
            {
                RemoveEventHooks();
            }
        }

        private S1Dialogue.DialogueHandler? FindHandler() =>
            NPC.gameObject.GetComponentInChildren<S1Dialogue.DialogueHandler>(true);

        private bool HasCallbacks =>
            _choiceCallbacks.HasCallbacks
            || _nodeCallbacks.HasCallbacks
            || _conversationStartCallbacks.HasCallbacks
            || _dialogueEndedCallbacks.HasCallbacks;

        /// <summary>
        /// Builds a dialogue database at runtime from string data and installs it on this NPC.
        /// Does not require asset bundles.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 there are no dialogue databases. Each entry is applied with
        /// <see cref="SetDialogueLines"/>: generic entries under their bare key, and module entries under
        /// <c>Module/key</c> (see <see cref="DialogueDatabaseBuilder"/>). Every line becomes a random variant of its key,
        /// where before only the first line was shown for single-line uses. A key added twice keeps the last lines.
        /// Calling this again adds to the lines already set, as before.
        /// </remarks>
        /// <param name="configure">Adds entries to the builder.</param>
        [Obsolete("Dialogue databases were removed in game 0.4.8. Use SetDialogueLines(key, variants) instead.", false)]
        public void BuildAndSetDatabase(Action<DialogueDatabaseBuilder> configure)
        {
            if (configure == null)
                return;
            var builder = new DialogueDatabaseBuilder();
            configure(builder);

            var entries = builder.BuildInternal();
            for (int i = 0; i < entries.Count; i++)
                SetDialogueLinesInternal(entries[i].Key, entries[i].Value);
        }

        /// <summary>
        /// Builds a DialogueContainer with choice-based flow and registers it by name.
        /// Use this to define custom conversations for this NPC entirely from code.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 custom NPCs no longer need a dialogue database for containers to work; use
        /// <see cref="SetDialogueLines"/> for any keyed lines the container's nodes rely on.
        /// </remarks>
        public void BuildAndRegisterContainer(string containerName, Action<DialogueContainerBuilder> configure)
        {
            if (string.IsNullOrEmpty(containerName) || configure == null)
                return;
            EnsureHandler();
            if (Handler == null)
                return;

            var contBuilder = new DialogueContainerBuilder();
            configure(contBuilder);
            var container = contBuilder.Build(containerName);

#if MONOMELON
            var list = dialogueContainersField?.GetValue(Handler) as List<S1Dialogue.Conversation>;
#else
            var list = Handler.dialogueContainers;
#endif
            if (list != null)
            {
                int idx = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    if (item != null && item.name == containerName)
                    {
                        idx = i;
                        break;
                    }
                }
                if (idx >= 0)
                    list[idx] = container;
                else
                    list.Add(container);
            }
        }

        /// <summary>
        /// When the player interacts with this NPC, force using the named container for the next dialogue.
        /// Returns true if the container was found and applied.
        /// </summary>
        public bool UseContainerOnInteract(string containerName)
        {
            if (string.IsNullOrEmpty(containerName))
                return false;
            EnsureHandler();
            if (Handler == null)
                return false;

#if MONOMELON
            var list = dialogueContainersField?.GetValue(Handler) as List<S1Dialogue.Conversation>;
#else
            var list = Handler.dialogueContainers;
#endif
            if (list == null)
                return false;
            S1Dialogue.Conversation? container = null;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item != null && item.name == containerName)
                {
                    container = item;
                    break;
                }
            }
            if (container == null)
                return false;

            var controller = Handler.GetComponent<S1Dialogue.DialogueController>();
            if (controller == null)
                return false;

            controller.SetOverrideContainer(container);
            return true;
        }

        /// <summary>
        /// When the player interacts with this NPC, force using the named container once for the next dialogue.
        /// After the conversation begins, the override is automatically cleared so subsequent interactions use normal flow.
        /// Returns true if the container was found and applied.
        /// </summary>
        public bool UseContainerOnInteractOnce(string containerName)
        {
            if (string.IsNullOrEmpty(containerName))
                return false;
            EnsureHandler();
            if (Handler == null)
                return false;

#if MONOMELON
            var list = dialogueContainersField?.GetValue(Handler) as List<S1Dialogue.Conversation>;
#else
            var list = Handler.dialogueContainers;
#endif
            if (list == null)
                return false;
            S1Dialogue.Conversation? container = null;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item != null && item.name == containerName)
                {
                    container = item;
                    break;
                }
            }
            if (container == null)
                return false;

            var controller = Handler.GetComponent<S1Dialogue.DialogueController>();
            if (controller == null)
                return false;

            controller.SetOverrideContainer(container);

            // Clear the override as soon as the conversation actually starts
            void ClearOnce()
            {
                try { controller.ClearOverrideContainer(); } catch { }
                try { global::S1API.Utils.EventHelper.RemoveListener((System.Action)ClearOnce, Handler.onConversationStart); } catch { }
            }
            try { global::S1API.Utils.EventHelper.AddSceneListener((System.Action)ClearOnce, Handler.onConversationStart); } catch { }

            return true;
        }

        /// <summary>
        /// Immediately navigates this NPC's dialogue to a specific container and entry node.
        /// Returns true on success.
        /// </summary>
        public bool JumpTo(string containerName, string entryNodeLabel, bool enableBehaviour = false)
        {
            if (string.IsNullOrEmpty(containerName) || string.IsNullOrEmpty(entryNodeLabel))
                return false;
            EnsureHandler();
            if (Handler == null)
                return false;
#if MONOMELON
            var list = dialogueContainersField?.GetValue(Handler) as List<S1Dialogue.Conversation>;
#else
            var list = Handler.dialogueContainers;
#endif
            if (list == null)
                return false;
            S1Dialogue.Conversation? container = null;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item != null && item.name == containerName)
                {
                    container = item;
                    break;
                }
            }
            if (container == null)
                return false;
            return StartDialogueCompat(container, enableBehaviour, entryNodeLabel);
        }

        private void Internal_OnChoice(string choiceLabel)
        {
            _choiceCallbacks.Invoke(choiceLabel);
        }

        private void Internal_OnNode(string nodeLabel)
        {
            _nodeCallbacks.Invoke(nodeLabel);
        }

        private void Internal_OnConversationStart()
        {
            _conversationStartCallbacks.InvokeAll();
        }

        private void Internal_OnDialogueEnded()
        {
            _dialogueEndedCallbacks.InvokeAll();
        }

        private NativeAction? CreateDialogueEndedDispatcher()
        {
#if IL2CPPMELON
            return DelegateSupport.ConvertDelegate<NativeAction>(global::S1API.Internal.Lifecycle.SceneReferences.Relay(Internal_OnDialogueEnded));
#else
            return Internal_OnDialogueEnded;
#endif
        }

        private void RemoveEventHooks()
        {
            var handler = _hookedHandler;
            var dialogueEndedDispatcher = _nativeDialogueEndedDispatcher;

            _hookedHandler = null;
            _nativeDialogueEndedDispatcher = null;

            if (handler == null)
                return;

            try { global::S1API.Utils.EventHelper.RemoveListener(Internal_OnChoice, handler.onDialogueChoiceChosen); } catch { }
            try { global::S1API.Utils.EventHelper.RemoveListener(Internal_OnNode, handler.onDialogueNodeDisplayed); } catch { }
            try { global::S1API.Utils.EventHelper.RemoveListener(Internal_OnConversationStart, handler.onConversationStart); } catch { }
            if (dialogueEndedDispatcher != null)
            {
                try { handler.OnDialogueEnd -= dialogueEndedDispatcher; } catch { }
            }
        }

#if MONOMELON
        private FieldInfo dialogueContainersField = typeof(S1Dialogue.DialogueHandler).GetField("dialogueContainers", BindingFlags.NonPublic | BindingFlags.Instance);
#else
        // In IL2CPP, dialogueContainers is a property, not a field
#endif
        private readonly NPCDialogueCallbackRegistry _choiceCallbacks = new NPCDialogueCallbackRegistry();
        private readonly NPCDialogueCallbackRegistry _nodeCallbacks = new NPCDialogueCallbackRegistry();
        private readonly NPCDialogueCallbackRegistry _conversationStartCallbacks = new NPCDialogueCallbackRegistry();
        private readonly NPCDialogueCallbackRegistry _dialogueEndedCallbacks = new NPCDialogueCallbackRegistry();
        private S1Dialogue.DialogueHandler? _hookedHandler;
        private NativeAction? _nativeDialogueEndedDispatcher;
        private static bool _overrideTextWarned;
        private static readonly Log Logger = new Log("NPCDialogue");

        private bool StartDialogueCompat(string containerName, bool enableBehaviour = true, string entryNodeLabel = "ENTRY")
        {
            if (Handler == null || string.IsNullOrEmpty(containerName))
                return false;

            Handler.StartDialogue(containerName, enableBehaviour, entryNodeLabel);
            return true;
        }

        private bool StartDialogueCompat(S1Dialogue.Conversation container, bool enableBehaviour = true, string entryNodeLabel = "ENTRY")
        {
            if (Handler == null || container == null)
                return false;

            Handler.StartDialogue(container, enableBehaviour, entryNodeLabel);
            return true;
        }
    }
}
