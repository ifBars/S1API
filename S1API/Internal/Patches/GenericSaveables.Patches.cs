using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Newtonsoft.Json;
using S1API.Internal.Abstraction;
using S1API.Saveables;

#if (IL2CPPMELON)
using S1Persistence = Il2CppScheduleOne.Persistence;
using S1Loaders = Il2CppScheduleOne.Persistence.Loaders;
using S1Datas = Il2CppScheduleOne.Persistence.Datas;
#elif MONOMELON
using S1Persistence = ScheduleOne.Persistence;
using S1Loaders = ScheduleOne.Persistence.Loaders;
using S1Datas = ScheduleOne.Persistence.Datas;
#endif

#if MONOMELON
using ListString = System.Collections.Generic.List<string>;
#elif IL2CPPMELON
using ListString = Il2CppSystem.Collections.Generic.List<string>;
#endif

namespace S1API.Internal.Patches
{
	/// <summary>
	/// INTERNAL: Save/Load pipeline for mod-registered Saveables not tied to base entities.
	/// Writes to Modded/Saveables and restores on load. Cross-compatible for Mono/Il2Cpp.
	/// <para>
	/// Supports configurable load order via <c>Saveable.LoadOrder</c>:
	/// </para>
	/// <list type="bullet">
	/// <item><description>BeforeBaseGame: Loads before base game loaders run (prefix patch on LoadRequest constructor)</description></item>
	/// <item><description>AfterBaseGame (default): Loads after NPCsLoader.Load (postfix patch)</description></item>
	/// </list>
	/// </summary>
	[HarmonyPatch]
	internal static class GenericSaveablesPatches
	{
		private static readonly Logging.Log SaveLogger = new Logging.Log("Saveables");

		[HarmonyPatch(typeof(S1Persistence.SaveManager), "Save", new Type[] { typeof(string) })]
		[HarmonyPostfix]
		private static void SaveManager_Save_Postfix(string saveFolderPath, bool __runOriginal)
		{
			if (!__runOriginal) { SaveLogger.Debug("Save was blocked; modded saveables are not written."); return; }
			try
			{
				// Ensure top-level Modded paths are whitelisted so the game's cleanup doesn't delete our files
				var saveManager = S1Persistence.SaveManager.Instance;
				string approvedModded = "Modded";
				string approvedFolder = Path.Combine("Modded", "Saveables");
				if (!saveManager.ApprovedBaseLevelPaths.Contains(approvedModded))
					saveManager.ApprovedBaseLevelPaths.Add(approvedModded);
				if (!saveManager.ApprovedBaseLevelPaths.Contains(approvedFolder))
					saveManager.ApprovedBaseLevelPaths.Add(approvedFolder);

				string basePath = Path.Combine(saveFolderPath, "Modded", "Saveables");
				Directory.CreateDirectory(basePath);
				
				// Use automatic discovery instead of manual registry
				foreach (var saveable in SaveableAutoRegistry.GetRegisteredSaveables())
				{
					ListString extra = new ListString();
					string folder = saveable.GetType().Name;
					string path = Path.Combine(basePath, folder);
					Directory.CreateDirectory(path);
					saveable.SaveInternal(path, ref extra);
				}
			}
			catch (Exception e)
			{
				try { MelonLoader.MelonLogger.Warning($"[Saveables] SaveManager_Save_Postfix failed: {e.Message}\n{e.StackTrace}"); } catch { }
			}
		}

		private static bool sameSession = false;

