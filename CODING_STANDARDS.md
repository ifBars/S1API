# Coding Standards

These standards keep S1API consistent and predictable for the mods that depend on it.
They aren't meant to be a headache. If you think one is wrong for your case, say so in
the issue or PR and we can talk about it.

Before contributing, read the code around the area you're changing. Most questions
about naming, structure or which helper to use are answered by what's already there.

See [VERSIONING.md](VERSIONING.md) for branch and release policy, and
[CONTRIBUTING.md](CONTRIBUTING.md) for the PR workflow.

## File and Namespace Structure
* Every class lives in a namespace that matches its folder.
* Internal API code goes in `S1API.Internal` sub-namespaces.
```C#
namespace S1API.Internal.Utils { ... }
```

## Naming Conventions
* Naming follows the default JetBrains Rider suggestions.
* **PascalCase** for class names, methods, properties, and non-private fields.
* **camelCase** for local variables and private fields.
* Prefix private and internal fields with `_`.
```C#
private int _myInteger;
internal string _name;
internal object _gameBuilding;
```
* Internal wrapper members that reference game types use PascalCase with an `S1` prefix (e.g., `S1ItemInstance`, `S1ItemDefinition`, `S1LandVehicle`).
```C#
internal readonly S1ItemFramework.ItemInstance S1ItemInstance;
internal S1ItemFramework.ItemDefinition S1ItemDefinition { get; }
```
* Static readonly fields use PascalCase (e.g., `All`, `Logger`).
```C#
internal static readonly List<Building> All = new List<Building>();
private static readonly Log Logger = new Log("Namespace");
```
* Enums are not prefixed with `E`.
* Prefer enums over strings where possible (e.g. "Low" -> `CustomerStandard.Low`). Reuse an existing enum rather than introducing raw-int sentinels.
* Public types in a domain share its prefix. NPC types are `NPC*` (`NPCNoiseEvent`, `NPCNoiseType`), not `Npc*`. Check the neighbouring types before naming a new one; a rename after release is a breaking change.
* Reuse the naming already in the codebase. Avoid generic `SomeManager`, `SomeHandler` or `SomeSystem` names.

## Access Modifiers
* Internal classes are marked `internal` so they don't confuse modders.
* Modder-facing classes, methods and properties are `public`.
* Use `protected` when modders should override a member but not call it from outside, as `NPC` does.
* Use `sealed` on classes that aren't meant to be inherited, such as wrapper classes.
```C#
public sealed class Building { ... }
```
* Always write access modifiers explicitly.
* Use properties, not public fields, for modder-facing state.
* Test-only hooks (`*ForTesting`) stay `internal` and must not change production behavior.

## Formatting
* Arrow members (`=>`) are for simple methods and properties. Put the body on the next line, indented once.
```C#
// property example
public string Name =>
    S1NPC.FullName;

// method example
public float AddNumbers(float a, float b) =>
    a + b;
```
* Use `readonly` or `const` for immutable values. Internal readonly fields hold immutable references to game objects.
```C#
internal readonly S1ItemFramework.ItemInstance S1ItemInstance;
```
* Declare nullable references with `?`.
```C#
public ItemInstance? ItemInstance { get; }
```

## Conditional Compilation
* S1API builds two configurations: `MonoMelon` and `Il2CppMelon`. Use `#if MONOMELON` / `#elif IL2CPPMELON` for runtime-specific code.
* Alias `using` statements so the rest of the file is runtime-agnostic.
```C#
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
#elif (MONOMELON)
using S1ItemFramework = ScheduleOne.ItemFramework;
#endif
```
* Keep `#if` blocks around the code that actually differs between runtimes. Don't duplicate a whole algorithm in both branches.

## Code Organization
* Group related members together, using `#region` where it helps (e.g., `#region Private Members`).
* Order classes as: internal members, then the public API, then private implementation details.
* Static utility classes are marked `static`.
```C#
public static class ItemManager { ... }
```

## API Design
These come up most often in review.

### Keep the abstraction
* Never expose game or Il2Cpp types in a public signature, including event args, return values, collections and generic arguments. Modders should only see S1API wrappers and `System`/Unity types.
* If a modder needs a capability the wrapper doesn't have, extend the wrapper. A public `Native*` escape hatch defeats the point of the API. `ToS1()` and `FromS1()` with `[DirectGameAccess]` are the only supported way out.
* Use managed units and names in public contracts, and convert to native storage internally (for example, linear distances in, squared native ranges inside).

