# Quests System

S1API lets you create quests with their own objectives, map markers and saved progress. They show up in the game's journal and quest HUD like the built-in quests.

## Create a Quest

A quest is a class that inherits from `Quest`. This one has two objectives and remembers which packages the player already collected:

```csharp
using System.Collections.Generic;
using MelonLoader;
using S1API.Quests;
using S1API.Quests.Constants;
using S1API.Saveables;
using UnityEngine;

namespace MyMod
{
    public class PackageRunQuest : Quest
    {
        private const int PackagesNeeded = 3;

        protected override string Title => "Package Run";
        protected override string Description => "Find the stash and bring back the packages.";

        [SaveableField("CollectedPackages")]
        private List<string> _collected = new List<string>();

        private QuestEntry? _findStash;
        private QuestEntry? _collectPackages;

        protected override void OnCreated()
        {
            base.OnCreated();

            _findStash = AddEntry("Find the stash", new Vector3(-28f, 1.065f, 62f));
            _collectPackages = AddEntry(CollectTitle);

            OnComplete += HandleCompleted;
        }

        public void FindStash()
        {
            _findStash?.Complete();
            _collectPackages?.Begin();
        }

        public void CollectPackage(string packageId)
        {
            if (_collectPackages?.State != QuestState.Active || _collected.Contains(packageId))
                return;

            _collected.Add(packageId);
            _collectPackages.Title = CollectTitle;

            // Completing the last open objective also completes the quest
            if (_collected.Count >= PackagesNeeded)
                _collectPackages.Complete();
        }

        private void HandleCompleted() => MelonLogger.Msg("Package Run completed");

        private string CollectTitle => $"Collect the packages ({_collected.Count}/{PackagesNeeded})";
    }
}
```

Put the class in a namespace. S1API does not save quests that have no namespace, or whose namespace starts with `ScheduleOne`.

### Add It to the Game

Create the quest when a save has finished loading. S1API brings back a quest that was active when the game was saved, so check for it first:

```csharp
using MelonLoader;
using S1API.Lifecycle;
using S1API.Quests;

namespace MyMod
{
    public class Core : MelonMod
    {
        public static PackageRunQuest? PackageRun { get; private set; }

        public override void OnInitializeMelon()
        {
            GameLifecycle.OnLoadComplete += OnLoadComplete;
        }

        private static void OnLoadComplete()
        {
            PackageRun = QuestManager.GetQuestByName("Package Run") as PackageRunQuest
                ?? (PackageRunQuest)QuestManager.CreateQuest<PackageRunQuest>();
        }
    }
}
```

Your mod can then move the quest along from anywhere, for example with `Core.PackageRun?.FindStash()` in a dialogue callback.

> [!WARNING]
> Don't create quests in `Player.LocalPlayerSpawned`. On the first load it runs before saved quests are back, so you would get a duplicate, and it [does not run again](https://github.com/ifBars/S1API/issues/534) when the player loads another save in the same session.

## Quest Settings

| Property | Purpose |
| --- | --- |
| `Title` | Name in the journal and HUD. Required. |
| `Description` | Text in the journal. Required. |
| `AutoBegin` | Whether the quest starts by itself. `true` by default. With `false`, the quest stays hidden until you call `Begin()`. |
| `QuestIcon` | A `Sprite` for the journal and the map marker. Without one, the quest uses the Contacts app icon. |

S1API reads `Title`, `Description` and `QuestIcon` once, when the quest is created and before its saved fields are loaded. To show progress, change the title of an objective instead.

## Objectives

`AddEntry` adds an objective and returns a `QuestEntry`. Add objectives in `OnCreated`, always the same ones in the same order, because saved objective states are restored by position.

```csharp
// Text only
QuestEntry talk = AddEntry("Ask around town");

// With a map marker at a fixed position
QuestEntry docks = AddEntry("Meet at the docks", new Vector3(100f, 0f, 50f));

// With a map marker that follows an NPC
QuestEntry kyle = AddEntry("Find Kyle", NPC.Get<KyleCooley>());
```

`NPC` is in `S1API.Entities`, and the identifiers for the game's NPCs are in the namespaces under `S1API.Entities.NPCs`.

### Objective States

