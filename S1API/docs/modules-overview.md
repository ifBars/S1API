# S1API Module Overview

S1API provides **28+ major modules** covering all aspects of Schedule One modding. This page provides a quick reference to help you find the right tools for your project.

## Core Systems

### Entities & NPCs
**Namespace**: `S1API.Entities`

Create custom NPCs with behaviors, schedules, dialogue, customer, dealer, and supplier roles.

**Key Classes**:
- `NPC` - Base class for custom NPCs
- `NPCPrefabBuilder` - Configure NPC prefabs
- `NPCSchedule` - Daily routine system
- `NPCCustomer` - Customer behavior
- `NPCDealer` - Dealer functionality
- `NPCSupplier` - Supplier state plus shop, stash, and delivery access
- `SupplierDataBuilder` - Supplier order limits, listings, and messages

**Documentation**: [Custom NPCs](custom-npcs.md) | [Dealer System](dealer-system.md) | [Supplier NPCs](supplier-system.md) | [Scheduling System](scheduling-system.md) | [Location-Based Actions](location-based-actions.md)

---

### Quests
**Namespace**: `S1API.Quests`

Build custom quest systems with objectives and tracking.

**Key Classes**:
- `Quest` - Base quest class
- `QuestManager` - Quest registry
- `QuestEntry` - Quest objectives

**Documentation**: [Quests System](quests-system.md)

---

### Items
**Namespace**: `S1API.Items`

Define custom items, equippables, and inventory management.

**Key Classes**:
- `ItemCreator` - Factory for creating items
- `ItemDefinition` - Item definition wrapper
- `StorableItemDefinition` - Stackable items
- `Equippable` - Equippable items
- `AvatarEquippableRegistry` - Third-person item display

**Documentation**: [Items](items.md)

---

### Stations
**Namespace**: `S1API.Stations`

Register station-related content at runtime (currently Chemistry Station recipes).

**Key Classes**:
- `ChemistryStationRecipeBuilder` - Build Chemistry Station recipes
- `ChemistryStationRecipes` - Recipe registry

**Documentation**: [Stations](stations.md)

---

### Products & Properties
**Namespace**: `S1API.Products`, `S1API.Properties`

Access product definitions and create native-family marijuana variants with custom properties.

**Key Classes**:
- `ProductDefinition` - Product wrapper
- `WeedItemCreator`, `WeedDefinitionBuilder` - Native-family weed variant creation
- `WeedDefinition`, `CocaineDefinition`, `MethDefinition` - Specific drugs
- `Property` - Product property tokens such as `Munchies`, `Energizing`, and `Cyclopean`
- `ProductPropertyWrapper` - Runtime property access

**Documentation**: [Products & Properties](products-system.md)

---

### Phone Apps
**Namespace**: `S1API.PhoneApp`

Build fully-featured phone applications with custom UI.

**Key Classes**:
- `PhoneApp` - Base phone app class
- `ExitAction` - Handles leaving an app with the back or escape input

**Documentation**: [Phone Apps](phone-app.md)

---

### TV Apps
**Namespace**: `S1API.TVApp`

Build custom TV applications with full-screen UI displayed on in-game TVs.

**Key Classes**:
- `TVApp` - Base TV app class

**Documentation**: [TV Apps](tv-app.md)

---

### Phone Calls
**Namespace**: `S1API.PhoneCalls`

Script multi-stage phone conversations.

**Key Classes**:
- `PhoneCallDefinition` - Call definition
- `CallManager` - Call queue management
- `CallerDefinition` - Caller identity
- `CallStageEntry` - Call stages

**Documentation**: [Phone Calls](phone-calls.md)

---

## World & Interaction

### Weather
**Namespace**: `S1API.Weather`

Read the current weather-condition state, observe distinct weather changes, and inspect the known
weather sequence identifiers without exposing native game types.

**Key Classes**:
- `WeatherManager` - Current state, change events, and sequence identifiers
- `WeatherState` - Immutable nine-component weather snapshot

