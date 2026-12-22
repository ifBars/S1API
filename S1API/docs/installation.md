# Installing S1API

S1API can be installed as a runtime dependency for players or referenced as a NuGet package by mod developers. The standard package includes S1API and S1APILoader so the correct runtime build is selected when Schedule One starts.

## For mod users

1. Install MelonLoader for Schedule One, following the [official MelonLoader guide](https://melonwiki.xyz/#/README).
2. Download the latest stable S1API release from one of the release channels:
   - [GitHub Releases](https://github.com/ifBars/S1API/releases)
   - [Nexus Mods](https://www.nexusmods.com/schedule1/mods/1194)
   - [Thunderstore](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/)
3. Copy the packaged `Mods`, `Plugins` and `UserLibs` folders into your Schedule One game directory. Older releases have no `UserLibs` folder.
4. Launch Schedule One and check the MelonLoader console for S1API startup messages.

> [!TIP]
> Stable releases are recommended for most players. If you are using Schedule One's beta game build, beta S1API pre-releases are on the [GitHub Releases page](https://github.com/ifBars/S1API/releases) and are marked **Pre-release**. These are packaged GitHub releases, not workflow-run artifacts; see [Release Channels](release-channels.md).

## For mod developers

The quickest route is the [S1APITemplate](https://github.com/ifBars/S1APITemplate) project; [Quickstart](quickstart.md) shows how to use it. For a manual setup, add the NuGet package to your mod project:

```xml
<PackageReference Include="S1API.Forked" Version="*" />
```

You can also install it from the command line:

```bash
dotnet add package S1API.Forked
```

> [!WARNING]
> Do not reference Schedule One's `Assembly-CSharp.dll` in a mod that should ship as one DLL. A DLL that uses the game's own types runs on one runtime only.

If your mod needs those types, use the S1Interop compiler. It builds a Mono DLL and an IL2CPP DLL from one source. [Cross-Compatibility](api-overview.md#pick-an-approach) helps you choose, and [S1Interop Compiler](s1interop-compiler.md) covers the setup.

## How S1APILoader works

S1API ships runtime-specific builds and a small loader shim. At startup, S1APILoader detects the active Schedule One runtime and loads the matching S1API assembly so your mod can depend on a single framework package.

## Next steps

- Build a minimal mod in [Quickstart](quickstart.md).
- Choose between one DLL and one per runtime in [Cross-Compatibility](api-overview.md).
- Browse the generated [API reference](../api/S1API.yml).