### Respect defaults and caller intent
* An omitted input uses the game's or the definition's own default, not a generic constant that happened to be convenient.
* Where it matters, keep "not set" distinct from "explicitly empty". An explicitly empty list should clear existing state, not mean "unconfigured".
* Independent builder settings must survive being called in any order.
* Validate invalid required state clearly, and reject bad input before it reaches native code (e.g., an out-of-range index throws `ArgumentOutOfRangeException` instead of a native NRE).
* Document settings that are stored but only take effect under certain conditions, instead of warning about them at build time.

### Reuse the established seams
* Use the helpers in `S1API.Internal` (`CrossType`, `ReflectionUtils`, registry lookups, lifecycle hooks) instead of writing a parallel version. They exist because we agreed on a better solution to a common problem.
* Look up the exact member you need. Avoid broad reflection scans or name-based lookups without a demonstrated need.
* Don't add a catalog, registry, resolver or interface layer unless the feature needs one.

### Caching is a contract decision
Before caching, account for:
* lookups that miss now and hit later (late registration, late assembly loads);
* save reloads and returning to the menu;
* destroyed native objects and session-scoped state;
* duplicate or ambiguous matches;
* callers mutating a returned collection.

Don't add a wrapper cache just to save allocations if it creates a new reference-identity promise or keeps session objects alive. Back a performance claim with a measurement and say what scenario it covers.

### Defensive code needs a reason
* Check what lock or `try`/`catch` boundary already covers the code before adding another one, or `volatile`.
* Clean up only what the failing operation created, and don't let cleanup hide the original exception.
* Optional diagnostics must not break normal startup.
* Retries need a real transient condition and a bound.

### Logging
Keep logging to a minimum. Too many entries cost performance and clutter the log file, which makes real issues harder to trace. Players read the MelonLoader console too, so keep S1API's diagnostics behind the debug flag.
* Every line has to earn its place, debug lines included. Prefer one summary line over one line per item.
* The target is at most three informational lines across a whole run with verbose logging off. Some existing code still exceeds it; don't add to that, and move it behind `Log.Debug` when you touch it. Routine success, discovery, registration and lifecycle details go through `Log.Debug`, which only prints when the `EnableVerboseLogging` preference is on.
* No info logging per raised event, per frame, per co-op peer, or per item/NPC/property on each load.
* Don't wrap `Logger.Msg` in a private `Info()` helper; choose `Debug`, `Warning` or `Error` at the call site.
* Warnings and errors say what failed, which registration or operation it affected, and what the mod author can do about it.
* Report an ongoing failure in an update loop or retry once, not every frame.

## Documentation
* Every modder-facing declaration has an XML `<summary>`. Document parameters and return values too.
```C#
/// <summary>
/// Gets the definition of an item by its ID.
/// </summary>
/// <param name="itemID">The ID of the item.</param>
/// <returns>An instance of the item definition.</returns>
public static ItemDefinition GetItemDefinition(string itemID) { ... }
```
* Public docs explain what callers need: defaults, units, failure behavior, timing, lifetime and persistence. Use `<remarks>` for lifecycle caveats.
* The documentation workflow requires at least 80% aggregate public API documentation coverage. Normal builds suppress per-member missing-comment warnings, but malformed XML, invalid references and incomplete parameter docs are still warnings and should be fixed.
* Code comments explain *why*: native ordering, interop quirks, ownership, workarounds. Don't narrate the next line or repeat a test's name.

## Tests
* Tests in `S1API.Tests/` should cover a real public contract or a regression path, including the nearby case that should keep working.
* Tests that touch static state go in a `[CollectionDefinition(Name, DisableParallelization = true)]` collection and reset that state in `finally`.
* Don't build live IL2CPP wrappers in the test host. When a path can only be checked in game, say so in the PR.

## What **NOT** to Do
* Don't leak Il2Cpp (game) types across the API. The API should leave the modder in the native C# `System` environment.
  The only exception is a wrapper's `ToS1()` or `FromS1()` member, which must carry `[DirectGameAccess]`. The source compatibility check rejects a game type in any other new public signature.
* Don't use a managed `as`/`is` cast against a native-derived wrapper type; it fails silently on IL2CPP. Use `CrossType`.
* Don't change shipped signatures, defaults or stable IDs as part of a cleanup. See the compatibility rules in [AGENTS.md](AGENTS.md#public-api-stability-and-compatibility).
* Don't bundle unrelated refactors with a fix or feature.
