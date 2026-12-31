using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Quests = Il2CppScheduleOne.Quests;
#elif MONOMELON
using S1Quests = ScheduleOne.Quests;
#endif

using System;
using System.Collections.Generic;
using S1API.Internal.Abstraction;
using S1API.Internal.Utils;

namespace S1API.Quests
{
    /// <summary>
    /// Wrapper for accessing quests that can handle both custom mod quests and base game quests.
    /// Provides unified access to quest events and properties.
    /// </summary>
    public sealed class QuestWrapper
    {
        private readonly Quest? _modQuest;
        private readonly S1Quests.Quest? _baseGameQuest;
        private readonly bool _isBaseGameQuest;
        private readonly Dictionary<Action, Action<S1Quests.EQuestState>> _failWrapperActions = new Dictionary<Action, Action<S1Quests.EQuestState>>();

        internal QuestWrapper(Quest modQuest)
        {
            _modQuest = modQuest;
            _baseGameQuest = null;
            _isBaseGameQuest = false;
        }

        internal QuestWrapper(S1Quests.Quest baseGameQuest)
        {
            _modQuest = null;
            _baseGameQuest = baseGameQuest;
            _isBaseGameQuest = true;
        }

        /// <summary>
        /// Gets the game's quest that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped base-game quest, or the game quest that a wrapped mod quest drives.</returns>
        [DirectGameAccess]
        public S1Quests.Quest ToS1() =>
            _isBaseGameQuest ? _baseGameQuest! : _modQuest!.S1Quest;

        /// <summary>
        /// Wraps a game quest, whether it is a base-game quest or one created through S1API.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <param name="quest">The game quest to wrap.</param>
        /// <returns>
        /// A new wrapper, or <see langword="null"/> when <paramref name="quest"/> is <see langword="null"/>.
        /// </returns>
        [DirectGameAccess]
        public static QuestWrapper? FromS1(S1Quests.Quest? quest)
        {
            if (quest is null)
                return null;

            Quest? modQuest = Quest.FromS1(quest);
            return modQuest is null ? new QuestWrapper(quest) : new QuestWrapper(modQuest);
        }

        /// <summary>
        /// The quest title.
        /// </summary>
        public string Title => _isBaseGameQuest ? _baseGameQuest!.DisplayTitle : _modQuest!.S1Quest.DisplayTitle;

        /// <summary>
        /// An action called once a quest has been completed.
        /// </summary>
        public event Action OnComplete
        {
            add
            {
                if (_isBaseGameQuest)
                {
                    global::S1API.Utils.EventHelper.AddSceneListener(value, _baseGameQuest!.onComplete);
                }
                else
                {
                    _modQuest!.OnComplete += value;
                }
            }
            remove
            {
                if (_isBaseGameQuest)
                {
                    global::S1API.Utils.EventHelper.RemoveListener(value, _baseGameQuest!.onComplete);
                }
                else
                {
                    _modQuest!.OnComplete -= value;
                }
            }
        }

        /// <summary>
        /// An action called once a quest has been failed.
        /// </summary>
        public event Action OnFail
        {
            add
            {
                if (_isBaseGameQuest)
                {
                    // Create a wrapper action that checks if state is Failed
                    Action<S1Quests.EQuestState> wrapper = (state) =>
                    {
                        if (state == S1Quests.EQuestState.Failed)
                        {
                            value?.Invoke();
                        }
                    };
                    
                    // Store the mapping so we can remove it later
                    _failWrapperActions[value] = wrapper;
                    
                    // Subscribe to onQuestEnd
                    global::S1API.Utils.EventHelper.AddSceneListener(wrapper, _baseGameQuest!.onQuestEnd);
                }
                else
                {
                    _modQuest!.OnFail += value;
                }
            }
            remove
            {
                if (_isBaseGameQuest)
                {
                    // Retrieve and remove the wrapper action
                    if (_failWrapperActions.TryGetValue(value, out var wrapper))
                    {
                        global::S1API.Utils.EventHelper.RemoveListener(wrapper, _baseGameQuest!.onQuestEnd);
                        _failWrapperActions.Remove(value);
                    }
                }
                else
                {
                    _modQuest!.OnFail -= value;
                }
            }
        }

        /// <summary>
        /// Gets the quest entries for this quest.
        /// </summary>
        public System.Collections.Generic.List<QuestEntry> QuestEntries
        {
            get
            {
                if (_isBaseGameQuest)
                {
                    var entries = new System.Collections.Generic.List<QuestEntry>();
                    if (_baseGameQuest!.Entries != null)
                    {
                        foreach (var entry in _baseGameQuest.Entries)
                        {
                            entries.Add(new QuestEntry(entry));
                        }
                    }
                    return entries;
                }
                else
                {
                    return _modQuest!.QuestEntries;
                }
            }
        }
    }
}