**Documentation**: [Weather](weather.md)

### Map & Buildings
**Namespace**: `S1API.Map`

Access and manage world locations, buildings, and parking lots.

**Key Classes**:
- `Building` - Building wrapper with deferred resolution
- `ParkingLotRegistry` - Parking lot management
- `DeliveryLocation` - Delivery points

**Documentation**: [Building Registry](building-registry.md) | [Delivery Location Registry](delivery-location-registry.md)

---

### Vehicles
**Namespace**: `S1API.Vehicles`

Vehicle spawning and management.

**Key Classes**:
- `LandVehicle` - Land vehicle wrapper
- `VehicleRegistry` - Vehicle registration
- `VehicleColor` - Color configuration
- `VehicleColorCatalog` - Native vehicle color metadata
- `ParkingAlignment` - Parking helpers

**Documentation**: [Vehicles API reference](xref:S1API.Vehicles)

---

### Dialogues
**Namespace**: `S1API.Dialogues`

Custom dialogue systems with branching conversations.

**Key Classes**:
- `DialogueInjection` - Dialogue injection
- `DialogueInjector` - Injection system
- `DialogueChoiceListener` - Choice handling

**Documentation**: [Dialogue System](dialogue-system.md)

---

### Schedules
**Namespace**: `S1API.Entities.Schedule`

Daily routine systems for NPCs with time-based actions.

**Key Classes**:
- `NPCSchedule` - Schedule management
- `PrefabScheduleBuilder` - Build schedules
- `WalkToSpec`, `StayInBuildingSpec` - Action specs

**Documentation**: [Scheduling System](scheduling-system.md)

---

## Economy & Gameplay

### Economy
**Namespace**: `S1API.Economy`

Contracts, dealers, and customer systems.

**Key Classes**:
- `Contract` - Contract wrapper
- `ContractInfo` / `ContractInfoBuilder` - Contract configuration
- `CustomerStandard` - Quality standards
- `DealerType` - Dealer types

**Documentation**: [Dealer System](dealer-system.md) | [Customer Behavior](customer-behavior.md)

---

### Deliveries
**Namespace**: `S1API.Deliveries`

Observe active supplier deliveries and delivery order history without exposing native runtime types.

**Key Classes**:
- `DeliveryRegistry` - Active-delivery lookups, history, and lifecycle events
- `Delivery` - Read-only active delivery
- `DeliveryItem` - Item and quantity snapshot
- `DeliveryReceipt` - Immutable delivery order receipt

**Documentation**: [Deliveries](delivery-system.md)

---

### Money
**Namespace**: `S1API.Money`

Currency management utilities.

**Key Classes**:
- `CashDefinition` - Cash item
- `Money` - Cash balance, online transactions and net worth

**Documentation**: [Money API reference](xref:S1API.Money)

---

### Growing
**Namespace**: `S1API.Growing`

Custom plants and seed definitions.

**Key Classes**:
- `SeedDefinition` / `SeedInstance` - Seed system
- `SeedCreator` - Seed factory
- `PlantInstance` - Growing plants

**Documentation**: [Growing API reference](xref:S1API.Growing)

---

### Dead Drops
**Namespace**: `S1API.DeadDrops`

Covert delivery location management.

**Key Classes**:
- `DeadDropManager` - Dead drop management
- `DeadDropInstance` - Individual drops

**Documentation**: [Dead Drops API reference](xref:S1API.DeadDrops)

---

### Cartel
**Namespace**: `S1API.Cartel`

Track and respond to cartel relationship status.

**Key Classes**:
- `Cartel` - Cartel singleton
- `CartelStatus` - Status enum (Unknown, Truced, Hostile, Defeated)

**Documentation**: [Cartel System](cartel-system.md)

---

### Law Enforcement
**Namespace**: `S1API.Law`

Control checkpoints, police dispatch, wanted levels, and law enforcement intensity.