		/// <summary>
		/// Loads saveables marked with BeforeBaseGame load order BEFORE base game loaders run.
		/// This runs as a prefix to LoadManager.QueueLoadRequest on the first LoadRequest creation,
		/// before base game loaders start processing.
		/// Uses an internal sameSession flag to detect new load cycles. sameSession is reset by
		/// onLoadComplete so subsequent load cycles can be detected.
		/// </summary>
		[HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.QueueLoadRequest))]
		[HarmonyPrefix]
		private static void BeforeBaseLoaders(S1Persistence.LoadRequest request)
		{
			try
			{
				var lm = S1Persistence.LoadManager.Instance;
				if (lm == null || string.IsNullOrEmpty(lm.LoadedGameFolderPath))
					return;

				// QueueLoadRequest may be called multiple times before loading into a save
				// this flag makes sure we only load once - it's cleared by onLoadComplete
				if (sameSession) return;

				// Lock before loading so a failure below cannot make every later QueueLoadRequest retry the load
				sameSession = true;
				// Clear the lock once the game is loaded to allow loading again in future sessions without restarting the game
				void ClearLockOnLoadComplete()
				{
				    try
				    {
					    global::S1API.Utils.EventHelper.RemoveListener(ClearLockOnLoadComplete, lm.onLoadComplete);
					    sameSession = false;
				    }
				    catch (Exception e)
				    {
					    try { MelonLoader.MelonLogger.Warning($"[Saveables] ClearLockOnLoadComplete failed: {e.Message}\n{e.StackTrace}"); } catch { }
				    }
				}
				global::S1API.Utils.EventHelper.AddListener(ClearLockOnLoadComplete, lm.onLoadComplete);

				string basePath = Path.Combine(lm.LoadedGameFolderPath, "Modded", "Saveables");
				LoadSaveables(
					SaveableAutoRegistry.GetRegisteredSaveables(),
					SaveableLoadOrder.BeforeBaseGame,
					basePath,
					saveable => CreateOnLoadComplete(lm, saveable, "Before"));
			}
			catch (Exception e)
			{
				try { MelonLoader.MelonLogger.Warning($"[Saveables] BeforeBaseLoaders failed: {e.Message}\n{e.StackTrace}"); } catch { }
			}
		}

		/// <summary>
		/// Loads saveables marked with AfterBaseGame load order AFTER base game loaders run.
		/// This runs as a postfix to NPCsLoader.Load, which is one of the last loaders.
		/// </summary>
		[HarmonyPatch(typeof(S1Loaders.NPCsLoader), "Load")]
		[HarmonyPostfix]
		private static void AfterBaseLoaders(string mainPath)
		{
			try
			{
				var lm = S1Persistence.LoadManager.Instance;
				string basePath = Path.Combine(lm.LoadedGameFolderPath, "Modded", "Saveables");
				LoadSaveables(
					SaveableAutoRegistry.GetRegisteredSaveables(),
					SaveableLoadOrder.AfterBaseGame,
					basePath,
					saveable => CreateOnLoadComplete(lm, saveable, "After"));
			}
			catch (Exception e)
			{
				try { MelonLoader.MelonLogger.Warning($"[Saveables] AfterBaseLoaders failed: {e.Message}\n{e.StackTrace}"); } catch { }
			}
		}

		/// <summary>
		/// Loads each saveable with the given load order from its folder under <paramref name="basePath"/>,
		/// or hands it to <paramref name="createWithoutSaveData"/> when it has no folder yet.
		/// A saveable that throws is logged with its folder path and does not stop the others.
		/// </summary>
		internal static void LoadSaveables(
			IEnumerable<Saveable> saveables,
			SaveableLoadOrder loadOrder,
			string basePath,
			Action<Saveable> createWithoutSaveData)
		{
			foreach (var saveable in saveables)
			{
				string path = Path.Combine(basePath, saveable.GetType().Name);
				try
				{
					// LoadOrder is virtual and mod-overridable, so a throwing getter must stay inside the per-saveable guard
					if (saveable.LoadOrder != loadOrder)
						continue;

					if (Directory.Exists(path))
						saveable.LoadInternal(path);
					else
						createWithoutSaveData(saveable);
				}
				catch (Exception e)
				{
					Saveable.ReportLoadError($"Saveable '{saveable.GetType().FullName}' failed to load from '{path}'; the other saveables still load.\n{e}");
				}
			}
		}

		/// <summary>
		/// No save data yet for this saveable in this save: initialize it once after the full game load.
		/// </summary>
		private static void CreateOnLoadComplete(S1Persistence.LoadManager lm, Saveable saveable, string phase)
		{
			void InitializeOnLoadComplete()
			{
			    try
			    {
				    global::S1API.Utils.EventHelper.RemoveListener(InitializeOnLoadComplete, lm.onLoadComplete);
				    ((IRegisterable)saveable).CreateInternal();
			    }
			    catch (Exception e)
			    {
				    try { MelonLoader.MelonLogger.Warning($"[Saveables] InitializeOnLoadComplete ({phase}) failed: {e.Message}\n{e.StackTrace}"); } catch { }
			    }
			}
			global::S1API.Utils.EventHelper.AddListener(InitializeOnLoadComplete, lm.onLoadComplete);
		}
	}
}


