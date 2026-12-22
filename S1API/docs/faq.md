# FAQ

## Do I need S1API if a mod lists it as a dependency?

Yes. Install S1API before launching mods that depend on it. The mod expects S1API and S1APILoader to be present when MelonLoader starts the game.

## Should I use the GitHub, Nexus, or Thunderstore download?

Use the channel that matches your mod workflow. GitHub releases are the direct release artifacts, Nexus is useful for Nexus-managed installs, and Thunderstore is useful for Thunderstore-compatible mod managers.

## Can one S1API mod support Mono and IL2CPP?

Yes. If your code uses only S1API and .NET types, one DLL runs on both. If it uses the game's own `ScheduleOne` types, you need one DLL per runtime, which the S1Interop compiler can build from one source. See [Cross-Compatibility](api-overview.md#pick-an-approach).

## What is the difference between `CrossCompat` and `DualRuntime`?

`CrossCompat` builds **one DLL that runs on both runtimes** and needs code that stays on S1API types. `DualRuntime` builds **two DLLs from one source**, one for Mono and one for IL2CPP, and lets that code use the game's own types. Both are build configurations in [S1APITemplate](https://github.com/ifBars/S1APITemplate).

## What is S1Interop, and do I need it?

[S1Interop](https://ifbars.github.io/S1Interop/) is a compiler that turns ordinary Mono `ScheduleOne` code into a Mono DLL and an IL2CPP DLL. S1API works with it from version 3.3.0. You only need it if your mod uses game types and you do not want to write the IL2CPP version yourself. See [Direct Game Access](direct-game-access.md#building-with-s1interop).

## Why do I get warning `S1IC050`?

Your code calls `ToS1()` or `FromS1`, which use the game's own types, in a build without the S1Interop compiler. That DLL runs on one runtime only. Use the compiler, or, if you already build once per runtime, [suppress the warning](direct-game-access.md#what-it-costs).

## Which DLL should players download?

For a `CrossCompat` mod there is only one. For a mod with two DLLs, players on the default or `beta` Steam branch need the IL2CPP one, and players on `alternate` or `alternate-beta` need the Mono one.

## When should I use experimental builds?

Use experimental builds only when you need a specific unreleased fix or are helping test the framework. Stable releases are the default for normal play and mod development.

## Where should I start as a developer?

Start with [Installation](installation.md), then build the [Quickstart](quickstart.md). After that, choose the module page that matches your feature.
