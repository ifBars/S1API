# S1Interop Compiler

The S1Interop compiler lets you use the game's own `ScheduleOne` types next to S1API without writing any IL2CPP code. You write ordinary C# against the Mono game, and one build gives you a DLL for Mono and a DLL for IL2CPP.

This page has everything you need to use it in an S1API mod: setup, writing code, releasing, limits and troubleshooting.

> [!IMPORTANT]
> The compiler needs S1API 3.3.0 or later and is experimental. 3.3.0 is still in beta, so for now add `-Beta` to the setup script, as shown below.

## Do you need it?

Only if your mod uses game types. A mod that stays on S1API's wrappers ships **one** DLL that runs on both runtimes, and does not need the compiler. A mod built with the compiler ships **two** DLLs, one per runtime. [Cross-Compatibility](api-overview.md#pick-an-approach) compares the approaches.

## What you need

- The .NET 8 SDK or later.
- A Mono install and an IL2CPP install of the **same game version**, in separate folders, with MelonLoader in both.
- The IL2CPP install launched once with MelonLoader, so that it has generated its assemblies.

The Mono versions of the game are the `alternate` and `alternate-beta` Steam branches. The default and `beta` branches are IL2CPP. Steam keeps one branch installed at a time, so copy the game folder before you switch branches.

You do not install S1Interop yourself. The template pins the right version and the setup script restores it.

## Create a project

