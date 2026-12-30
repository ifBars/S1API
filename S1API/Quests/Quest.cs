using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Localization = Il2CppScheduleOne.Localization;
using S1Quests = Il2CppScheduleOne.Quests;
using S1Dev = Il2CppScheduleOne.DevUtilities;
using S1Map = Il2CppScheduleOne.Map;
using S1Data = Il2CppScheduleOne.Persistence.Datas;
using S1Contacts = Il2CppScheduleOne.UI.Phone.ContactsApp;
using S1UI = Il2CppScheduleOne;
using S1TMP = Il2CppTMPro;
#elif MONOMELON
using S1Localization = ScheduleOne.Localization;
using S1Quests = ScheduleOne.Quests;
using S1Dev = ScheduleOne.DevUtilities;
using S1Map = ScheduleOne.Map;
using S1Data = ScheduleOne.Persistence.Datas;
using S1Contacts = ScheduleOne.UI.Phone.ContactsApp;
using S1UI = ScheduleOne;
using S1TMP = TMPro;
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
using S1API.Logging;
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
            "Quest_" + quest.GUID.ToString().Substring(0, SaveFolderGuidLength);

        /// <summary>
        /// INTERNAL: How many GUID characters tell quests apart in a save. Active quests must differ in them.
        /// </summary>
        internal const int SaveFolderGuidLength = 6;

        /// <summary>
        /// INTERNAL: Creates empty localized title and description holders on <see cref="S1Quest"/> where missing.
        /// </summary>
        /// <remarks>
        /// Game 0.4.8's <c>Quest.Awake</c> subscribes to the serialized <c>_localizedTitle</c> without a null check,
        /// and <c>AddComponent</c> leaves both text fields null, so they must be filled before the quest's
        /// GameObject is activated. The empty holders match what the game's own <c>SetTitleReplacement</c> creates.
        /// </remarks>
        internal void EnsureLocalizedText()
        {
#if IL2CPPMELON
            if (S1Quest._localizedTitle is null)
                S1Quest._localizedTitle = new S1Localization.SmartLocalizedString();
            if (S1Quest._localizedDescription is null)
                S1Quest._localizedDescription = new S1Localization.SmartLocalizedString();
#else
            foreach (string fieldName in new[] { "_localizedTitle", "_localizedDescription" })
            {
                FieldInfo field = GetLocalizedTextField(fieldName);
                if (field.GetValue(S1Quest) is null)
                    field.SetValue(S1Quest, new S1Localization.SmartLocalizedString());
            }
#endif
        }

        /// <summary>
        /// INTERNAL: Stores the plain title and description in <see cref="S1Quest"/>'s localized text holders.
        /// </summary>
        /// <remarks>
        /// The display getter patches do not cover IL2CPP: game 0.4.8 inlines <c>Quest.DisplayTitle</c> into the quest
        /// HUD and journal, so they read the holder directly. Call after <see cref="EnsureLocalizedText"/>.
        /// </remarks>
        internal void WritePlainText(string title, string description)
        {
#if IL2CPPMELON
            PlainLocalizedText.Write(S1Quest._localizedTitle, title);
            PlainLocalizedText.Write(S1Quest._localizedDescription, description);
#else
            PlainLocalizedText.Write(
                GetLocalizedTextField("_localizedTitle").GetValue(S1Quest) as S1Localization.SmartLocalizedString, title);
            PlainLocalizedText.Write(
                GetLocalizedTextField("_localizedDescription").GetValue(S1Quest) as S1Localization.SmartLocalizedString, description);
#endif
        }

        /// <summary>
        /// INTERNAL: Gives the title holder a localized source, which game 0.4.8's <c>Quest.GetQuest</c> reads for
        /// every listed quest.
        /// </summary>
        /// <remarks>
        /// Without a source the game's lookup throws as soon as an S1API quest is listed. The source borrows the string
        /// table of one of the game's quests and names a key that table does not have. Call after <c>Awake</c>, which
        /// would otherwise subscribe to the source and replace the plain text.
        /// </remarks>
        private void GiveTitleSource(string title)
        {
#if MONOMELON
            FieldInfo? sourceField = AccessTools.Field(typeof(S1Localization.SmartLocalizedString), "_stringSource");
            FieldInfo titleField = GetLocalizedTextField("_localizedTitle");
            object? holder = titleField.GetValue(S1Quest);
            if (sourceField == null || holder == null || sourceField.GetValue(holder) != null)
                return;
#else
            var holder = S1Quest._localizedTitle;
            if (holder is null || !(holder._stringSource is null))
                return;
#endif
            foreach (S1Quests.Quest other in S1Quests.Quest.Quests)
            {
                if (other == null || other == S1Quest)
                    continue;
#if MONOMELON
                object? otherHolder = titleField.GetValue(other);
                if (otherHolder == null ||
                    sourceField.GetValue(otherHolder) is not UnityEngine.Localization.LocalizedString source)
                    continue;
#else
                var source = other._localizedTitle?._stringSource;
                if (source is null)
                    continue;
#endif
                var made = new UnityEngine.Localization.LocalizedString();
                made.SetReference(source.TableReference, "S1API.Quest." + title);
#if MONOMELON
                sourceField.SetValue(holder, made);
#else
                holder._stringSource = made;
#endif
                return;
            }

            Logger.Warning($"No string table found for quest '{title}'; the game's quest lookup by name may fail.");
        }

