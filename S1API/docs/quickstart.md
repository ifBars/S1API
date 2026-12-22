# S1API Quickstart

Create a small Schedule One mod with S1API, subscribe to a lifecycle event, and log from inside the game.

## Create a mod project

The fastest path is [S1APITemplate](https://github.com/ifBars/S1APITemplate). Clone it and install it as a `dotnet new` template:

```powershell
git clone https://github.com/ifBars/S1APITemplate
dotnet new install .\S1APITemplate
```

Then create a project and let the setup script find your game installs:

```powershell
dotnet new s1api -n MyMod
Set-Location .\MyMod
.\setup.ps1
```

This project uses S1API only and builds **one DLL that runs on both Mono and IL2CPP**.

> [!TIP]
> If you already know that your mod needs the game's own `ScheduleOne` types, add `--compiler` to `dotnet new s1api`. That project builds two DLLs from one source with the S1Interop compiler. [Cross-Compatibility](api-overview.md#pick-an-approach) compares the approaches, and you can switch later.

To build against an S1API beta, run `.\setup.ps1 -Beta` instead of `.\setup.ps1`.

For a manual project, reference `S1API.Forked` and your mod loader packages:

```xml
<ItemGroup>
  <PackageReference Include="S1API.Forked" Version="*" />
</ItemGroup>
```

## Hook into the game lifecycle

Use S1API lifecycle events instead of guessing when game systems are ready. The template's `Core.cs` already does this. A minimal version looks like this:

```csharp
using MelonLoader;
using S1API.Lifecycle;
using S1API.Logging;

[assembly: MelonInfo(typeof(MyMod.Core), "MyMod", "1.0.0", "YourName")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace MyMod
{
    public sealed class Core : MelonMod
    {
        private static readonly Log Logger = new Log("MyMod");

        public override void OnInitializeMelon()
        {
            GameLifecycle.OnLoadComplete += OnLoadComplete;
        }

        private static void OnLoadComplete()
        {
            Logger.Msg("S1API is loaded and the save is ready.");
        }
    }
}
```

## Build

```powershell
dotnet build .\MyMod.sln -c CrossCompat
```

The DLL is `bin/CrossCompat/netstandard2.1/MyMod.dll`. The same file works on both runtimes.

A project created with `--compiler` builds with `DualRuntime` instead. See [Direct Game Access](direct-game-access.md#building-with-s1interop).

## Validate in game

Copy the DLL to the game's `Mods` folder, launch Schedule One and load a save. Check the MelonLoader console for your log line before adding more behavior.

## Add one real feature

Once the lifecycle hook works, choose the module that matches your mod:

- Create a character with [NPCs](custom-npcs.md).
- Add a quest with [Quests](quests-system.md).
- Register content with [Items](items.md).
- Build an in-game app with [Phone Apps](phone-app.md).
- Persist state with [Saveables](save-system.md).
