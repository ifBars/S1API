using System;
using System.Linq;
using System.Reflection;
using S1API.Logging;
using S1API.Quests.Identifiers;

#if (IL2CPPMELON)
using S1Quests = Il2CppScheduleOne.Quests;
#elif MONOMELON
using S1Quests = ScheduleOne.Quests;
#endif

namespace S1API.Quests
{
    /// <summary>
    /// Provided management of quests across the game.
    /// </summary>
    public static class QuestManager
    {
        /// <summary>
        /// INTERNAL: Tracking of all custom quests.
        /// </summary>
        internal static readonly System.Collections.Generic.List<Quest> Quests = new System.Collections.Generic.List<Quest>();

        /// <summary>
        /// INTERNAL: Every quest created in this scene, including ended ones, that has not been told it was destroyed.
        /// </summary>
        private static readonly System.Collections.Generic.List<Quest> AwaitingDestroy = new System.Collections.Generic.List<Quest>();

        private static readonly Log Logger = new Log("QuestManager");

        /// <summary>
        /// Creates a new quest for the player to complete from your custom quest class.
        /// </summary>
        /// <param name="guid">
        /// The unique identifier for this quest, as a GUID string. A random GUID is assigned by default, and when the
        /// value is not a valid GUID or its first six characters match those of another active quest, because saves tell
        /// quests apart by them.
        /// </param>
        /// <typeparam name="T">Your custom quest class that derived from <see cref="Quest"/>.</typeparam>
        /// <returns>The instance of your quest.</returns>
        public static Quest CreateQuest<T>(string? guid = null) where T : Quest =>
            CreateQuest(typeof(T), guid);

        /// <summary>
        /// Creates a new quest for the player to complete from your custom quest class.
        /// </summary>
        /// <param name="questType">Your custom quest class that derived from <see cref="Quest"/>.</param>
        /// <param name="guid">
        /// The unique identifier for this quest, as a GUID string. A random GUID is assigned by default, and when the
        /// value is not a valid GUID or its first six characters match those of another active quest, because saves tell
        /// quests apart by them.
        /// </param>
        /// <returns>The instance of your quest.</returns>
        public static Quest CreateQuest(Type questType, string? guid = null)
        {
            Quest? quest = (Quest)Activator.CreateInstance(questType)!;
            if (quest == null)
                throw new Exception($"Unable to create quest instance of {questType.FullName}!");

            if (!string.IsNullOrEmpty(guid))
            {
                string? resolved = ResolveGuid(guid, Quests.Select(x => x.S1Quest.StaticGUID));
                if (resolved != null)
                    quest.S1Quest.StaticGUID = resolved;
                else
                    Logger.Warning($"Quest '{questType.FullName}' gets a random GUID: '{guid}' is not a valid GUID, or its first {Quest.SaveFolderGuidLength} characters match another active quest's.");
            }

            Quests.Add(quest);
            AwaitingDestroy.Add(quest);
            return quest;
        }

        /// <summary>
        /// INTERNAL: The GUID in the format the game uses, or null when it is invalid or would share a save folder with
        /// one in use.
        /// </summary>
        internal static string? ResolveGuid(string guid, System.Collections.Generic.IEnumerable<string?> inUse)
        {
            if (!Guid.TryParse(guid, out Guid parsed) || parsed == Guid.Empty)
                return null;

            string normalized = parsed.ToString();
            string savedPart = normalized.Substring(0, Quest.SaveFolderGuidLength);
            return inUse.Any(other => other != null && other.StartsWith(savedPart, StringComparison.OrdinalIgnoreCase))
                ? null
                : normalized;
        }

        /// <summary>
        /// INTERNAL: Forgets all quests when their scene goes away, after telling each one it was destroyed. Ended quests
        /// are told here too, because the game ends a quest before it raises its completion events.
        /// </summary>
        internal static void DestroyAll()
        {
            if (!DrainAll(AwaitingDestroy, quest => quest.NotifyDestroyed()))
                Logger.Warning("A quest keeps creating quests in OnDestroyed; the last ones were dropped without being told.");

            Quests.Clear();
        }