**Key Classes**:
- `CheckpointManager` - Road checkpoint control
- `CheckpointInfo` - Checkpoint state information
- `LawController` - Law enforcement intensity and automatic activities
- `LawManager` - Police dispatch and wanted levels
- `PursuitLevel` - Wanted level severity
- `PlayerCrimeData` - Player crime tracking

**Documentation**: [Law Enforcement](law-enforcement.md)

---

### Leveling
**Namespace**: `S1API.Leveling`

Player progression and rank management with XP accessors, unlockables, and rank-up events.

**Key Classes**:
- `LevelManager` - XP/rank access plus OnXPChanged/OnRankUp events
- `FullRank` - Rank + tier helper struct
- `Unlockable` - Rank-locked UI entries
- `Rank` - Rank enumeration

**Documentation**: [Leveling](leveling.md)

---

## Utilities

### Saveables
**Namespace**: `S1API.Saveables`

Automatic JSON-based save/load system.

**Key Classes**:
- `Saveable` - Base saveable class
- `SaveableField` - Attribute for marking fields
- `SaveableLoadOrder` - Load order control for saveables

**Documentation**: [Save System](save-system.md)

---

### Asset Bundles
**Namespace**: `S1API.AssetBundles`

Cross-runtime asset loading (Mono/IL2CPP).

**Key Classes**:
- `WrappedAssetBundle` - AssetBundle wrapper
- `WrappedAssetBundleRequest` - Async loading

**Documentation**: See [Avatar Equippable Prefabs](avatar-equippable-prefabs.md) for AssetBundle usage

---

### UI Factory
**Namespace**: `S1API.UI`, `S1API.Utils`

Rapid Unity UI creation with consistent styling.

**Key Classes**:
- `UIFactory` - UI creation methods
- `ButtonUtils` - Button helpers
- `ImageUtils` - Image loading

**Documentation**: [UI](ui.md)

---

### Logging
**Namespace**: `S1API.Logging`

Standardized logging for mods.

**Key Classes**:
- `Log` - Logger wrapper

**Usage**:
```csharp
private static readonly Log Logger = new Log("MyMod");
Logger.Msg("Hello from my mod!");
Logger.Error("Something went wrong!");
```

**Documentation**: [Logging API reference](xref:S1API.Logging)

---

### Console Commands
**Namespace**: `S1API.Console`

Register custom debug commands.

**Key Classes**:
- `BaseConsoleCommand` - Base command class
- `ConsoleHelper` - Console utilities

**Documentation**: [Console Commands API reference](xref:S1API.Console)

---

### Input Management
**Namespace**: `S1API.Input`

Cross-runtime input handling.

**Key Classes**:
- `Controls` - Input wrapper
- Input state management

**Documentation**: [Input Management API reference](xref:S1API.Input)

---

### GameTime
**Namespace**: `S1API.GameTime`

Manage in-game time and date.

**Key Classes**:
- `TimeManager` - Time management
- `GameDateTime` - Date/time representation
- `Day` - Day of week enum

**Documentation**: [GameTime API reference](xref:S1API.GameTime)

---

### Avatar
**Namespace**: `S1API.Avatar`

Player avatar and seating systems.

**Key Classes**:
- `Avatar` - Player avatar wrapper
- `AvatarSettings` - Avatar configuration
- `Seat` - Seating system

**Documentation**: [Seating Registry](seating-registry.md)

---

### Storages
**Namespace**: `S1API.Storages`

Manage storage containers (fridges, safes, etc.).

**Key Classes**:
- `StorageInstance` - Storage wrapper

**Documentation**: [Storages API reference](xref:S1API.Storages)

---

### Messaging
**Namespace**: `S1API.Messaging`

In-game messaging and responses.

**Key Classes**:
- `Response` - Response wrapper

**Documentation**: [Messaging API reference](xref:S1API.Messaging)

---

### Utils
**Namespace**: `S1API.Utils`