#if MONOMELON
        private static FieldInfo GetLocalizedTextField(string fieldName) =>
            AccessTools.Field(typeof(S1Quests.Quest), fieldName)
            ?? throw new MissingFieldException(typeof(S1Quests.Quest).FullName, fieldName);
#endif

        /// <summary>
        /// INTERNAL: Whether state changes of <paramref name="quest"/> can be sent to other players.
        /// </summary>
        /// <remarks>
        /// Quest RPCs identify the quest by GUID, which <c>InitializeQuest</c> assigns in the native <c>Quest.Start</c>,
        /// the frame after an S1API quest is created. A state change made before that (a quest begun right after
        /// <see cref="QuestManager.CreateQuest{T}(string?)"/>, or entry states set in a quest constructor) would send
        /// the empty GUID, which no peer can resolve; the host's own RPC handler then logs
        /// <c>Failed to find quest with GUID: 00000000-...</c>. Local state is applied either way.
        /// </remarks>
        internal static bool HasNetworkGuid(S1Quests.Quest? quest) =>
            !(quest is null) && quest.GUID.ToString() != EmptyGuid;

        private static readonly string EmptyGuid = Guid.Empty.ToString();

        private static readonly Log Logger = new Log("Quest");

        /// <summary>
        /// Optional icon sprite to display for the quest.
        /// Override to use a custom icon loaded at runtime (e.g., from a file).
        /// protected override Sprite? QuestIcon => ImageUtils.LoadImage("icon.png");
        /// </summary>
        protected virtual Sprite? QuestIcon => null;

        internal readonly S1Quests.Quest S1Quest;
        private readonly GameObject _gameObject;
        private bool _failRaised;

        /// <summary>
        /// Gets the game's quest object that this quest drives.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game quest.</returns>
        [DirectGameAccess]
        public S1Quests.Quest ToS1() =>
            this.S1Quest;

        /// <summary>
        /// Gets the mod quest that drives a game quest.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Only quests created through S1API are tracked. For a base-game quest use
        /// <see cref="QuestWrapper.FromS1"/>.
        /// </para>
        /// <para>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </para>
        /// </remarks>
        /// <param name="quest">The game quest to look up.</param>
        /// <returns>
        /// The tracked mod quest, or <see langword="null"/> when <paramref name="quest"/> is
        /// <see langword="null"/> or was not created through S1API.
        /// </returns>
        [DirectGameAccess]
        public static Quest? FromS1(S1Quests.Quest? quest)
        {
            if (quest is null)
                return null;

            foreach (Quest tracked in QuestManager.Quests)
            {
                if (tracked.S1Quest == quest)
                    return tracked;
            }

            return null;
        }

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
            EnsureLocalizedText();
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
            WritePlainText(Title, Description);
            GiveTitleSource(Title);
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

            // Setup UI for POI prefab. The layout follows the game's quest marker UI: the native QuestEntry puts the
            // quest's IconPrefab into IconContainer once POI.InitializeUI has run, and the transparent image gives the
            // hover and click handlers InitializeUI wires a raycast target.
            var uiPrefabObject = new GameObject("PoIUIPrefab",
                CrossType.Of<RectTransform>(),
                CrossType.Of<CanvasRenderer>(),
                CrossType.Of<Image>(),
                CrossType.Of<EventTrigger>(),
                CrossType.Of<Button>()
            );
            uiPrefabObject.transform.SetParent(_gameObject.transform);
            uiPrefabObject.GetComponent<RectTransform>().sizeDelta = new Vector2(50f, 50f);
            uiPrefabObject.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            // POI.InitializeUI registers the UI's UIMapItem with the map panel, whose gamepad snapping dereferences it.
            S1UI.UIMapItem mapItem = uiPrefabObject.AddComponent<S1UI.UIMapItem>();
            PoiAccess.SetMapItemButton(mapItem, uiPrefabObject.GetComponent<Button>());

            var iconContainerObject = new GameObject("IconContainer", CrossType.Of<RectTransform>());
            iconContainerObject.transform.SetParent(uiPrefabObject.transform, false);
            iconContainerObject.GetComponent<RectTransform>().sizeDelta = Vector2.zero;

            // Game 0.4.8's POI.InitializeUI reads MainLabel as a TextMeshProUGUI and dereferences it without a check.
            var labelObject = new GameObject("MainLabel",
                CrossType.Of<RectTransform>(),
                CrossType.Of<CanvasRenderer>(),
                CrossType.Of<S1TMP.TextMeshProUGUI>()
            );
            labelObject.transform.SetParent(uiPrefabObject.transform, false);
            ConfigurePoiLabel(labelObject.GetComponent<S1TMP.TextMeshProUGUI>());

            // Setup POI prefab
            GameObject poiPrefabObject = new GameObject("POIPrefab");
            poiPrefabObject.SetActive(false);
            poiPrefabObject.transform.SetParent(_gameObject.transform);
            S1Map.POI poi = poiPrefabObject.AddComponent<S1Map.POI>();
            // QuestEntry.CreatePoI subscribes to OnUICreated when the map UI is created later.
            if (poi.OnUICreated is null)
                poi.OnUICreated = new UnityEvent();
            PoiAccess.SetDefaultMainText(poi, "Did it work?");
            PoiAccess.SetUIPrefab(poi, uiPrefabObject);
            S1Quest.PoIPrefab = poiPrefabObject;

            S1Quest.onActiveState.AddListener((UnityAction)OnQuestActive);
            S1Quest.onQuestEnd.AddListener((UnityAction<S1Quests.EQuestState>)OnQuestEnded);
        }

        /// <summary>
        /// Font of the game's quest marker labels; resolved once, null when the game no longer ships it.
        /// </summary>
        private static S1TMP.TMP_FontAsset? _poiLabelFont;
        private static bool _poiLabelFontResolved;

        /// <summary>
        /// Styles a quest marker label like the game's own quest marker label: smaller text below the icon.
        /// </summary>
        private static void ConfigurePoiLabel(S1TMP.TextMeshProUGUI label)
        {
            S1TMP.TMP_FontAsset? font = GetPoiLabelFont();
            if (!(font is null))
                label.font = font;
            label.fontSize = 32f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 32f;
            label.alignment = S1TMP.TextAlignmentOptions.Top;
            label.overflowMode = S1TMP.TextOverflowModes.Truncate;
            label.color = Color.white;
            label.raycastTarget = false;

            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(500f, 120f);
            rect.anchoredPosition = new Vector2(0f, -46f);
            rect.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        }

        private static S1TMP.TMP_FontAsset? GetPoiLabelFont()
        {
            if (_poiLabelFontResolved)
                return _poiLabelFont;

            _poiLabelFontResolved = true;
            foreach (S1TMP.TMP_FontAsset font in Resources.FindObjectsOfTypeAll<S1TMP.TMP_FontAsset>())
            {
                if (!(font is null) && font.name == "OpenSans-SemiBold SDF")
                {
                    _poiLabelFont = font;
                    break;
                }
            }

            return _poiLabelFont;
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
            if (questState == S1Quests.EQuestState.Failed)
                RaiseFailOnce();
            
            // Cleanup our quest in the API manager as well as game quests list
            S1Quests.Quest.Quests.Remove(S1Quest);
            QuestManager.Quests.Remove(this);
        }

        /// <summary>
        /// INTERNAL: Called when the quest becomes active, also when the game or another player restarts it.
        /// </summary>
        internal void OnQuestActive() => _failRaised = false;

        /// <summary>
        /// INTERNAL: Raises <see cref="OnFail"/> once each time the quest is active. Game Quest.Fail ends the quest, then
        /// ends it again when its own network message arrives.
        /// </summary>
        internal void RaiseFailOnce()
        {
            if (_failRaised)
                return;

            _failRaised = true;
            OnFail?.Invoke();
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
        /// <remarks>
        /// A quest begun before it is initialized (right after <see cref="QuestManager.CreateQuest{T}(string?)"/>)
        /// starts locally and is not sent to other players, since it has no network GUID yet. The same applies to
        /// <see cref="Cancel"/>, <see cref="Expire"/>, <see cref="Fail"/> and <see cref="Complete"/>.
        /// </remarks>
        public void Begin() => S1Quest?.Begin(HasNetworkGuid(S1Quest));

        /// <summary>
        /// Cancels the quest for the save file.
        /// </summary>
        public void Cancel() => S1Quest?.Cancel(HasNetworkGuid(S1Quest));

        /// <summary>
        /// Expires the quest for the save file.
        /// </summary>
        public void Expire() => S1Quest?.Expire(HasNetworkGuid(S1Quest));

        /// <summary>
        /// Fails the quest for the save file.
        /// </summary>
        public void Fail() => S1Quest?.Fail(HasNetworkGuid(S1Quest));

        /// <summary>
        /// Completes the quest for the save file.
        /// </summary>
        public void Complete() => S1Quest?.Complete(HasNetworkGuid(S1Quest));

        /// <summary>
        /// Ends the quest for the save file.
        /// NOTE: This is done upon completion of the entries by default.
        /// </summary>
        public void End() => S1Quest?.End();
    }
}