        /// <summary>
        /// INTERNAL: Empties a list through a callback that may add to it again.
        /// </summary>
        /// <returns>False when the callback still added items after several rounds; those are dropped.</returns>
        internal static bool DrainAll<T>(System.Collections.Generic.List<T> pending, Action<T> notify)
        {
            for (int round = 0; round < 5 && pending.Count > 0; round++)
            {
                T[] batch = pending.ToArray();
                pending.Clear();
                foreach (T item in batch)
                    notify(item);
            }

            bool drained = pending.Count == 0;
            pending.Clear();
            return drained;
        }

        /// <summary>
        /// Returns a <see cref="Quest"/> instance by the Quest GUID
        /// </summary>
        /// <param name="guid">The unique identifier to use for searching this quest</param>
        /// <returns>The quest instance</returns>
        public static Quest? GetQuestByGuid(string guid)
        {
            string wanted = Guid.TryParse(guid, out Guid parsed) ? parsed.ToString() : guid;
            return Quests.FirstOrDefault(x => string.Equals(x.S1Quest.StaticGUID, wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Returns a <see cref="Quest"/> instance by the Quest Name.
        /// Searches custom mod quests only. For base game quests, use <see cref="GetBaseGameQuestByName"/>.
        /// </summary>
        /// <param name="questName">The quest title to use for searching this quest</param>
        /// <returns>The quest instance, or null if not found</returns>
        public static Quest? GetQuestByName(string questName)
        {
            return Quests.FirstOrDefault(x => x.S1Quest.DisplayTitle == questName);
        }

        /// <summary>
        /// Returns a base game quest by its title.
        /// Base game quests cannot be wrapped as S1API.Quest instances, so this returns the game's Quest object directly.
        /// Use typed identifiers (<see cref="Get{T}"/>) for type-safe access to base game quests.
        /// </summary>
        /// <param name="questTitle">The quest title to search for</param>
        /// <returns>The base game quest, or null if not found</returns>
        internal static object? GetBaseGameQuestByName(string questTitle)
        {
            try
            {
#if MONOMELON
                var gameQuests = S1Quests.Quest.Quests;
                if (gameQuests != null)
                {
                    foreach (var gameQuest in gameQuests)
                    {
                        // Game 0.4.8 localizes titles: match the English source title or the displayed one.
                        if (gameQuest != null && (gameQuest.EnglishTitle == questTitle || gameQuest.DisplayTitle == questTitle))
                        {
                            return gameQuest;
                        }
                    }
                }
#elif IL2CPPMELON
                var gameQuests = S1Quests.Quest.Quests;
                if (gameQuests != null)
                {
                    for (int i = 0; i < gameQuests.Count; i++)
                    {
                        var gameQuest = gameQuests[i];
                        // Game 0.4.8 localizes titles: match the English source title or the displayed one.
                        if (gameQuest != null && (gameQuest.EnglishTitle == questTitle || gameQuest.DisplayTitle == questTitle))
                        {
                            return gameQuest;
                        }
                    }
                }
#endif
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Error($"[QuestManager] Exception while searching for base game quest '{questTitle}': {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// Returns a <see cref="QuestWrapper"/> instance using a typed identifier.
        /// Declare an identifier class annotated with [Identifiers.QuestName("...")].
        /// Works for both custom mod quests and base game quests.
        /// </summary>
        /// <typeparam name="T">A quest identifier type implementing <see cref="IQuestIdentifier"/>.</typeparam>
        /// <returns>The quest wrapper instance, or null if not found.</returns>
        public static QuestWrapper? Get<T>() where T : IQuestIdentifier
        {
            var t = typeof(T);
            string? name = TryGetNameFromIdentifier(t);
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            // First check custom mod quests
            var customQuest = GetQuestByName(name);
            if (customQuest != null)
            {
                return new QuestWrapper(customQuest);
            }

            // Then check base game quests
            var baseGameQuest = GetBaseGameQuestByName(name);
            if (baseGameQuest != null)
            {
                return new QuestWrapper((S1Quests.Quest)baseGameQuest);
            }

            return null;
        }

        private static string? TryGetNameFromIdentifier(Type t)
        {
            try
            {
                var attr = t.GetCustomAttributes(false).FirstOrDefault(a => a.GetType().FullName == typeof(QuestNameAttribute).FullName);
                if (attr != null)
                {
                    var prop = attr.GetType().GetProperty("Name", BindingFlags.Public | BindingFlags.Instance);
                    return prop?.GetValue(attr) as string;
                }
            }
            catch { }
            return null;
        }
    }
}
