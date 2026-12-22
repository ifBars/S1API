# Direct Game Access

S1API wraps the parts of the game it owns. When you need something it has no wrapper for, you can get the game's own object from a wrapper and work with it directly. This page covers how, and what it costs.

> [!IMPORTANT]
> This is an opt-in tier and it is experimental. A mod that stays inside S1API's wrappers keeps working on Mono and IL2CPP from one build. A mod that touches game types does not, unless it is built with the S1Interop source compiler described below.

## Getting the game object

Wrappers that hold one game object have a `ToS1()` method. It returns the object the wrapper is built around.

```csharp
using S1API.Entities;

NPC npc = NPC.All.First(n => n.ID == "donna_martin");
ScheduleOne.NPCs.NPC gameNpc = npc.ToS1();
```

Some wrappers also go the other way with a static `FromS1`:

| Call | Result |
| --- | --- |
| `NPC.FromS1(gameNpc)` | The tracked wrapper, or `null` if S1API does not track that NPC. Wrappers for base-game NPCs are created on first use, so call `NPC.Get(id)` or `NPC.All` lookups first if you need one. |
| `Player.FromS1(gamePlayer)` | The tracked wrapper, or `null` if S1API does not track that player. |
| `ItemDefinition.FromS1(gameDefinition)` | A new wrapper of the type `ItemManager.GetDefinition` returns for that item. |
| `ItemInstance.FromS1(gameInstance)` | A new `ProductInstance`, `CashInstance` or `ItemInstance`. |

Both directions return `null` for `null`. A few `ToS1()` members can also return `null` because the wrapper has not found its game object yet, for example a delivery location that is looked up by name. Their return type is nullable.

Every one of these members carries `[DirectGameAccess]`, so you can find them all in the API reference and in your IDE.

## What it costs

The type in a `ToS1()` signature is the game's own class on Mono and an `Il2Cpp` proxy class on IL2CPP. Those are different types in different assemblies. A mod compiled against one does not load on the other.

The package warns you when this applies. A build that calls one of these members without the S1Interop compiler gets warning `S1IC050` at the call. The warning comes from the `S1Interop.Analyzers` package, which `S1API.Forked` brings with it.

The warning is a reminder, not an error, and it does not mean your code is wrong. If your mod already builds once per runtime and handles the difference itself, as mods that call `GameDateTime.ToS1()` do today, keep doing that and add this to the project file:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);S1IC050</NoWarn>
</PropertyGroup>
```

You have two ways to work with these members:

| Approach | What you write | What you ship |
| --- | --- | --- |
| Two builds by hand | Runtime-specific code behind `#if`, with IL2CPP casts, delegates and collections handled yourself. Suppress `S1IC050` with `<NoWarn>`. | One DLL per runtime. |
| S1Interop source compiler | Ordinary `ScheduleOne.*` code, written once. | One DLL per runtime, built from the same source. |

## Building each runtime by hand

The package's normal compile reference is the Mono build of S1API. That is right for wrapper-only code on either runtime, but a direct-access member has a different signature in the IL2CPP build, so an IL2CPP configuration that calls one fails against the Mono build with `CS7069` (a type "claims it is defined in 'Assembly-CSharp', but it could not be found").

Compile your IL2CPP configuration against S1API's IL2CPP build instead. The package carries it and exposes its path as `$(S1ApiIl2CppAssembly)`:

```xml
<ItemGroup Condition="'$(Configuration)' == 'Mono'">
  <PackageReference Include="S1API.Forked" Version="x.y.z" />
</ItemGroup>
<ItemGroup Condition="'$(Configuration)' == 'Il2Cpp'">
  <PackageReference Include="S1API.Forked" Version="x.y.z" ExcludeAssets="compile" />
  <Reference Include="$(S1ApiIl2CppAssembly)" Private="false" />
</ItemGroup>
```

Use your own configuration names. A project that already references the two S1API DLLs by path, one per configuration, needs no change.

## Building with S1Interop

[S1Interop](https://ifbars.github.io/S1Interop/) compiles one source tree into a Mono DLL and an IL2CPP DLL. Follow its [first mod guide](https://ifbars.github.io/S1Interop/articles/first-mod.html) to create a compiler project, then add S1API:

```xml
<ItemGroup>
  <PackageReference Include="S1API.Forked" Version="x.y.z" />
</ItemGroup>
```

The package carries S1API's IL2CPP build next to the Mono one and tells the compiler about it. You do not reference the IL2CPP build yourself. Use a package version that includes this tier; earlier packages contain only the Mono build and fail the IL2CPP build with missing-type errors.

Build once for each runtime:

```console
dotnet build -c Release -p:S1InteropCompilerRuntime=Mono
dotnet build -c Release -p:S1InteropCompilerRuntime=Il2Cpp
```

The IL2CPP output needs `S1Interop.Runtime.dll` in the player's `UserLibs` folder. S1API ships that file in its release packages, so a player who has S1API installed already has it.

## Limits

- **Two S1API members differ between the runtimes.** The `WrappedAssetBundle` constructor takes a different bundle type on IL2CPP, and the obsolete `ProductDefinition.DrugTypes` has a different return type (use `DrugTypeValues`). The IL2CPP build fails with a compile error if you use either.
- **`List<T>` of game objects returned by S1API.** Assign it with `var`. An explicitly typed local does not compile for IL2CPP yet.
- **Game internals change between game versions.** S1API's wrappers are kept working across updates. Your direct game code is yours to keep working.
- **Test on both runtimes.** A build passing for IL2CPP does not prove that the code behaves the same in game.

## When to use which

Use the wrapper when S1API has one. Use `ToS1()` when you need one field, method or event that S1API does not expose, and consider [opening an issue](https://github.com/ifBars/S1API/issues) so it can get a wrapper. If most of your mod is direct game code, S1Interop alone may suit it better than S1API.
