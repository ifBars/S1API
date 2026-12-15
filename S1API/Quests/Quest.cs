#if (IL2CPPMELON)
using S1Localization = Il2CppScheduleOne.Localization;
using S1Quests = Il2CppScheduleOne.Quests;
using S1Dev = Il2CppScheduleOne.DevUtilities;
using S1Map = Il2CppScheduleOne.Map;
using S1Data = Il2CppScheduleOne.Persistence.Datas;
using S1Contacts = Il2CppScheduleOne.UI.Phone.ContactsApp;
#elif MONOMELON
using S1Localization = ScheduleOne.Localization;
using S1Quests = ScheduleOne.Quests;
using S1Dev = ScheduleOne.DevUtilities;
using S1Map = ScheduleOne.Map;
using S1Data = ScheduleOne.Persistence.Datas;
using S1Contacts = ScheduleOne.UI.Phone.ContactsApp;
#endif

#if MONOMELON
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
#elif IL2CPPMELON
using Il2CppSystem.Collections;
using Il2CppSystem.Collections.Generic;
#endif

using System;
using System.IO;
using MelonLoader;
using S1API.Entities;
using S1API.Internal.Abstraction;
using S1API.Internal.Localization;
using S1API.Internal.Map;
using S1API.Internal.Utils;
using S1API.Quests.Constants;
using S1API.Saveables;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace S1API.Quests
{
    /// <summary>
    /// An abstract class intended to be derived from for creating custom quests in the game.
    /// </summary>
    /// <remarks>
    /// To create a quest, you must use <see cref="QuestManager.CreateQuest{T}(string?)"/> to instantiate your quest.
    /// </remarks>
    /// <seealso cref="Saveable.RequestGameSave(bool)"/>
    public abstract class Quest : Saveable
    {
        /// <summary>
        /// The title of the quest to display for the player.
        /// </summary>
        protected abstract string Title { get; }

        /// <summary>
        /// The description provided to the player.
        /// </summary>
        protected abstract string Description { get; }

        /// <summary>
        /// Whether to automatically begin the quest once instanced.
        /// NOTE: If this is false, you must manually `.Begin()` this quest.
        /// </summary>
        protected virtual bool AutoBegin => true;

        /// <summary>
        /// The current quest state for this quest
        /// </summary>
        protected QuestState QuestState => (QuestState)S1Quest.State;
        
        /// <summary>
        /// A list of all quest entries added to this quest.
        /// </summary>
        public readonly System.Collections.Generic.List<QuestEntry> QuestEntries = new System.Collections.Generic.List<QuestEntry>();

        [SaveableField("QuestData")]
        private readonly QuestData _questData;

        internal string? SaveFolder => GetSaveFolderName(S1Quest);

        /// <summary>
        /// INTERNAL: Folder name for this quest's S1API sidecar data. Game 0.4.8 removed <c>Quest.SaveFolderName</c>;
        /// this keeps the 0.4.7 name (<c>Quest_</c> plus the first six GUID characters) so existing saves resolve.
        /// </summary>
        internal static string GetSaveFolderName(S1Quests.Quest quest) =>
            "Quest_" + quest.GUID.ToString().Substring(0, 6);

        /// <summary>
        /// INTERNAL: Creates empty localized title and description holders on a native quest where missing.
        /// </summary>
        /// <remarks>
        /// Game 0.4.8's <c>Quest.Awake</c> subscribes to the serialized <c>_localizedTitle</c> without a null check,
        /// and <c>AddComponent</c> leaves both text fields null, so they must be filled before the quest's
        /// GameObject is activated. The empty holders match what the game's own <c>SetTitleReplacement</c> creates.
        /// </remarks>
        internal static void EnsureLocalizedText(S1Quests.Quest quest)
        {
#if IL2CPPMELON
            if (quest._localizedTitle is null)
                quest._localizedTitle = new S1Localization.SmartLocalizedString();
            if (quest._localizedDescription is null)
                quest._localizedDescription = new S1Localization.SmartLocalizedString();
#else
            foreach (string fieldName in new[] { "_localizedTitle", "_localizedDescription" })
            {
                FieldInfo field = AccessTools.Field(typeof(S1Quests.Quest), fieldName)
                    ?? throw new MissingFieldException(typeof(S1Quests.Quest).FullName, fieldName);
                if (field.GetValue(quest) is null)
                    field.SetValue(quest, new S1Localization.SmartLocalizedString());
            }
#endif
        }
        /// <summary>
        /// Optional icon sprite to display for the quest.
        /// Override to use a custom icon loaded at runtime (e.g., from a file).
        /// protected override Sprite? QuestIcon => ImageUtils.LoadImage("icon.png");
        /// </summary>
        protected virtual Sprite? QuestIcon => null;

        internal readonly S1Quests.Quest S1Quest;
        private readonly GameObject _gameObject;

        /// <summary>
        /// INTERNAL: Public constructor used for instancing the quest.
        /// </summary>
        public Quest()
        {
            _questData = new QuestData(GetType().Name);

            _gameObject = new GameObject("Quest");
            // Game 0.4.8's Quest.Awake dereferences serialized text that AddComponent leaves null. Keep the object
            // inactive so Awake waits until that text exists.
            _gameObject.SetActive(false);
            S1Quest = _gameObject.AddComponent<S1Quests.Quest>();
            EnsureLocalizedText(S1Quest);
            _gameObject.SetActive(true);
            S1Quest.StaticGUID = string.Empty;
#if MONOMELON
            FieldInfo titleField = AccessTools.Field(typeof(S1Quests.Quest), "title");
            titleField.SetValue(S1Quest, Title);
#elif IL2CPPMELON
            S1Quest.title = Title;
#endif
            // Game 0.4.8 resolves quest text through Unity Localization; S1API quests supply plain strings.
            TextOverrides.Set(S1Quest, TextOverrides.Slot.Name, Title);
            TextOverrides.Set(S1Quest, TextOverrides.Slot.Description, Description);
            S1Quest.onActiveState = new UnityEvent();
            S1Quest.onComplete = new UnityEvent();
            S1Quest.onInitialComplete = new UnityEvent();
            S1Quest.onQuestBegin = new UnityEvent();
            S1Quest.onQuestEnd = new UnityEvent<S1Quests.EQuestState>();
            S1Quest.onTrackChange = new UnityEvent<bool>();
            S1Quest.TrackOnBegin = true;
            S1Quest.AutoCompleteOnAllEntriesComplete = true;
#if MONOMELON
            FieldInfo autoInitField = AccessTools.Field(typeof(S1Quests.Quest), "autoInitialize");
            autoInitField.SetValue(S1Quest, false);
#elif IL2CPPMELON
            S1Quest.autoInitialize = false;
#endif

            // Setup quest icon prefab
            GameObject iconPrefabObject = new GameObject("IconPrefab",
                CrossType.Of<RectTransform>(),
                CrossType.Of<CanvasRenderer>(),
                CrossType.Of<Image>()
            );
            iconPrefabObject.transform.SetParent(_gameObject.transform);
            Image iconImage = iconPrefabObject.GetComponent<Image>();
            iconImage.sprite = QuestIcon ?? S1Dev.PlayerSingleton<S1Contacts.ContactsApp>.Instance.AppIcon;
            S1Quest.IconPrefab = iconPrefabObject.GetComponent<RectTransform>();

            // Setup UI for POI prefab
            var uiPrefabObject = new GameObject("PoIUIPrefab",
                CrossType.Of<RectTransform>(),
                CrossType.Of<CanvasRenderer>(),
                CrossType.Of<EventTrigger>(),
                CrossType.Of<Button>()
            );
            uiPrefabObject.transform.SetParent(_gameObject.transform);

            var labelObject = new GameObject("MainLabel",
                CrossType.Of<RectTransform>(),
                CrossType.Of<CanvasRenderer>(),
                CrossType.Of<Text>()
            );
            labelObject.transform.SetParent(uiPrefabObject.transform);

            var iconContainerObject = new GameObject("IconContainer",
                CrossType.Of<RectTransform>(),
                CrossType.Of<CanvasRenderer>(),
                CrossType.Of<Image>()
            );
            iconContainerObject.transform.SetParent(uiPrefabObject.transform);
            Image poiIconImage = iconContainerObject.GetComponent<Image>();
            poiIconImage.sprite = QuestIcon ?? S1Dev.PlayerSingleton<S1Contacts.ContactsApp>.Instance.AppIcon;
            RectTransform iconRectTransform = poiIconImage.GetComponent<RectTransform>();
            iconRectTransform.sizeDelta = new Vector2(20, 20);

            // Setup POI prefab
            GameObject poiPrefabObject = new GameObject("POIPrefab");
            poiPrefabObject.SetActive(false);
            poiPrefabObject.transform.SetParent(_gameObject.transform);
            S1Map.POI poi = poiPrefabObject.AddComponent<S1Map.POI>();
            PoiAccess.SetDefaultMainText(poi, "Did it work?");
            PoiAccess.SetUIPrefab(poi, uiPrefabObject);
            S1Quest.PoIPrefab = poiPrefabObject;

            S1Quest.onQuestEnd.AddListener((UnityAction<S1Quests.EQuestState>)OnQuestEnded);
        }

        /// <summary>
        /// INTERNAL: Delayed initialization of the quest.
        /// This allows the base game to get things setup beforehand.
        /// </summary>
        internal override void CreateInternal()
        {
            base.CreateInternal();

            // Initialize the quest
            S1Quest.InitializeQuest(S1Quest.StaticGUID ?? string.Empty);

            if (AutoBegin)
                S1Quest?.Begin();
        }

        internal override void SaveInternal(string folderPath, ref List<string> extraSaveables)
        {
            string questDataPath = Path.Combine(folderPath, GetSaveFolderName(S1Quest));
            if (!Directory.Exists(questDataPath))
                Directory.CreateDirectory(questDataPath);

            base.SaveInternal(questDataPath, ref extraSaveables);
        }

        /// <summary>
        /// INTERNAL: Called when the quest ends
        /// </summary>
        /// <param name="questState">The state it ended in.</param>
        internal void OnQuestEnded(S1Quests.EQuestState questState)
        {
            // Fire OnFail event if quest failed
            if (questState == S1Quests.EQuestState.Failed)
            {
                OnFail?.Invoke();
            }
            
            // Cleanup our quest in the API manager as well as game quests list
            S1Quests.Quest.Quests.Remove(S1Quest);
            QuestManager.Quests.Remove(this);
        }

        /// <summary>
        /// Adds a new quest entry to the quest.
        /// </summary>
        /// <param name="title">The title for the quest entry.</param>
        /// <param name="poiPosition">A position for the point-of-interest, if applicable.</param>
        /// <returns>A reference to the quest entry</returns>
        protected QuestEntry AddEntry(string title, Vector3? poiPosition = null)
        {
            QuestEntry questEntry = CreateEntry(title);
            if (poiPosition != null)
            {
                questEntry.POIPosition = poiPosition.Value;
            }

            return questEntry;
        }

        /// <summary>
        /// Adds a new quest entry to the quest with an NPC as the POI location.
        /// The POI marker will automatically update when the NPC moves.
        /// </summary>
        /// <param name="title">The title for the quest entry.</param>
        /// <param name="npc">The NPC to use as the POI location.</param>
        /// <returns>A reference to the quest entry</returns>
        protected QuestEntry AddEntry(string title, NPC npc)
        {
            if (npc == null)
                throw new ArgumentNullException(nameof(npc));

            QuestEntry questEntry = CreateEntry(title);
            questEntry.SetPOIToNPC(npc);
            return questEntry;
        }

        private QuestEntry CreateEntry(string title)
        {
            var questEntryObject = new GameObject($"QuestEntry");
            questEntryObject.transform.SetParent(_gameObject?.transform);

            S1Quests.QuestEntry s1QuestEntry = questEntryObject.AddComponent<S1Quests.QuestEntry>();
            s1QuestEntry.PoILocation = null;
            s1QuestEntry.AutoCreatePoI = false;
            s1QuestEntry.AutoUpdatePoILocation = false;
            S1Quest.Entries.Add(s1QuestEntry);

            QuestEntry questEntry = new QuestEntry(s1QuestEntry)
            {
                Title = title
            };
            QuestEntries.Add(questEntry);
            return questEntry;
        }

        /// <summary>
        /// An action called once a quest has been completed.
        /// </summary>
        public event Action OnComplete
        {
            add => global::S1API.Utils.EventHelper.AddListener(value, S1Quest.onComplete);
            remove => global::S1API.Utils.EventHelper.RemoveListener(value, S1Quest.onComplete);
        }

        /// <summary>
        /// An action called once a quest has been failed.
        /// </summary>
        public event Action? OnFail;

        /// <summary>
        /// Starts the quest for the save file.
        /// </summary>
        public void Begin() => S1Quest?.Begin();

        /// <summary>
        /// Cancels the quest for the save file.
        /// </summary>
        public void Cancel() => S1Quest?.Cancel();

        /// <summary>
        /// Expires the quest for the save file.
        /// </summary>
        public void Expire() => S1Quest?.Expire();

        /// <summary>
        /// Fails the quest for the save file.
        /// </summary>
        public void Fail() => S1Quest?.Fail();

        /// <summary>
        /// Completes the quest for the save file.
        /// </summary>
        public void Complete() => S1Quest?.Complete();

        /// <summary>
        /// Ends the quest for the save file.
        /// NOTE: This is done upon completion of the entries by default.
        /// </summary>
        public void End() => S1Quest?.End();
    }
}
