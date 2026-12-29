#if (IL2CPPMELON)
using S1Loaders = Il2CppScheduleOne.Persistence.Loaders;
using S1Datas = Il2CppScheduleOne.Persistence.Datas;
using S1Quests = Il2CppScheduleOne.Quests;
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using S1Loaders = ScheduleOne.Persistence.Loaders;
using S1Datas = ScheduleOne.Persistence.Datas;
using S1Quests = ScheduleOne.Quests;
using S1Persistence = ScheduleOne.Persistence;
#endif
#if IL2CPPMELON
using Il2CppSystem.Collections.Generic;
#elif MONOMELON
using System.Collections.Generic;
#endif

using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using S1API.Internal.Utils;
using S1API.Quests;
using UnityEngine;
using ISaveable = S1API.Internal.Abstraction.ISaveable;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Contains patches related to quest processing and custom modifications.
    /// </summary>
    [HarmonyPatch]
    internal class QuestPatches
    {
        /// <summary>
        /// Provides a centralized logging mechanism to capture and output messages, warnings,
        /// and errors during runtime through the shared S1API logger.
        /// </summary>
        private static readonly Logging.Log Logger = new Logging.Log("QuestPatches");

        /// <summary>
        /// Temporary storage for quest data to be applied after entries are created.
        /// Maps Quest GUID to the QuestData that needs to be loaded.
        /// </summary>
        internal static readonly System.Collections.Generic.Dictionary<string, S1Datas.QuestData> PendingQuestDataByGuid
            = new System.Collections.Generic.Dictionary<string, S1Datas.QuestData>();

        /// <summary>
        /// INTERNAL: Drops quest data no quest picked up, so it cannot reach a quest in the next save.
        /// </summary>
        internal static void ResetState() => PendingQuestDataByGuid.Clear();

        /// <summary>
        /// INTERNAL: Drops the saved data of quests that were not restored. Otherwise a mod that creates its quest again
        /// under the same GUID would get the state of the save that was just rejected.
        /// </summary>
        internal static void KeepPendingQuestData(System.Collections.Generic.IEnumerable<string?> restoredGuids)
        {
            var restored = new System.Collections.Generic.HashSet<string?>(restoredGuids, StringComparer.OrdinalIgnoreCase);
            foreach (string guid in PendingQuestDataByGuid.Keys.Where(guid => !restored.Contains(guid)).ToArray())
                PendingQuestDataByGuid.Remove(guid);
        }

        /// <summary>
        /// Executes additional logic after quests are saved by the SaveManager.
        /// Ensures that directories for modded quests are properly created and that
        /// only non-vanilla modded quests are saved into the specified folder.
        /// </summary>
        /// <param name="saveFolderPath">The path to the save folder where quests are being stored.</param>
        /// <param name="__runOriginal">False when a prefix skipped the save, for example a save veto.</param>
        [HarmonyPatch(typeof(S1Persistence.SaveManager), nameof(S1Persistence.SaveManager.Save), typeof(string))]
        [HarmonyPostfix]
        private static void SaveManager_Save_Postfix(string saveFolderPath, bool __runOriginal)
        {
            if (!__runOriginal)
            {
                Logger.Debug("Save was blocked; modded quests are not written.");
                return;
            }
            try
            {
                var saveManager = S1Persistence.SaveManager.Instance;

                string[] approved = {
                    "Modded",
                    Path.Combine("Modded", "Quests")
                };

                foreach (var path in approved)
                    global::S1API.Internal.Persistence.SaveApprovals.Approve(saveManager, path);

                var questsPath = Path.Combine(saveFolderPath, "Modded", "Quests");
                Directory.CreateDirectory(questsPath);

                try
                {
                    string[] existing = Directory.GetDirectories(questsPath);
                    foreach (var t in existing)
                    {
                        var dirName = Path.GetFileName(t);
                        if (string.IsNullOrEmpty(dirName))
                            continue;

                        // Compare with the same name SaveInternal writes. The old check compared the six-character
                        // folder suffix with the full StaticGUID, which never matched and deleted live quest folders
                        // before they were rewritten.
                        var stillActive = false;
                        foreach (var quest in QuestManager.Quests)
                        {
                            if (quest?.S1Quest == null)
                                continue;
                            if (!string.Equals(Quest.GetSaveFolderName(quest.S1Quest), dirName, StringComparison.Ordinal))
                                continue;
                            stillActive = true;
                            break;
                        }

                        if (stillActive) continue;
                        try { Directory.Delete(t, true); } catch { /* ignore */ }
                    }
                }
                catch (Exception) { /* ignore cleanup errors */ }

                foreach (var quest in QuestManager.Quests)
                {
                    var ns = quest.GetType().Namespace;
                    if (ns == null || ns.StartsWith("ScheduleOne")) continue;
                    var dummy = new List<string>();
                    quest.SaveInternal(questsPath, ref dummy);
                }

            }
            catch (Exception ex)
            {
                Logger.Error("[S1API] ❌ Failed to save modded quests:\n" + ex);
            }
        }


        /// <summary>
        /// Intercepts quest loading to capture QuestData for modded quests before they're created.
        /// The game tries to load quest states via GUIDManager, but modded quests don't exist yet.
        /// We store the QuestData to apply it later when the modded quest is created.
        /// </summary>
        [HarmonyPatch(typeof(S1Loaders.QuestsLoader), "Load")]
        [HarmonyPrefix]
        private static void QuestsLoaderLoad_Prefix(string mainPath)
        {
            NPCPatches.PrepareCustomNpcsForContractLoad();

            // Load and parse the Quests.json file to extract modded quest data
            if (!File.Exists(mainPath))
                return;

            var questsJson = File.ReadAllText(mainPath);
            var questManagerData = JsonUtility.FromJson<S1Datas.QuestManagerData>(questsJson);

            if (questManagerData?.Quests == null)
                return;

            // Find modded quests (ones that don't exist in GUIDManager yet) and store their data
            foreach (var questData in questManagerData.Quests)
            {
                if (questData == null || string.IsNullOrEmpty(questData.GUID))
                    continue;

                // Check if this quest exists - if not, it's probably a modded quest
                try
                {
#if MONOMELON
                    var existingQuest = GUIDManager.GetObject<S1Quests.Quest>(new Guid(questData.GUID));
#else
                    var existingQuest = Il2Cpp.GUIDManager.GetObject<S1Quests.Quest>(new Il2CppSystem.Guid(questData.GUID));
#endif
                    if (existingQuest == null)
                    {
                        // Quest doesn't exist yet - store the data for later
                        PendingQuestDataByGuid[questData.GUID] = questData;
                    }
                }
                catch
                {
                    // If GetObject throws, the quest doesn't exist - store it
                    PendingQuestDataByGuid[questData.GUID] = questData;
                }
            }
        }

        /// <summary>
        /// Invoked after all base quests are loaded to handle modded quest loading.
        /// Loads modded quests from a specific "Modded/Quests" directory and integrates them into the game.
        /// </summary>
        /// <param name="__instance">The quest loader instance responsible for managing quest load operations.</param>
        /// <param name="mainPath">The path to the primary quest directory in the base game.</param>
        [HarmonyPatch(typeof(S1Loaders.QuestsLoader), "Load")]
        [HarmonyPostfix]
        private static void QuestsLoaderLoad_Postfix(S1Loaders.QuestsLoader __instance, string mainPath)
        {
            // mainPath points to SaveGame_3/Quests directory
            // Quests.json is actually at SaveGame_3/Quests.json (one level up)
            var saveGamePath = Path.GetDirectoryName(mainPath);
            if (saveGamePath != null)
            {
                var questsJsonPath = Path.Combine(saveGamePath, "Quests.json");

                // Load QuestData from main Quests.json to capture modded quest states
                if (File.Exists(questsJsonPath))
                {
                    try
                    {
                        var questsJson = File.ReadAllText(questsJsonPath);
                        var questManagerData = JsonUtility.FromJson<S1Datas.QuestManagerData>(questsJson);

                        if (questManagerData?.Quests != null)
                        {
                            foreach (var questData in questManagerData.Quests)
                            {
                                if (questData == null || string.IsNullOrEmpty(questData.GUID))
                                    continue;

                                try
                                {
#if MONOMELON
                                    var existingQuest = GUIDManager.GetObject<S1Quests.Quest>(new Guid(questData.GUID));
#else
                                var existingQuest = Il2Cpp.GUIDManager.GetObject<S1Quests.Quest>(new Il2CppSystem.Guid(questData.GUID));
#endif
                                    if (existingQuest == null)
                                    {
                                        PendingQuestDataByGuid[questData.GUID] = questData;
                                    }
                                }
                                catch
                                {
                                    PendingQuestDataByGuid[questData.GUID] = questData;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Failed to load quest data from main Quests.json: {ex}");
                    }
                }
            }

            var moddedQuestsPath = Path.Combine(
                S1Persistence.LoadManager.Instance.LoadedGameFolderPath,
                "Modded", "Quests"
            );

            if (!Directory.Exists(moddedQuestsPath))
            {
                Directory.CreateDirectory(moddedQuestsPath);
                KeepPendingQuestData(QuestManager.Quests.Select(quest => quest.S1Quest.StaticGUID));
                return;
            }

            string[] questDirectories = Directory.GetDirectories(moddedQuestsPath)
                .Select(Path.GetFileName)
                .OfType<string>()
                .Where(directory => directory.StartsWith("Quest_"))
                .ToArray();

            foreach (var questDirectory in questDirectories)
            {
                try
                {
                    LoadModdedQuestDirectory(__instance, moddedQuestsPath, questDirectory);
                }
                catch (Exception ex)
                {
                    Logger.Error($"Modded quest in '{Path.Combine(moddedQuestsPath, questDirectory)}' failed to load; the other quests still load.\n{ex}");
                }
            }

            KeepPendingQuestData(QuestManager.Quests.Select(quest => quest.S1Quest.StaticGUID));
        }

        private static void LoadModdedQuestDirectory(S1Loaders.QuestsLoader loader, string moddedQuestsPath, string questDirectory)
        {
            var questDirectoryPath = Path.Combine(moddedQuestsPath, questDirectory);

            // Load the S1API QuestData file (contains class name)
            var questDataPath = Path.Combine(questDirectoryPath, "QuestData");
            if (!loader.TryLoadFile(questDataPath, out var questText))
            {
                Logger.Warning($"Failed to load QuestData.json from: {questDataPath}");
                return;
            }

            var questData = JsonConvert.DeserializeObject<QuestData>(questText, ISaveable.SerializerSettings);
            if (questData?.ClassName == null)
            {
                Logger.Warning("QuestData has no ClassName");
                return;
            }

            var questType = ReflectionUtils.GetTypeByName(questData.ClassName);
            if (questType == null || !typeof(Quest).IsAssignableFrom(questType))
            {
                Logger.Warning($"Failed to find quest type: {questData.ClassName}");
                return;
            }

            // Extract GUID from directory name (Quest_eebd32 -> eebd32...)
            var shortGuid = questDirectory.StartsWith("Quest_") ? questDirectory.Substring(6) : questDirectory;

            // Find matching QuestData by GUID prefix
            S1Datas.QuestData? baseQuestData = null;
            foreach (var kvp in PendingQuestDataByGuid)
            {
                if (kvp.Key.StartsWith(shortGuid, StringComparison.OrdinalIgnoreCase))
                {
                    baseQuestData = kvp.Value;
                    break;
                }
            }

            if (baseQuestData == null)
            {
                Logger.Warning($"No QuestData found for quest directory: {questDirectory}");
                return;
            }

            if (baseQuestData.State != S1Quests.EQuestState.Active)
            {
                return;
            }

            var quest = QuestManager.CreateQuest(questType, baseQuestData.GUID);
            
            // Set StaticGUID immediately so it's available when CreateInternal() is called later
            quest.S1Quest.StaticGUID = baseQuestData.GUID;

            quest.LoadInternal(questDirectoryPath);
        }


        /// <summary>
        /// Executes logic prior to the start of a quest.
        /// Ensures that linked modded quest data is properly initialized.
        /// </summary>
        /// <param name="__instance">The instance of the quest that is being started.</param>
        [HarmonyPatch(typeof(S1Quests.Quest), "Start")]
        [HarmonyPrefix]
        private static void QuestStart(S1Quests.Quest __instance)
        {
            var quest = QuestManager.Quests.FirstOrDefault(q => q.S1Quest == __instance);
            if (quest == null) return;
            quest.CreateInternal();

            // Apply stored quest data to restore entry states
            var questGuid = __instance.StaticGUID;

            if (string.IsNullOrEmpty(questGuid) ||
                !PendingQuestDataByGuid.TryGetValue(questGuid, out var questData)) return;
            // Call the game's native Load method to restore quest and entry states
            __instance.Load(questData);

            // Clean up the stored data
            PendingQuestDataByGuid.Remove(questGuid);
        }

        /// <summary>
        /// Prevents compass element creation for quest entries that don't have a location.
        /// This ensures quest entries without POI positions don't create unwanted compass waypoints.
        /// </summary>
        /// <param name="__instance">The QuestEntry instance attempting to create a compass element.</param>
        /// <returns>False to skip the original method if PoILocation is null, true otherwise.</returns>
        [HarmonyPatch(typeof(S1Quests.QuestEntry), nameof(S1Quests.QuestEntry.CreateCompassElement))]
        [HarmonyPrefix]
        private static bool QuestEntry_CreateCompassElement_Prefix(S1Quests.QuestEntry __instance)
        {
            // Get PoILocation using reflection to handle both Mono (field) and IL2CPP (property)
            var poILocation = ReflectionUtils.TryGetFieldOrProperty(__instance, "PoILocation");

            // Skip compass element creation if PoILocation is null
            // This prevents creating compass waypoints for quest entries without locations
            return poILocation != null;
            // Skip the original method
            // Continue with the original method
        }
    }
}
