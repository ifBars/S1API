# Direct Game Access

S1API wraps the parts of the game it owns. When you need something it has no wrapper for, you can get the game's own object from a wrapper and work with it directly. This page covers how, and what it costs.

> [!IMPORTANT]
> This is an opt-in tier, new in S1API 3.3.0, and it is experimental. A mod that stays inside S1API's wrappers ships one DLL for Mono and IL2CPP. A mod that uses game types ships two DLLs, one per runtime. The S1Interop compiler described below builds both from one source. [Cross-Compatibility](api-overview.md#pick-an-approach) compares the approaches.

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
| [S1Interop compiler](#building-with-s1interop) | Ordinary `ScheduleOne.*` code, written once. No `#if` and no `Il2Cpp` names. | One DLL per runtime, built from the same source. |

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

[S1Interop](https://ifbars.github.io/S1Interop/) compiles one source tree into a Mono DLL and an IL2CPP DLL. You write against the Mono game types, and the compiler handles the IL2CPP side.

You need:

- The .NET 8 SDK or later.
- A Mono and an IL2CPP install of the same game version, with MelonLoader in both.
- The IL2CPP install launched once with MelonLoader, so that it has generated its assemblies.

### With the template

[S1APITemplate](https://github.com/ifBars/S1APITemplate) sets the compiler up for you. [Install the template](quickstart.md#create-a-mod-project), then create a project with `--compiler`:

```powershell
dotnet new s1api -n MyMod --compiler
Set-Location .\MyMod
.\setup.ps1
dotnet tool restore
dotnet build .\MyMod.csproj -c DualRuntime
```

`DualRuntime` is the only configuration in this project. One build writes both DLLs under `bin/DualRuntime/`:

| File | Runs on |
| --- | --- |
| `MyMod_Mono.dll` | Mono only |
| `MyMod_Il2cpp.dll` | IL2CPP only |

Publish both and label them. Unlike a `CrossCompat` DLL, neither one runs on the other runtime.

To turn the compiler on in a project you already created from the template, set this in its `.csproj` and build the `.csproj` with `-c DualRuntime`:

```xml
<UseS1InteropCompiler>true</UseS1InteropCompiler>
```

If your project came from an older copy of the template without that property, create a new project with `--compiler` and move your code into it.

### In your own project

Follow S1Interop's [first mod guide](https://ifbars.github.io/S1Interop/articles/first-mod.html) to create a compiler project, then add S1API:

```xml
<ItemGroup>
  <PackageReference Include="S1API.Forked" Version="x.y.z" />
</ItemGroup>
```

The package carries S1API's IL2CPP build next to the Mono one and tells the compiler about it. You do not reference the IL2CPP build yourself. This needs `S1API.Forked` 3.3.0 or later; earlier packages contain only the Mono build and fail the IL2CPP build with missing-type errors.

Build once for each runtime:

```console
dotnet build -c Release -p:S1InteropCompilerRuntime=Mono
dotnet build -c Release -p:S1InteropCompilerRuntime=Il2Cpp
```

### What players need

The IL2CPP DLL needs `S1Interop.Runtime.dll` in the game's `UserLibs` folder. S1API releases include that file from 3.3.0-beta.3 on, so a player who installed all of S1API's folders already has it. The Mono DLL does not need it.

### Using a beta release

S1API betas are not on NuGet. Until 3.3.0 is released, a compiler project fails to restore with `NU1102`. Use the beta's DLLs from GitHub instead.

In a template project, let the setup script do it:

```powershell
.\setup.ps1 -Beta
dotnet build .\MyMod.csproj -c DualRuntime
```

It downloads the newest S1API beta and points the project at it. Add `-Force` if you already ran the script once. If `setup.ps1` has no `-Beta` option, copy the current one from [S1APITemplate](https://github.com/ifBars/S1APITemplate).

In your own compiler project:

1. Download the `S1API-Forked-...zip` of 3.3.0-beta.3 or later from [GitHub Releases](https://github.com/ifBars/S1API/releases).
2. Copy its two S1API DLLs into your project and give both the same file name. The compiler pairs them by name, and stops with `S1C900` if the names differ.
   - `Mods/S1API.Mono.MelonLoader.dll` to `lib/mono/S1API.dll`
   - `Mods/S1API.Il2Cpp.MelonLoader.dll` to `lib/il2cpp/S1API.dll`
3. Replace the `S1API.Forked` package reference with these items:

```xml
<ItemGroup>
  <Reference Include="lib\mono\S1API.dll" Private="false" />
  <S1InteropNativeReference Include="lib\il2cpp\S1API.dll" />
</ItemGroup>
```

Keep the path in `Include` as shown. With `Include="S1API"` and a `HintPath`, the Mono build can pick up the IL2CPP DLL from your project folder and fail with `CS7069`.

Either way, both game installs have to be on the beta that the S1API release targets. Go back to the package once 3.3.0 is on NuGet. In a template project, `.\setup.ps1 -Force` does that.

## Limits

- **Two S1API members differ between the runtimes.** The `WrappedAssetBundle` constructor takes a different bundle type on IL2CPP, and the obsolete `ProductDefinition.DrugTypes` has a different return type (use `DrugTypeValues`). The IL2CPP build fails with a compile error if you use either.
- **`List<T>` of game objects returned by S1API.** Assign it with `var`. An explicitly typed local does not compile for IL2CPP yet.
- **Game internals change between game versions.** S1API's wrappers are kept working across updates. Your direct game code is yours to keep working.
- **Test on both runtimes.** A build passing for IL2CPP does not prove that the code behaves the same in game.

## When to use which

Use the wrapper when S1API has one. Use `ToS1()` when you need one field, method or event that S1API does not expose, and consider [opening an issue](https://github.com/ifBars/S1API/issues) so it can get a wrapper. If most of your mod is direct game code, S1Interop alone may suit it better than S1API.
