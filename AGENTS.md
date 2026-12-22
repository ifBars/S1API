# Repository Guidelines

S1API is a cross-runtime modding API for Schedule I. Mods built against it must
behave the same on the IL2CPP (default game branch) and Mono (`alternate`
branch) builds, without touching native game types. Most rules below exist to
protect that promise and the mods that already depend on it.

Read these alongside this file:

- [`CONTRIBUTING.md`](CONTRIBUTING.md): issue-first workflow, building, PR expectations and how reviews work.
- [`CODING_STANDARDS.md`](CODING_STANDARDS.md): naming, layout and API design rules.
- [`VERSIONING.md`](VERSIONING.md): the authoritative release, hotfix and branch policy.
- [`.github/GAME_UPDATES.md`](.github/GAME_UPDATES.md): how game updates are tracked and ported.
- [`.github/ASSEMBLY_CACHES.md`](.github/ASSEMBLY_CACHES.md): CI game-assembly caches.

## Project Structure

`S1API.sln` contains three projects:

- `S1API/`: the modding API, grouped by gameplay domain (`S1API/Entities`, `S1API/Items`, `S1API/Vehicles`, ...). Runtime glue, Harmony patches and helpers live under `S1API/Internal/` (`S1API.Internal.*`).
- `S1APILoader/`: the loader shim that picks the matching runtime build.
- `S1API.Tests/`: xUnit contract and compatibility tests. This is the only test implementation committed to the repository.

DocFX sources are in `S1API/docs/` and publish to `_site/`. Branding assets live under `Public/`. Copy `example.build.props` to the ignored `local.build.props` to point builds at local game installs. Agent skills for S1API consumers live in `skills/`.

## Branches, Labels and Scope

- Normal fixes and features target `stable`. Use `beta` only for work that depends on a Schedule I game beta.
- Game-version ports go through `feat/game-X.Y.Z-port`, tracked by the automatic *Game update X.Y.Z* issue. See `GAME_UPDATES.md`.
- The `game update` label is reserved for the PR that merges `beta` into `stable`. Individual fixes get `bug`/`enhancement`, `beta` when they need beta assemblies in CI, and a topic label (`npcs`, `products`, `quests`, `saveables`, ...).
- One problem per PR. Keep unrelated cleanup, refactors and drive-by fixes out of the diff and file them separately.
- Leave PRs open. Merge, tag or release only when explicitly asked.
- Do not modify `.github/workflows/` as part of an unrelated change.

## Research Before Editing

Confirm the native behavior you are wrapping before changing S1API:

1. Find the upstream type, member and call flow in the decompiled game source for **both** runtimes (`ScheduleOne.*` on Mono, `Il2CppScheduleOne.*` on IL2CPP). When working inside the ScheduleOne workspace, the sibling folders under `../` hold this source; the `schedule-one-modding` skill (`../.agents/skills/`) covers the research workflow when available.
2. Check the existing S1API wrapper, helper, event and test for the same area. Extend the established seam rather than adding a parallel one.
3. Reproduce a reported bug through the supported mod lifecycle before fixing it. If a mod bypasses the documented API, fix the mod's usage rather than bending S1API around it.

Example: to add an hour-pass event to `TimeManager`, search the game source for `onHourPass` and `TimeManager` in both runtimes to confirm naming, signature and invocation timing, then look at how the existing `TimeManager` events are wrapped.

## Dual-Runtime Pitfalls

These pass Mono and unit tests but break on IL2CPP. Check for them in every change that touches native code:

