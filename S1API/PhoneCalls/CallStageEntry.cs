using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ScriptableObjects = Il2CppScheduleOne.ScriptableObjects;
using S1Quests = Il2CppScheduleOne.Quests;
using S1Variables = Il2CppScheduleOne.Variables;
using LocalizedString = UnityEngine.Localization.LocalizedString;
#elif MONOMELON
using S1ScriptableObjects = ScheduleOne.ScriptableObjects;
using S1Quests = ScheduleOne.Quests;
using S1Variables = ScheduleOne.Variables;
using LocalizedString = UnityEngine.Localization.LocalizedString;
#endif

#if MONOMELON
using System.Collections.Generic;
#elif IL2CPPMELON
using Il2CppSystem.Collections.Generic;
#endif

using System;

using S1API.Conditions;
using S1API.Internal.Phone;
using S1API.Internal.Utils;
using S1API.PhoneCalls.Constants;

namespace S1API.PhoneCalls
{
    /// <summary>
    /// Represents a Stage entry in a call.
    /// </summary>
    public class CallStageEntry
    {
        // ReSharper disable once MemberCanBePrivate.Global
        /// <summary>
        /// INTERNAL: The stored reference to the Stage entry in-game;
        /// </summary>
        internal readonly S1ScriptableObjects.PhoneCallData.Stage S1Stage;

        /// <summary>
        /// Gets the game's phone call stage that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game phone call stage.</returns>
        [DirectGameAccess]
        public S1ScriptableObjects.PhoneCallData.Stage ToS1() =>
            this.S1Stage;

        // ReSharper disable once MemberCanBePrivate.Global
        /// <summary>
        /// INTERNAL: List of system triggers that execute when this call stage starts.
        /// These triggers are executed before the stage text is displayed to the player.
        /// </summary>
        protected readonly System.Collections.Generic.List<SystemTriggerEntry> StartTriggerEntries = new System.Collections.Generic.List<SystemTriggerEntry>();

        // ReSharper disable once MemberCanBePrivate.Global
        /// <summary>
        /// INTERNAL: List of system triggers that execute when this call stage completes.
        /// These triggers are executed after the player has finished reading the stage text.
        /// </summary>
        protected readonly System.Collections.Generic.List<SystemTriggerEntry> DoneTriggerEntries = new System.Collections.Generic.List<SystemTriggerEntry>();

        /// <summary>
        /// INTERNAL: Creates a stage entry from an in-game stage instance.
        /// </summary>
        /// <param name="stage">The underlying game stage instance to wrap.</param>
        internal CallStageEntry(S1ScriptableObjects.PhoneCallData.Stage stage) =>
            S1Stage = stage;

        /// <summary>
        /// The text to display in this Stage
        /// </summary>
        /// <remarks>
        /// The text is shown as given in every game language. Since game 0.4.8 call stages are localized natively, so
        /// S1API keeps this text itself and supplies it when the call screen shows the stage.
        /// </remarks>
        public string Text
        {
            get => _text;
            set
            {
                _text = value;
                S1Stage.LocalizedText ??= new LocalizedString();
                CallStageTexts.Set(S1Stage.LocalizedText, value);
            }
        }

        private string _text = null!;

        /// <summary>
        /// Adds a start trigger to the <see cref="CallStageEntry"/> instance.
        /// </summary>
        /// <param name="triggerType">The <see cref="SystemTriggerType"/> this trigger has to be added to</param>
        /// <returns></returns>
        public SystemTriggerEntry AddSystemTrigger(SystemTriggerType triggerType)
        {
            S1Quests.SystemTrigger originalTrigger = new S1Quests.SystemTrigger();
            SystemTriggerEntry systemTriggerEntry = new SystemTriggerEntry(originalTrigger);

            switch (triggerType)
            {
                case SystemTriggerType.StartTrigger:
                    S1Stage.OnStartTriggers = S1Stage.OnStartTriggers.AddItemToArray(originalTrigger);
                    StartTriggerEntries.Add(systemTriggerEntry);
                    break;
                case SystemTriggerType.DoneTrigger:
                    S1Stage.OnDoneTriggers = S1Stage.OnDoneTriggers.AddItemToArray(originalTrigger);
                    DoneTriggerEntries.Add(systemTriggerEntry);
                    break;
            }

            return systemTriggerEntry;
        }
    }
}
