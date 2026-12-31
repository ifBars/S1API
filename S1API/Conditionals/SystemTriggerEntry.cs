using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Quests = Il2CppScheduleOne.Quests;
using S1Variables = Il2CppScheduleOne.Variables;
using static Il2CppScheduleOne.Quests.QuestManager;
#elif MONOMELON
using S1Quests = ScheduleOne.Quests;
using S1Variables = ScheduleOne.Variables;
using static ScheduleOne.Quests.QuestManager;
#endif

using System;
using S1API.Internal.Abstraction;
using S1API.Internal.Utils;
using S1API.PhoneCalls.Constants;
using S1API.Quests;
using S1API.Quests.Constants;

namespace S1API.Conditions
{
    /// <summary>
    /// Wraps an in-game system trigger that evaluates configured
    /// conditions and applies variable or quest state setters.
    /// Exposes events for evaluation pass/fail.
    /// </summary>
    public class SystemTriggerEntry
    {
        /// <summary>
        /// INTERNAL: The stored reference to the system trigger in-game.
        /// </summary>
        internal readonly S1Quests.SystemTrigger S1SystemTrigger;

        /// <summary>
        /// Gets the game's system trigger that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game system trigger.</returns>
        [DirectGameAccess]
        public S1Quests.SystemTrigger ToS1() =>
            this.S1SystemTrigger;

        /// <summary>
        /// An action called when the <see cref="S1Quests.SystemTrigger.Conditions"/> is true
        /// </summary>
        public event Action OnEvaluateTrue
        {
            add => global::S1API.Utils.EventHelper.AddSceneListener(value, S1SystemTrigger.onEvaluateTrue);
            remove => global::S1API.Utils.EventHelper.RemoveListener(value, S1SystemTrigger.onEvaluateTrue);
        }

        /// <summary>
        /// An action called when the <see cref="S1Quests.SystemTrigger.Conditions"/> is false
        /// </summary>
        public event Action OnEvaluateFalse
        {
            add => global::S1API.Utils.EventHelper.AddSceneListener(value, S1SystemTrigger.onEvaluateFalse);
            remove => global::S1API.Utils.EventHelper.RemoveListener(value, S1SystemTrigger.onEvaluateFalse);
        }

        /// <summary>
        /// INTERNAL: Creates a system trigger from an in-game system trigger instance.
        /// </summary>
        /// <param name="systemTrigger"></param>
        internal SystemTriggerEntry(S1Quests.SystemTrigger systemTrigger)
        {
            S1SystemTrigger = systemTrigger;

            // Set any null values, blame runtime coding setting all of these items to null :/
            S1SystemTrigger.Conditions = new S1Variables.Conditions();
            S1SystemTrigger.Conditions.ConditionList ??= Array.Empty<S1Variables.Condition>();
            S1SystemTrigger.Conditions.QuestConditionList ??= Array.Empty<S1Variables.QuestCondition>();

            S1SystemTrigger.onEvaluateTrueVariableSetters ??= Array.Empty<S1Variables.VariableSetter>();
            S1SystemTrigger.onEvaluateFalseVariableSetters ??= Array.Empty<S1Variables.VariableSetter>();

            S1SystemTrigger.onEvaluateTrueQuestSetters ??= Array.Empty<S1Quests.QuestStateSetter>();
            S1SystemTrigger.onEvaluateFalseQuestSetters ??= Array.Empty<S1Quests.QuestStateSetter>();
        }

        /// <summary>
        /// Creates a <see cref="S1Variables.VariableSetter"/> instance
        /// </summary>
        /// <param name="evaluation">The condition to use</param>
        /// <param name="variableName">The variable to use</param>
        /// <param name="newValue">The new value for this variable</param>
        public void AddVariableSetter(EvaluationType evaluation, string variableName, string newValue)
        {
            S1Variables.VariableSetter variableSetter = new S1Variables.VariableSetter
            {
                VariableName = variableName,
                NewValue = newValue
            };

            switch (evaluation)
            {
                case EvaluationType.PassOnTrue:
                    S1SystemTrigger.onEvaluateTrueVariableSetters = S1SystemTrigger.onEvaluateTrueVariableSetters.AddItemToArray(variableSetter);
                    break;
                case EvaluationType.PassOnFalse:
                    S1SystemTrigger.onEvaluateFalseVariableSetters = S1SystemTrigger.onEvaluateFalseVariableSetters.AddItemToArray(variableSetter);
                    break;
            }
        }

        /// <summary>
        /// Creates a <see cref="S1Quests.QuestStateSetter"/> instance
        /// </summary>
        /// <param name="evaluation">The condition to use</param>
        /// <param name="questData">The <see cref="Quest"/> instance to use for this condition</param>
        /// <param name="questAction">(Optional) The state of the quest</param>
        /// <param name="questEntryState">(Optional) The state of the quest entry</param>
        public void AddQuestSetter(EvaluationType evaluation, Quest questData,
            QuestAction? questAction = null, Tuple<int, QuestState>? questEntryState = null)
        {
            S1Quests.QuestStateSetter questStateSetter = new S1Quests.QuestStateSetter
            {
                // Native QuestStateSetter resolves quests by EnglishTitle (S1API quests return their plain title).
                QuestName = questData.S1Quest.EnglishTitle,
            };

            if (questAction.HasValue)
            {
                questStateSetter.SetQuestState = true;
                questStateSetter.QuestState = (EQuestAction)questAction.Value;
            }

            if (questEntryState != null)
            {
                questStateSetter.SetQuestEntryState = true;
                questStateSetter.QuestEntryIndex = questEntryState.Item1;
                questStateSetter.QuestEntryState = (S1Quests.EQuestState)questEntryState.Item2;
            }

            switch (evaluation)
            {
                case EvaluationType.PassOnTrue:
                    S1SystemTrigger.onEvaluateTrueQuestSetters = S1SystemTrigger.onEvaluateTrueQuestSetters.AddItemToArray(questStateSetter);
                    break;
                case EvaluationType.PassOnFalse:
                    S1SystemTrigger.onEvaluateFalseQuestSetters = S1SystemTrigger.onEvaluateFalseQuestSetters.AddItemToArray(questStateSetter);
                    break;
            }
        }

        /// <summary>
        /// Trigger the conditions for evaluation
        /// </summary>
        public void Trigger() => S1SystemTrigger.Trigger();
    }
}