- **Managed casts on wrappers.** `Registry.GetItem(id) as ProductDefinition` (or any `as`/`is` against a native-derived type) silently returns `null` on IL2CPP for vanilla items. Use `CrossType.Is`/`CrossType.As` (`S1API.Internal.Utils`), `NativeRegistryLookup.TryGet<T>` or `TryCast<T>()`.
- **`GetComponentInParent<T>(bool includeInactive)`** throws `VerificationException` on IL2CPP. Walk up from `transform` itself (it is checked too) through each `parent`, calling `GetComponent<ConcreteType>()`, which also finds inactive objects. See `CustomizationShopBuilder.IsAppliedBarberCategory`.
- **Folded native bodies (ICF).** IL2CPP folds identical trivial methods (`return true`, one-line getters/setters) into one native function. A Harmony detour on a folded body runs for every sharer and crashes before the patch body executes. Check every new IL2CPP patch target for shared RVAs. Restrict an unsafe target to Mono with Harmony `Prepare(MethodBase)` and observe the state another way on IL2CPP (for example, polling).
- **Inlining.** A small native method can be inlined into its caller, so a patch on it never fires on IL2CPP. Check the caller's disassembly when behavior depends on the patch running.
- **Delegates and events.** Share event-registration state by native component identity so a handler added through one wrapper instance can be removed through another.
- **Leaking native types.** Public signatures, event args and generic arguments must never expose `ScheduleOne.*`, `Il2CppScheduleOne.*` or Il2CppInterop types. CI fails the build when they do. The only exception is a wrapper's `ToS1()` or `FromS1()` member marked `[DirectGameAccess]`.

## Build and Test

Mono and IL2CPP share `obj/project.assets.json`, so restore, build and test each configuration **serially**:

```powershell
dotnet restore S1API.sln -p:Configuration=MonoMelon
dotnet build S1API.sln -c MonoMelon --no-restore -p:AutomateLocalDeployment=false
dotnet test S1API.Tests/S1API.Tests.csproj -c MonoMelon --no-restore --no-build

dotnet restore S1API.sln -p:Configuration=Il2CppMelon
dotnet build S1API.sln -c Il2CppMelon --no-restore -p:AutomateLocalDeployment=false
dotnet test S1API.Tests/S1API.Tests.csproj -c Il2CppMelon --no-restore --no-build
```

- `NETSDK1005` means the other configuration's restore is in `project.assets.json`. Restore the configuration you are about to build.
- Thousands of unresolved Unity/MelonLoader references in a fresh worktree mean `local.build.props` is missing. Copy it privately; never commit it.
- Always pass `-p:AutomateLocalDeployment=false` unless you intend to deploy into a live game install.
- During iteration, run the narrowest test filter. Run the complete suite for each runtime once, at the end.
- `docfx docfx.json` (inside `S1API/`) regenerates the docs when public XML docs change.

Tests that touch process-wide static state (NPC readiness, registries, catalogs) belong in an `[CollectionDefinition(Name, DisableParallelization = true)]` collection and must reset that state in `finally`. Do not construct live IL2CPP wrappers in the standalone test host; when a path needs `GameAssembly`, say so in the PR instead of adding an unsafe test.

## Evidence

Keep these categories separate and never present one as another:

1. Source inspection.
2. Compile or static contract checks (build, ApiCompat, reflection tests).
3. Managed test-host execution (`S1API.Tests`).
4. Live Mono game run.
5. Live IL2CPP game run.

A green build is not proof of gameplay. Behavior that depends on Unity lifecycle, save/load, networking, UI, rendering or native interaction needs live evidence on each affected runtime. Multiplayer claims need both peers in the same lobby before the host loads, both reaching `Main`, and role-specific results. A trivial read-only forwarder can rely on the existing compile and test gates.

Runtime smoke mods, launchers, harnesses, disposable saves or installs, logs and screenshots stay local and ignored (including everything under `tests/Smoke/`). Never commit game assemblies, decompiled or generated wrapper source, AssetRipper output, saves or `local.build.props`. Summarize the scenario, runtime matrix and observed results in the PR description instead.

## Public API Stability and Compatibility

Treat every existing public or protected S1API member as a compatibility contract, including recently added APIs. Prefer additive, narrowly scoped changes and preserve existing mod behavior unless a maintainer explicitly approves a breaking change.

- **Source:** do not rename or remove public types or members, move them between namespaces, narrow accessibility, rename parameters (named arguments depend on them), add required parameters, or add overloads that make existing calls ambiguous.
- **Binary:** do not change existing signatures, return types, generic constraints, virtual/abstract shape, enum underlying values, or field/property shape. Add a new overload or member instead.
- **Behavior:** keep defaults, accepted inputs, null handling, validation order and timing, exception types, builder reuse behavior, registration ordering, duplicate/collision policy and no-op/fallback behavior. Do not turn a permissive path into a throwing one as incidental cleanup.
- **Identity:** registry keys, product and recipe IDs, save representations, network payloads and case-sensitivity rules are durable. Never change a stable identifier because another format looks cleaner.
- **Runtime parity:** a compatibility claim needs separate Mono and IL2CPP evidence when code crosses wrappers, delegates, collections, reflection, serialization, networking or Unity lifecycle.