`dotnet new s1api` comes from [S1APITemplate](https://github.com/ifBars/S1APITemplate). Install the template once per computer, and keep its folder:

```powershell
git clone https://github.com/ifBars/S1APITemplate
dotnet new install .\S1APITemplate
```

Then go to the folder where you keep your mods, create a project with `--compiler` and set it up:

```powershell
dotnet new s1api -n MyMod --compiler
Set-Location .\MyMod
.\setup.ps1 -Beta
```

If one of these commands fails, see [If a command fails](quickstart.md#if-a-command-fails).

The setup script finds your two game installs and prints them. If it picked the wrong ones, pass them yourself:

```powershell
.\setup.ps1 -Beta -MonoPath "<mono-install>" -Il2CppPath "<il2cpp-install>" -Force
```

`-Beta` downloads the newest S1API beta from GitHub and builds against it, because betas are not on NuGet. Your installs have to be on the game's beta branches. Once S1API 3.3.0 is released, leave `-Beta` out.

## Build

```powershell
dotnet build .\MyMod.csproj -c DualRuntime
```

`DualRuntime` is the only configuration in a compiler project. One build writes both DLLs:

| File | Runs on |
| --- | --- |
| `bin/DualRuntime/Mono/netstandard2.1/MyMod_Mono.dll` | Mono only |
| `bin/DualRuntime/Il2Cpp/net6.0/MyMod_Il2cpp.dll` | IL2CPP only |

To try the mod, copy the DLL for each runtime into that install's `Mods` folder. S1API has to be installed there too, with all its folders. To have every build copy the DLLs for you, run the setup script with `-EnableDeployment -Force`.

## Write code

Use the game's types by their normal Mono names. Do not write `Il2CppScheduleOne`, `#if IL2CPP`, `Il2CppSystem` collections, `.Cast<T>()` or `.TryCast<T>()`. The compiler handles those differences.

The examples below come from one mod that was built with the compiler and run on both runtimes.

### Mix S1API and game types

Get the game's object from an S1API wrapper with `ToS1()`, or use the game's classes directly. Normal casts and `is` checks work.

```csharp
using MelonLoader;
using ScheduleOne.Employees;
using ScheduleOne.NPCs;
using ScheduleOne.PlayerScripts;

Player player = S1API.Entities.Player.Local!.ToS1();

foreach (NPC npc in NPCManager.NPCRegistry)
{
    if (npc is Employee employee)
        MelonLogger.Msg($"{employee.FirstName} is an employee");
}
```

[Direct Game Access](direct-game-access.md#getting-the-game-object) lists what `ToS1()` and `FromS1` return.

### Use private members

Private fields and methods of game types are available without reflection or a publicizer:

```csharp
MoneyManager money = NetworkSingleton<MoneyManager>.Instance;
MelonLogger.Msg($"{money._ledger.Count} transactions in the ledger");
```

`NetworkSingleton<T>` is in `ScheduleOne.DevUtilities` and `MoneyManager` is in `ScheduleOne.Money`. Private *virtual* members, and private fields that share a name with an event or property, are not opened up.

### Subscribe to game events

```csharp
NetworkSingleton<TimeManager>.Instance.onMinutePass += OnMinutePass;

// Later, with the same method:
NetworkSingleton<TimeManager>.Instance.onMinutePass -= OnMinutePass;
```

### Patch with Harmony

Write ordinary Harmony patches:

```csharp
[HarmonyPatch(typeof(MoneyManager), nameof(MoneyManager.ChangeCashBalance))]
public static class CashPatch
{
    private static void Postfix(float change)
    {
        MelonLogger.Msg($"Cash changed by {change}");
    }
}
```

IL2CPP copies some small methods into their callers. A patch on such a method applies without an error but never runs when the game calls it. If a patch works on Mono and stays silent on IL2CPP, patch a larger method that calls it. Transpilers do not work on IL2CPP game methods.

### Add components and coroutines

Your own `MonoBehaviour` classes need no registration or special constructor:

```csharp
public class PlayerLight : MonoBehaviour
{
    private Light _light = null!;

    private void Awake()
    {
        GameObject lightObject = new GameObject("MyMod light");
        lightObject.transform.SetParent(transform, false);
        _light = lightObject.AddComponent<Light>();
        _light.range = 10f;
    }

    private void Update()
    {
        _light.enabled = Input.GetKey(KeyCode.F9);
    }
}
```

Add it with `player.gameObject.AddComponent<PlayerLight>()`. Start coroutines as usual, with `MelonCoroutines.Start(...)` or `StartCoroutine(...)`.

### Find game members

Your editor completes the Mono game API. To see how the game uses a member, open the Mono install's `Schedule I_Data/Managed/Assembly-CSharp.dll` in a .NET decompiler. Ignore the generated files under `obj`; changes there are lost.

## Move an existing mod

The compiler needs files from [S1APITemplate](https://github.com/ifBars/S1APITemplate): a `.csproj` that runs it, the `.s1interop` and `.config` folders, and the `setup.ps1` script. How you get them depends on your project.

Open your project folder and look for `setup.ps1`:

| What you find | What to do |
| --- | --- |
| A `setup.ps1` with `$Beta` in its `param(...)` list at the top | Your project already has everything. [Turn the compiler on](#turn-the-compiler-on). |
| A `setup.ps1` without `$Beta` | Your project comes from an older template. [Move your code into a new project](#move-your-code-into-a-new-project). |
| No `setup.ps1` | Your project didn't come from the template. [Move your code into a new project](#move-your-code-into-a-new-project). |

### Turn the compiler on

1. In your `.csproj`, change `UseS1InteropCompiler` to `true`:

   ```xml
   <UseS1InteropCompiler>true</UseS1InteropCompiler>
   ```

2. Run the setup script again. `-Force` lets it replace the `local.build.props` file it wrote the first time:

   ```powershell
   .\setup.ps1 -Beta -Force
   ```

3. Build the project file instead of the solution, which doesn't list `DualRuntime`:

   ```powershell
   dotnet build .\MyMod.csproj -c DualRuntime
   ```

Your code does not change.

### Move your code into a new project

Your old project stays as it is, so you can go back to it.

1. Get the current template. If you never installed it, do that as shown in [Create a project](#create-a-project). If you did, update your copy from the folder that contains it:

   ```powershell
   git -C .\S1APITemplate pull
   dotnet new install .\S1APITemplate --force
   ```

2. Create a project with your mod's name in a new, empty location. `--compiler` is the template's option that turns the compiler on:

   ```powershell
   dotnet new s1api -n MyMod --compiler
   Set-Location .\MyMod
   .\setup.ps1 -Beta
   ```

3. In the **new** project, delete `Core.cs` and the `Utils` folder. They are the template's example mod, and your own code replaces them.
4. Copy your source files and embedded resources from the old project into the new one. Don't copy `bin`, `obj`, or the old `.csproj`, `.sln`, `setup.ps1` and `local.build.props`.
5. In the new `.csproj`, add your embedded resources and third-party references. The game, Unity, MelonLoader, Harmony and S1API are already referenced.
6. Build it:

   ```powershell
   dotnet build .\MyMod.csproj -c DualRuntime
   ```

If the build reports `CS0579` (duplicate attribute), your old project has an `AssemblyInfo.cs`. Keep its `Melon...` lines and delete the `Assembly...` ones.

### Code with `#if MONO` or `#if IL2CPP`

**The compiler uses your Mono code for both runtimes.** Inside `#if MONO` / `#else` blocks it takes the `MONO` side, and it skips `#if IL2CPP` blocks. If an IL2CPP block contains a feature the Mono side lacks, move that feature into the shared code. You can then delete the IL2CPP blocks.

### Third-party libraries

A library that never exposes game types needs one normal `Reference`. A library that ships a Mono and an IL2CPP build needs both, with the **same file name**:

```xml
<ItemGroup>
  <Reference Include="lib\mono\SomeLibrary.dll" Private="false" />
  <S1InteropNativeReference Include="lib\il2cpp\SomeLibrary.dll" />
</ItemGroup>
```

S1API itself is already set up this way in the template.

## Release your mod

Before you publish, run the mod on both runtimes and use its features there. A successful build does not prove that it works in game.

- **Upload both DLLs and label them**, for example `MyMod-1.0.0-Mono.zip` and `MyMod-1.0.0-Il2Cpp.zip`, each with its DLL in a `Mods` folder.
- **List S1API 3.3.0 or later as a dependency.** Its release includes `UserLibs/S1Interop.Runtime.dll`, which the IL2CPP DLL needs. You do not have to ship that file. The Mono DLL does not use it.
- **Tell players which file to take.** The default and `beta` Steam branches need the IL2CPP one, and `alternate` and `alternate-beta` need the Mono one.
- Do not ship game assemblies, `local.build.props` or the rest of the `bin` folder.
- In source control, keep `.config/dotnet-tools.json` and the `.s1interop` folder. Both belong to the pinned compiler version.

The compiler puts no license requirements on your mod. You can release it under any license, including a closed-source one.

## After a game update

1. Update both installs to the same game version.
2. Launch the IL2CPP install once with MelonLoader, then close it.
3. Update S1API: for a beta, run `.\setup.ps1 -Beta -Force`.
4. Rebuild and test again on both runtimes.

## Limits

- **`List<T>` of game objects returned by S1API.** Assign it with `var`. An explicitly typed local does not compile for IL2CPP yet.
- **`Guid` values from the game.** Comparing one with your own `Guid` fails with `CS0019`, and assigning one to a `Guid` variable fails with `CS0029`. Compare their `ToString()` results instead.
- **Reflection on game types.** Looking up a field by a fixed name works in common cases. Names built at runtime and Harmony's `Traverse` have gaps. Access the member directly where you can.
- **Unusual collections.** Lists and dictionaries of game objects work. Nested collections and some generic code around them may not.
- **Components.** Generic or nested `MonoBehaviour` classes are not supported, and only simple types, Unity objects and arrays of those can be serialized fields.
- **Two S1API members differ between the runtimes.** The `WrappedAssetBundle` constructor takes a different bundle type on IL2CPP, and the obsolete `ProductDefinition.DrugTypes` has a different return type. Use `DrugTypeValues` instead of the second one.
- **Code the game does not ship.** IL2CPP builds of the game leave out methods the game never uses, and the compiler cannot bring them back.

The compiler reports many unsupported cases as build errors, but some only show up in game.

## Troubleshooting

Start with the first error in the build output or in `MelonLoader/Latest.log`.

| Problem | What to do |
| --- | --- |
| `NU1102`: unable to find `S1API.Forked` 3.3.0 | S1API 3.3.0 is not on NuGet yet. Run `.\setup.ps1 -Beta -Force`. |
| "The S1Interop compiler needs both game installs" | Run the setup script again with `-MonoPath`, `-Il2CppPath` and `-Force`. |
| "UseS1InteropCompiler is on, so build ... with '-c DualRuntime'" | Build with `-c DualRuntime`. If your solution does not list it, build the `.csproj`. |
| The `s1interop` tool is missing | Run `dotnet tool restore` in the project folder. |
| The build says the game versions do not match, or that the generated IL2CPP assemblies are missing or outdated | Put both installs on the same game version and launch the IL2CPP one once with MelonLoader. |
| `S1C900`: ambiguous assembly identity, or `S1C910` | The Mono and IL2CPP builds of a library do not pair up. Give both the same file name and take them from the same release. |
| `CS7069`: a type "claims it is defined in 'Assembly-CSharp'" | The build uses the wrong runtime's DLL of a library. Reference both of its builds as shown in [Third-party libraries](#third-party-libraries). |
| Another `S1IC` or `S1C` error | The compiler does not support that code. Try a simpler form, such as direct member access instead of reflection. |
| The IL2CPP mod does not load and the log names `S1Interop.Runtime` | Reinstall S1API with its `UserLibs` folder. |
| A feature works on Mono but not on IL2CPP | Check for a [Harmony patch on a small method](#patch-with-harmony) first. |

If you are stuck, [open an S1API issue](https://github.com/ifBars/S1API/issues) with the first error, the code that causes it, and your game and S1API versions.

## Use the compiler without the template

The template is the supported setup, and moving your code into a template project is usually the quickest way. If you maintain your own compiler project, reference `S1API.Forked` 3.3.0 or later. The package adds S1API's IL2CPP build for you.

To use a beta there, download the `S1API-Forked-...zip` from [GitHub Releases](https://github.com/ifBars/S1API/releases) and copy its two S1API DLLs into your project under the same file name:

- `Mods/S1API.Mono.MelonLoader.dll` to `lib/mono/S1API.dll`
- `Mods/S1API.Il2Cpp.MelonLoader.dll` to `lib/il2cpp/S1API.dll`

Then replace the `S1API.Forked` package reference with these items:

```xml
<ItemGroup>
  <Reference Include="lib\mono\S1API.dll" Private="false" />
  <S1InteropNativeReference Include="lib\il2cpp\S1API.dll" />
</ItemGroup>
```

Keep the path in `Include` as shown. With `Include="S1API"` and a `HintPath`, the Mono build can pick up the IL2CPP DLL from your project folder and fail with `CS7069`.