Reflection and cross-runtime utilities.

**Key Classes**:
- `ReflectionUtils` - Reflection helpers
- `ColorUtils`, `TransformUtils`, `ToggleUtils`, `RandomUtils` - Unity helpers
- `ArrayExtensions` - Array helpers

**Documentation**: [Utils API reference](xref:S1API.Utils)

---

## Internal Systems

### S1API.Internal
**Purpose**: Core infrastructure - patches, lifecycle, abstractions

**Do not use directly** - these are internal implementation details that support the public API.

---

## Quick Reference by Task

### "I want to create..."

| Task | Module | Documentation |
|------|--------|---------------|
| Custom NPC | `S1API.Entities` | [Custom NPCs](custom-npcs.md) |
| Dealer NPC | `S1API.Entities` + `S1API.Economy` | [Dealer System](dealer-system.md) |
| Supplier NPC | `S1API.Entities` + `S1API.Deliveries` | [Supplier NPCs](supplier-system.md) |
| Customer NPC | `S1API.Entities` | [Customer Behavior](customer-behavior.md) |
| Quest | `S1API.Quests` | [Quests System](quests-system.md) |
| Item | `S1API.Items` | [Items](items.md) |
| Phone App | `S1API.PhoneApp` | [Phone Apps](phone-app.md) |
| TV App | `S1API.TVApp` | [TV Apps](tv-app.md) |
| Phone Call | `S1API.PhoneCalls` | [Phone Calls](phone-calls.md) |
| Weed Variant | `S1API.Products` | [Native Weed Variants](weed-variants.md) |
| UI Element | `S1API.UI` | [UI](ui.md) |

### "I want to work with..."

| Feature | Module | Documentation |
|---------|--------|---------------|
| Schedules & Movement | `S1API.Entities.Schedule` | [Scheduling System](scheduling-system.md) |
| Dialogue Trees | `S1API.Dialogues` | [Dialogue System](dialogue-system.md) |
| Appearance | `S1API.Entities.Appearances` | [Appearance Customization](appearance-customization.md) |
| Relationships | `S1API.Entities` | [Relationship Management](relationship-management.md) |
| Buildings & Locations | `S1API.Map` | [Building Registry](building-registry.md) |
| Supplier Deliveries | `S1API.Deliveries` | [Deliveries](delivery-system.md) |
| Save/Load Data | `S1API.Saveables` | [Save System](save-system.md) |
| Cartel Status | `S1API.Cartel` | [Cartel System](cartel-system.md) |

---

## Getting Started

1. **New to S1API?** Start with [Installation](installation.md), then [Quickstart](quickstart.md)
2. **Want to understand runtime support?** Read [Cross-Compatibility](api-overview.md)
   - **Need a game type S1API does not wrap?** Read [Direct Game Access](direct-game-access.md) and [S1Interop Compiler](s1interop-compiler.md)
3. **Want to create NPCs?** Read [Custom NPCs](custom-npcs.md)
4. **Building a phone app?** See [Phone Apps](phone-app.md)
5. **Need to save data?** Check [Save System](save-system.md)

---

## Example Mods

Learn by example:

- **[S1APITemplate](https://github.com/ifBars/S1APITemplate)** - Project template for new mods
- **[S1API NPC Examples](https://github.com/ifBars/S1APINPCExample)** - Complete custom NPC implementations with schedules, dialogue, customers, dealers, and UI integration
- **[More-NPCs](https://github.com/fannsonetti/More-NPCs)** - Additional custom NPC examples from a real mod
- **[S1NotesApp](https://github.com/ifBars/S1NotesApp)** - Phone app example with save data and quest integration
- **[HelloWorldTVApp](https://github.com/HazDS/HelloWorldTVApp)** - Minimal TV app example

---

## Need Help?

- Browse the documentation sidebar for detailed guides
- Check the example mods for real-world usage
- Visit [GitHub Issues](https://github.com/ifBars/S1API/issues) for support
