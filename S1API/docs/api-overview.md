# Cross-Compatibility

Schedule One ships in two forms, and a mod compiled against one does not load on the other if it uses the game's own types.

| Runtime | Steam branches | What a mod sees |
| --- | --- | --- |
| Mono | `alternate`, `alternate-beta` | The game's normal .NET assemblies, with types such as `ScheduleOne.NPCs.NPC`. |
| IL2CPP | default, `beta` | Native code, reached through generated proxy assemblies with types such as `Il2CppScheduleOne.NPCs.NPC`. Casts, delegates and collections also behave differently. |

S1API lets you support both from one codebase. How many DLLs you ship depends on whether your code uses the game's own types.

## Pick an approach

| | S1API only | Game types with the S1Interop compiler | Game types by hand |
| --- | --- | --- | --- |
| Your code uses | S1API wrappers, no `ScheduleOne` types | S1API wrappers and Mono `ScheduleOne` types | Anything, with `#if MONO` / `#if IL2CPP` where the runtimes differ |
| [Template](https://github.com/ifBars/S1APITemplate) command | `dotnet new s1api -n MyMod` | `dotnet new s1api -n MyMod --compiler` | `dotnet new s1api -n MyMod` |
| Build configuration | `CrossCompat` | `DualRuntime` | `Mono` and `Il2cpp` |
| IL2CPP code to maintain | None | None | Yours |
| What you ship | **One DLL** that runs on both runtimes | **Two DLLs**, one per runtime | **Two DLLs**, one per runtime |

The `dotnet new s1api` commands work once you have [installed the template](quickstart.md#install-the-template).

Start with S1API only. It is the simplest to build and to ship, and you can turn on the compiler later without changing your existing code.

> [!NOTE]
> The compiler approach is new in S1API 3.3.0 and is experimental. To use it with a 3.3.0 beta, see [S1Interop Compiler](s1interop-compiler.md).

### `CrossCompat` and `DualRuntime` are not the same thing

- **`CrossCompat` describes the DLL.** The same file works on Mono and IL2CPP. This is only possible while your code stays off the game's own types.
- **`DualRuntime` describes the source.** You write it once, as ordinary Mono code, and the [S1Interop](s1interop-compiler.md) compiler builds a separate DLL for each runtime. The Mono DLL does not run on IL2CPP, or the other way round, so publish both and label them.

With the compiler on, `DualRuntime` is the only configuration you need. There is no `Il2cpp` configuration and there are no `#if IL2CPP` blocks to maintain.

These are configuration names from [S1APITemplate](https://github.com/ifBars/S1APITemplate). A project you set up yourself can use other names.

## S1API only

S1API's wrappers look the same to your code on both runtimes. S1APILoader loads the S1API build that matches the player's game, so a mod compiled once against the `S1API.Forked` package runs on either.

To keep a mod in this group:

1. Reference `S1API.Forked`, not the game's `Assembly-CSharp.dll`.
2. Use S1API or plain .NET types in your fields, events and method signatures.
3. Do not call `ToS1()` or `FromS1`. They return and accept the game's own types. From S1API 3.3.0 on, the build warns you with `S1IC050` if you do.
4. Use [lifecycle events](quickstart.md#hook-into-the-game-lifecycle) instead of assuming game objects exist at startup.

## Game types with the S1Interop compiler

S1API does not wrap everything. When you need a field, method or event it does not expose, get the game's object from a wrapper with `ToS1()`, or use `ScheduleOne` types directly:

```csharp
using ScheduleOne.PlayerScripts;

S1API.Entities.Player? wrapper = S1API.Entities.Player.Local;
if (wrapper != null)
{
    Player player = wrapper.ToS1();
    Logger.Msg($"{player.PlayerName} is at {player.transform.position}");
}
```

The compiler builds this for both runtimes. [S1Interop Compiler](s1interop-compiler.md) is the full guide, from setup to release.

## Game types by hand

You can also keep one build per runtime and handle the differences yourself, as many mods already do. S1API works in these mods too. See [Building each runtime by hand](direct-game-access.md#building-each-runtime-by-hand).

## Test on both runtimes

Whichever approach you use, run the mod on Mono and on IL2CPP before you publish it. A successful build does not prove that it behaves the same in game.

## Loader support

S1API supports MelonLoader. The release contains both builds of S1API, and S1APILoader picks one when the game starts. In the S1API repository, their build configurations are called `MonoMelon` and `Il2CppMelon`; you do not need them in your mod.

## Where to go next

- Install the framework in [Installation](installation.md).
- Build a minimal mod in [Quickstart](quickstart.md).
- Get the game's objects from S1API's wrappers with [Direct Game Access](direct-game-access.md).
- Build a mod that uses game types for both runtimes with the [S1Interop Compiler](s1interop-compiler.md).
- Browse available modules in [S1API Module Overview](modules-overview.md).
- Read the generated [API reference](../api/S1API.yml) when you need exact type members.