An objective starts as `Inactive` and is not shown. When the quest begins, its first objective becomes `Active`. Start the others yourself:

```csharp
talk.Complete();
docks.Begin();

if (docks.State == QuestState.Active)
    docks.Title = "Meet at the docks before dawn";

docks.OnComplete += HandleDocksCompleted;
```

`QuestEntries` lists every objective of the quest. Clearing that list does not remove the objectives from the game.

### Map Markers

A marker shows while its quest and objective are active. You can move or remove it at any time:

```csharp
docks.POIPosition = new Vector3(120f, 0f, 50f);
docks.SetPOIToNPC<KyleCooley>();
docks.ClearPOI();
```

Every marker uses the quest's icon and the objective's title.

## Quest States

`QuestState` (in `S1API.Quests.Constants`) is `Inactive`, `Active`, `Completed`, `Failed`, `Expired` or `Cancelled`. Inside your quest class, read the current one from the `QuestState` property.

| Method | Result |
| --- | --- |
| `Begin()` | Starts the quest and its first objective. |
| `Complete()` | Completes the quest. |
| `Fail()` | Fails the quest. |
| `Expire()` | Expires the quest. |
| `Cancel()` | Cancels the quest. |

A quest completes by itself when its last open objective is completed. This only works for objectives added in the constructor or in `OnCreated`. If you add one later, call `Complete()` on the quest yourself.

After a quest ends, `QuestManager` no longer finds it and it is not saved.

### Quest Events

`OnComplete` and `OnFail` are events. Subscribe to them with `+=`:

```csharp
protected override void OnCreated()
{
    base.OnCreated();

    AddEntry("Win the race");
    OnComplete += HandleCompleted;
    OnFail += HandleFailed;
}

private void HandleCompleted() => MelonLogger.Msg("Quest completed");
private void HandleFailed() => MelonLogger.Msg("Quest failed");
```

Use methods of the quest itself, as above. S1API [attaches a callback to only one event](https://github.com/ifBars/S1API/issues/535), so a `static` method, or a lambda that uses nothing from the quest, stops working from the second quest or save load on. `OnFail` can also [run twice](https://github.com/ifBars/S1API/issues/536) for one `Fail()` call, so make sure a second call does no harm.

## Saving

S1API saves active quests with the game, including the state of their objectives. For anything else, add `[SaveableField("name")]` to a field of your quest, as `_collected` does in the first example.

- Only **active** quests come back after loading. A quest that hasn't started, or has ended, does not.
- Because of that, the code under [Add It to the Game](#add-it-to-the-game) starts a finished quest over on the next load. If the player should only do it once, remember that it's done in a class of your own that inherits from `Saveable`. See [Save System](save-system.md).
- `OnLoaded` runs right after the saved fields are filled in, **before** `OnCreated`. Your objectives don't exist yet at that point, so set up everything that depends on saved data in `OnCreated`.
- The game saves when the player does. Call `Saveable.RequestGameSave()` (in `S1API.Internal.Abstraction`) only if progress must be saved immediately.

## Find Quests

```csharp
// One of your quests, by its title
Quest? packageRun = QuestManager.GetQuestByName("Package Run");

// One of the game's quests
QuestWrapper? cleanCash = QuestManager.Get<CleanCash>();
if (cleanCash != null)
    MelonLogger.Msg($"{cleanCash.Title} has {cleanCash.QuestEntries.Count} objectives");
```

The identifiers for the game's quests are in `S1API.Quests.Identifiers`.

If you look up your quests by title, give each one a unique title. Or pass a GUID string to `CreateQuest` and use `QuestManager.GetQuestByGuid`. Active quests must differ in the first six characters of their GUID, or the new quest gets a random one and S1API logs a warning.

## See Also

- [Complete Example: Multi-Phase Quest](quests-complete-example.md) - Full heist quest with NPC triggers, parallel objectives, and save persistence
- [S1NotesApp Example](https://github.com/ifBars/S1NotesApp) - Uses `StarredNoteQuest` with `NotesManager` and `NotesApp`
- [Save System](save-system.md) - For persisting other data
- [Custom NPCs](custom-npcs.md) - For quest-giving NPCs
- <xref:S1API.Quests> - Quests API Reference