When an API needs a replacement, keep the old member as a forwarding shim marked `[Obsolete("Use ... instead.", false)]` that preserves the old behavior. If compatibility cannot be preserved, stop and describe the exact break and migration impact for explicit approval before implementing it. New, unshipped API names can still be tightened before merge.

Do not disguise API changes as refactors, consistency fixes or nullable cleanup. Before changing surprising legacy behavior, check existing tests, docs, samples, release notes and native lifecycle behavior for mods that might rely on it.

The required `documentation` check runs the Mono contract suite, requires at least 80% public API documentation coverage, runs Microsoft ApiCompat against the target branch's assembly, and compares existing consumer source contracts. Do not suppress, disable or work around these checks. Only an `/approve-source-break` comment from ifBars accepts a reported source break.

## Logging

Keep logging to a minimum. Every line costs performance (string formatting and console/file I/O, often on the main thread). It also clutters `Latest.log`, the file users attach to bug reports, which makes real problems harder to find. Players see the MelonLoader console, not just mod authors, so S1API diagnostics stay hidden behind the debug flag unless a player or mod author needs to act on them.

- Every log line has to earn its place, including `Debug` lines. Log what helps diagnose a problem, not a narration of normal operation. Prefer one summary line over one line per item.

With verbose logging off, S1API should print at most three ordinary informational lines across a whole run; one startup line is usually enough.

- Route discovery, registration, binding, spawn, deferred-load, "applied"/"listed" and other lifecycle traces through `Log.Debug`. It only prints when `S1APIPreferences.EnableVerboseLogging` is on, and that setting is off by default.
- Never log at info on a hot path: every raised event, every frame or update tick, every peer in co-op, or every item, NPC, property or option on each load. Count the actual emissions across a full session with reloads; one line in a loop can exceed the budget by itself.
- Don't add a private `Info()`/`Log()` helper that forwards to `Logger.Msg`. Pick `Debug`, `Warning` or `Error` at each call site.
- Keep warnings and errors for things that need attention: a failed or dropped registration, a name or ID clash, a give-up after retries, a fallback the author should know about. Name the affected registration or operation, what failed or fell back, and the remedy when one is known.
- A warning once per save load is fine. Inside an update loop or retry timer, warn once per condition (or per key) and suppress repeats, while keeping independent failures visible.
- Do not repeat a prefix the `Log` instance already adds.

## Commits and Pull Requests

- Conventional Commits with a scope: `fix(vehicles): ...`, `feat(npcs): ...`, `docs(phoneapp): ...`, `ci: ...`, `chore: ...`. Imperative and single-purpose.
- Follow the issue-first workflow in `CONTRIBUTING.md`. Use `Fixes #123` for a complete resolution and `Refs #123` for partial work.
- Fill in every section of `.github/pull_request_template.md`: linked issue, checklist, summary, **Compatibility**, Mono and IL2CPP validation, runtime evidence and documentation. Report only checks that actually ran.
- Add follow-up commits for review changes. Do not rebase, squash or force-push a branch under review unless asked.
- When replying to review comments, lead with the disposition and evidence: "Applicable, fixed in `abc1234`: ..." or "Not applicable: ..." with the concrete reason. Resolve only threads that are actually addressed.

## Release and Versioning

Always follow [`VERSIONING.md`](VERSIONING.md) for releases, hotfixes, tags, branch planning and version bumps. Do not improvise an alternative flow.

- Every shipped version gets a `releases/x.y.z` branch pointing at its exact tagged commit.
- Hotfixes start a new `releases/x.y.(z+1)` branch; never add commits to a tagged release branch.
- A release is not done at tag push or green CI. Wait for the publish jobs, then check the published assets, metadata and hashes.
