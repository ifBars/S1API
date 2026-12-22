# Location-Based Actions

Location-based actions let you schedule an NPC to walk to a world position and **perform an activity when it arrives** — such as taking a smoke break, spray-painting graffiti, drinking, or holding an item. The activity automatically starts on arrival and stops when the action's duration expires.

## Table of Contents

1. [Overview](#overview)
2. [Prefab Requirements](#prefab-requirements)
3. [The LocationBased Builder](#the-locationbased-builder)
4. [Arrive Behaviours](#arrive-behaviours)
   - [SmokeBreak](#smokebreak)
   - [Graffiti](#graffiti)
   - [Drinking](#drinking)
   - [HoldItem](#holditem)
   - [None (walk-only)](#none-walk-only)
5. [EquippablePath Reference](#equippablepath-reference)
6. [Complete Example](#complete-example)
7. [Best Practices](#best-practices)

---

## Overview

```csharp
plan.LocationBased(destination, startTime, durationMinutes)
    // optional modifiers
    .Within(1.5f)
    .Named("MyAction")
    // optional behaviour-specific parameters
    .WithItem(EquippablePath.Phone_Lowered)
    // terminal — commits the action to the plan
    .OnArriveHoldItem();
```

The call to `.LocationBased(...)` returns a `LocationBasedActionSpecBuilder`. You chain modifier methods on it and close with one of the `OnArrive*()` terminals. The terminal commits the action and returns the parent `PrefabScheduleBuilder` so you can keep chaining other schedule actions.

> **Note:** `startTime` uses the same 24-hour `HHMM` format as all other [schedule times](scheduling-system.md#time-format): `800` is 8:00 AM and `1430` is 2:30 PM. It is not minutes from midnight, so `8 * 60` (480) starts at about 5 AM.

---

## Prefab Requirements

Each arrive behaviour requires a matching component to be added to the NPC's prefab inside `ConfigurePrefab`. Call the matching `Ensure*` method there:

| Arrive behaviour | Required `Ensure*` call |
|---|---|
| `OnArriveSmokeBreak()` | `builder.EnsureSmokeBreak()` |
| `OnArriveGraffiti()` | `builder.EnsureGraffiti()` |
| `OnArriveDrinking()` | `builder.EnsureDrinking()` |
| `OnArriveHoldItem()` | `builder.EnsureItemHolding()` |

You can call as many `Ensure*` methods as you need — an NPC may use all four in the same schedule.

```csharp
builder.EnsureSmokeBreak()
       .EnsureGraffiti()
       .EnsureDrinking()
       .EnsureItemHolding()
       .WithSchedule(plan => { ... });
```

---

## The LocationBased Builder

### `plan.LocationBased(destination, startTime, durationMinutes)`

Starts a location-based action sub-builder.

| Parameter | Type | Description |
|---|---|---|
| `destination` | `Vector3` | World position the NPC walks to |
| `startTime` | `int` | Start time in 24-hour `HHMM` format (e.g. `930` for 9:30 AM) |
| `durationMinutes` | `int` | Length of the action in in-game minutes. It starts at `startTime`, so it includes the walk |

### Modifier Methods

All modifiers are optional and can be chained in any order before the terminal.

#### `.Within(float value)`
Distance (world units) within which the NPC is considered to have arrived. Default: `1f`.

```csharp
.LocationBased(spot, 800, 20)
    .Within(1.5f)
    .OnArriveSmokeBreak()
```

#### `.Named(string value)`
Assigns a debug/event name to this schedule action.

```csharp
.LocationBased(spot, 800, 20)
    .Named("MorningSmoke")
    .OnArriveSmokeBreak()
```

#### `.FaceDestinationDirection(bool value = true)`
Whether the NPC turns to a fixed direction when it arrives. That direction is always world +Z and can't be changed, so pass `false` to leave the NPC facing the way it walked in. Default: `true`.

#### `.WarpIfSkipped(bool value = true)`
Whether the NPC warps to the destination if the whole action was skipped, for example by sleeping through it. If a save loads or time jumps to the middle of an action, the NPC is moved to the destination either way. Default: `false`.

---

## Arrive Behaviours

### SmokeBreak

The NPC walks to the destination, lights a cigarette, and smokes until the duration expires.

**Prefab requirement:** `builder.EnsureSmokeBreak()`

```csharp
builder.EnsureSmokeBreak()
       .WithSchedule(plan =>
       {
           plan.LocationBased(smokeSpot, 800, 30)
               .Within(1.5f)
               .Named("MorningSmoke")
               .OnArriveSmokeBreak();
       });
```

**`EnsureSmokeBreak` options:**

```csharp
// Default base-game cigarette equippable, no debug logs
builder.EnsureSmokeBreak();

// Custom cigarette EquippableData or TPEquippedItem Resources path
builder.EnsureSmokeBreak(cigarettePrefabPath: "equippables/cigarette/Cigarette");

// Enable verbose debug logging for the SmokeBreakBehaviour
builder.EnsureSmokeBreak(debugMode: true);
```

---

### Graffiti

The NPC walks to the destination, takes out a spray can and sprays toward a surface, using the game's `GraffitiBehaviour`.

- **The NPC sprays from the destination.** It turns to the surface but does not walk to it, so pick a destination right next to the wall.
- **Allow at least 3 hours plus the walk.** The game picks a random length of 120 to 180 in-game minutes. If the action ends sooner, the graffiti counts as interrupted. While the cartel is hostile, an interruption gives the player 50 XP and lowers cartel influence in that region.

> [!WARNING]
> Custom NPCs currently don't leave a drawing on the wall when they finish. See [issue #532](https://github.com/ifBars/S1API/issues/532).

**Prefab requirement:** `builder.EnsureGraffiti()`

**Spray surface resolution — priority order:**

1. `.WithSpraySurface(guid)` — exact surface by GUID (highest priority)
2. `.WithSpraySurfaceInRegion(region)` — random available surface in the region, which can be far from the destination
3. Nearest available surface to the destination (automatic fallback)

A surface is "available" if `CanBeSprayedByNPCs == true` and `CanBeEdited(checkEditor: true) == true` (nobody is editing it and it has no drawing yet).

```csharp
builder.EnsureGraffiti()
       .WithSchedule(plan =>
       {
           // Nearest available surface to the destination
           plan.LocationBased(graffitiSpot, 1400, 240)
               .OnArriveGraffiti();

           // A specific surface, by its GUID
           plan.LocationBased(otherSpot, 1900, 240)
               .WithSpraySurface(new System.Guid("94eefdfa-f52e-4a9d-9131-f6f2fd8597bd"))
               .OnArriveGraffiti();
       });
```

To find a surface's GUID, stand next to it with a save loaded and log `GraffitiManager.FindNearestUntaggedSurface(Player.Local.Position)?.GUID`. Don't look surfaces up in `ConfigurePrefab`: the world isn't loaded yet, so none are found.

**`EnsureGraffiti` options:**

```csharp
// The game's own spray can
builder.EnsureGraffiti();

// Custom mod spray paint
builder.EnsureGraffiti(EquippablePath.Custom("MyMod/SprayPaint_AvatarEquippable"));
```

---

### Drinking

The NPC walks to the destination, equips a drink, and plays the drinking animation until the duration expires.

**Prefab requirement:** `builder.EnsureDrinking()`

Use `.WithDrink(EquippablePath)` to specify which drink the NPC holds **for this particular schedule slot**. Each `LocationBased` action can use a different drink; set it on every drinking slot, because [the last drink carries over](#set-the-drink-or-item-on-every-slot).

```csharp
builder.EnsureDrinking()
       .WithSchedule(plan =>
       {
           // Morning coffee
           plan.LocationBased(coffeeSpot, 1100, 30)
               .WithDrink(EquippablePath.Coffee)
               .OnArriveDrinking();

           // Evening beer
           plan.LocationBased(barSpot, 1830, 60)
               .WithDrink(EquippablePath.Beer)
               .OnArriveDrinking();
       });
```

**`EnsureDrinking` options:**

```csharp
// Default drink (Beer)
builder.EnsureDrinking();

// Starting drink, used until an action sets another one with .WithDrink()
builder.EnsureDrinking(EquippablePath.Coffee);

// Custom drink path
builder.EnsureDrinking(EquippablePath.Custom("MyMod/MyDrink"));
```

---

### HoldItem

The NPC walks to the destination and equips any `AvatarEquippable` item for the duration.

**Prefab requirement:** `builder.EnsureItemHolding()`

Use `.WithItem(EquippablePath)` to specify which item the NPC holds **for this particular schedule slot**. Set it on every slot, because [the last item carries over](#set-the-drink-or-item-on-every-slot).

```csharp
builder.EnsureItemHolding()
       .WithSchedule(plan =>
       {
           // Hold phone during the day
           plan.LocationBased(phoneSpot, 930, 30)
               .WithItem(EquippablePath.Phone_Lowered)
               .OnArriveHoldItem();

           // Hold flashlight at night
           plan.LocationBased(patrolSpot, 2200, 30)
               .WithItem(EquippablePath.Flashlight)
               .OnArriveHoldItem();
       });
```

**`EnsureItemHolding` options:**

```csharp
// Default item (Phone_Lowered)
builder.EnsureItemHolding();

// Starting item, used until an action sets another one with .WithItem()
builder.EnsureItemHolding(EquippablePath.Flashlight);

// Custom item path
builder.EnsureItemHolding(EquippablePath.Custom("MyMod/MyWeapon_AvatarEquippable"));
```

---

### None (walk-only)

Makes the NPC walk to a destination and stand there for the duration without performing any activity.

```csharp
plan.LocationBased(destination, 1200, 30)
    .Within(1f)
    .OnArriveNone();
```

---

## EquippablePath Reference

`EquippablePath` is a type-safe struct that wraps a Resources path. It has an implicit conversion from `string` so existing string constants continue to work.

```csharp
using S1API.Entities.Equippables;
```

### Misc

| Value | Item |
|---|---|
| `EquippablePath.Baton` | Police baton |
| `EquippablePath.Beer` | Beer bottle |
| `EquippablePath.Coffee` | Coffee cup |
| `EquippablePath.Cuke` | Cuke energy drink |
| `EquippablePath.Hammer` | Hammer |
| `EquippablePath.Joint` | Marijuana joint |
| `EquippablePath.Phone_Lowered` | Phone (lowered, natural carry) |
| `EquippablePath.Phone_Raised` | Phone (raised, in use) |
| `EquippablePath.Pipe` | Smoking pipe |
| `EquippablePath.TrashBag` | Trash bag |

### Weapons

| Value | Item |
|---|---|
| `EquippablePath.BrokenBottle` | Broken bottle |
| `EquippablePath.Knife` | Knife |
| `EquippablePath.M1911` | M1911 pistol |
| `EquippablePath.PumpShotgun` | Pump shotgun |
| `EquippablePath.Revolver` | Revolver |
| `EquippablePath.Taser` | Taser |

### Tools

| Value | Item |
|---|---|
| `EquippablePath.Flashlight` | Flashlight |
| `EquippablePath.TrashGrabber` | Trash grabber |
| `EquippablePath.WateringCan` | Watering can |
| `EquippablePath.Trimmers` | Trimmers |

### Drinks

| Value | Item |
|---|---|
| `EquippablePath.Beer` | Beer (also in Misc) |
| `EquippablePath.Coffee` | Coffee (also in Misc) |
| `EquippablePath.EnergyDrink` | Energy drink (ingredient) |

### Graffiti

| Value | Item |
|---|---|
| `EquippablePath.Custom("Tools/SprayPaint/SprayPaint_Spray")` | Spray paint can |

`EquippablePath.SprayPaint` points to an asset that isn't in the game ([issue #533](https://github.com/ifBars/S1API/issues/533)). Use the path above to hold a can. `EnsureGraffiti()` finds the can by itself.

### Custom paths

```csharp
// For mod-bundled equippables
.WithItem(EquippablePath.Custom("MyMod/Items/Crowbar_AvatarEquippable"))

// Strings are also accepted directly (implicit conversion)
.WithItem("MyMod/Items/Crowbar_AvatarEquippable")
```

---

## Complete Example

This NPC uses all four activities, plus a building stay, across one day.

```csharp
using S1API.Entities;
using S1API.Entities.Equippables;
using S1API.Entities.Schedule;
using S1API.Map;
using S1API.Map.Buildings;
using UnityEngine;

public sealed class MyScheduledNPC : NPC
{
    public override bool IsPhysical => true;

    protected override void ConfigurePrefab(NPCPrefabBuilder builder)
    {
        var northApartments = Building.Get<NorthApartments>();
        Vector3 spawnPos     = new(-53.57f, 1.065f, 67.8f);
        Vector3 smokeSpot    = new(-28.06f, 1.065f, 62.07f);
        Vector3 phoneSpot    = new(-35f,    1.065f, 58f);
        Vector3 coffeeSpot   = new(-42f,    1.065f, 65f);
        Vector3 graffitiSpot = new(-50f,    1.065f, 55f);
        Vector3 barSpot      = new(-60f,    1.065f, 62f);
        Vector3 nightSpot    = new(-55f,    1.065f, 70f);

        builder
            .WithIdentity("my_scheduled_npc", "Sam", "Actions")
            .WithSpawnPosition(spawnPos)
            // Declare which activities this NPC can perform
            .EnsureSmokeBreak()
            .EnsureGraffiti()
            .EnsureDrinking()
            .EnsureItemHolding()
            .WithSchedule(plan =>
            {
                // 08:00: smoke break
                plan.LocationBased(smokeSpot, 800, 30)
                        .Within(1.5f)
                        .Named("MorningSmoke")
                        .OnArriveSmokeBreak()

                    // 09:30: hold a phone
                    .LocationBased(phoneSpot, 930, 30)
                        .WithItem(EquippablePath.Phone_Lowered)
                        .OnArriveHoldItem()

                    // 11:00: drink coffee
                    .LocationBased(coffeeSpot, 1100, 30)
                        .WithDrink(EquippablePath.Coffee)
                        .OnArriveDrinking()

                    // 12:00: lunch inside a building
                    .StayInBuilding(northApartments, 1200, 60)

                    // 14:00: graffiti, with enough time to finish the drawing
                    .LocationBased(graffitiSpot, 1400, 240)
                        .Named("AfternoonTag")
                        .OnArriveGraffiti()

                    // 18:30: drink a beer
                    .LocationBased(barSpot, 1830, 60)
                        .WithDrink(EquippablePath.Beer)
                        .OnArriveDrinking()

                    // 20:00: hold a flashlight
                    .LocationBased(nightSpot, 2000, 60)
                        .WithItem(EquippablePath.Flashlight)
                        .OnArriveHoldItem();
            });
    }

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        Region = Region.Northtown;
        Schedule.Enable();
    }
}
```

---

## Best Practices

### Add the component for every activity you schedule

Without the matching `Ensure*` call, the NPC usually just stands at the destination. The order of `Ensure*` and `.WithSchedule(...)` inside `ConfigurePrefab` doesn't matter.

### Use `EquippablePath` instead of raw strings

`EquippablePath` provides IDE autocomplete and compile-time safety. A typo in a raw string gives no error: the NPC uses its previous item instead.

```csharp
// Preferred
.WithItem(EquippablePath.Flashlight)

// Works, but no IDE assistance
.WithItem("Tools/Flashlight/Flashlight_AvatarEquippable")
```

### Graffiti surfaces can only be used once

A surface that already has a drawing is not eligible until it is cleaned. If a region has no free surface, S1API falls back to the nearest free one anywhere, then logs a warning if there are none.

### Set the drink or item on every slot

`.WithDrink()` and `.WithItem()` replace what the NPC uses from then on. After a slot with `.WithDrink(EquippablePath.Coffee)`, a later slot without `.WithDrink()` also uses coffee, not the drink passed to `EnsureDrinking`.

### Leave time for the walk

The duration counts from `startTime`, not from arrival, and one in-game minute is one real second by default. An NPC that needs 20 seconds to walk there uses up 20 minutes of the action. Make the action long enough, and don't let it overlap the next one:

```csharp
// 08:00 to 08:30, then free until 09:30
.LocationBased(smokeSpot, 800, 30).OnArriveSmokeBreak()
.LocationBased(phoneSpot, 930, 30).WithItem(EquippablePath.Phone_Lowered).OnArriveHoldItem()
```

---

## See Also

- **[Scheduling System](scheduling-system.md)** — Full schedule reference (WalkTo, StayInBuilding, etc.)
- **[Prefab Configuration](prefab-configuration.md)** — All `NPCPrefabBuilder` methods
- **<xref:S1API.Graffiti.GraffitiManager>** — Graffiti manager API
- **`S1API.Entities.Equippables.EquippablePath`** — Full equippable path reference
- **`S1API.Entities.Equippables.Misc`** — Legacy string constants (still accepted)
