## Appearance Customization

The `NPCAppearance` system allows you to customize your NPC's visual appearance, including physical features, clothing, and accessories.

### Schedule I 0.4.7 beta

The beta uses the game's new naked-appearance and outfit system. Existing
appearance builders and S1API resource-path constants remain the entry points.
S1API translates those settings before applying them to an avatar.

`Build()` queues portrait generation until a render rig is available. Portraits
use a detached avatar with a forward-facing pose; player look targets, blinking,
and distance impostors do not control the capture. An explicitly assigned NPC
icon still takes precedence. A failed capture leaves the existing icon intact.

The NPC workbench can import a native NPC's current beta appearance. Imported
layers may use native avatar-object IDs where no legacy resource path is available.
These IDs can also be passed to the appearance layer helpers.

## Table of Contents

1. [Overview](#overview)
2. [Basic Appearance Setup](#basic-appearance-setup)
3. [Customization Fields](#customization-fields)
4. [Face Layers](#face-layers)
5. [Body Layers](#body-layers)
6. [Accessory Layers](#accessory-layers)
7. [Random Appearance Generation](#random-appearance-generation)
8. [Advanced Customization](#advanced-customization)
9. [Best Practices](#best-practices)

## Overview

The appearance system uses a builder pattern to configure various aspects of the NPC's visual appearance. The samples on this page use these `using` lines:

```csharp
using AccessoryFields = S1API.Entities.Appearances.AccessoryFields;
using BodyLayerFields = S1API.Entities.Appearances.BodyLayerFields;
using CustomizationFields = S1API.Entities.Appearances.CustomizationFields;
using FaceLayerFields = S1API.Entities.Appearances.FaceLayerFields;
```

Each field class has constants for the game's assets, such as `BodyLayerFields.Shirts.TShirt`. Use them instead of typing asset paths, so that a mistake is a compile error.

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    Appearance
        .Set<CustomizationFields.Gender>(0.5f)
        .Set<CustomizationFields.Height>(1.1f)
        .Set<CustomizationFields.SkinColor>(new Color32(150, 120, 95, 255))
        .WithFaceLayer<FaceLayerFields.Eyes>(FaceLayerFields.Eyes.TiredEyes, Color.black)
        .WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.TShirt, Color.red)
        .Build(); // Generates mugshot and applies appearance
}
```

Far-distance impostor textures are prefab defaults, not runtime appearance changes. Configure them in `ConfigurePrefab` with `builder.WithAppearanceDefaults(...)` and `avatar.WithImpostor(...)` or `avatar.WithImpostorTexture(...)`; then use this runtime `Appearance` builder for the NPC's live avatar, mugshot, clothing, and layer changes.

## Basic Appearance Setup

### Setting Up Appearance

Appearance customization is done in the `OnCreated` method:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    // Configure appearance
    Appearance
        .Set<CustomizationFields.Gender>(0.0f) // 0=male, 1=female
        .Set<CustomizationFields.Height>(1.0f)
        .Set<CustomizationFields.Weight>(0.35f)
        .Set<CustomizationFields.SkinColor>(new Color32(150, 120, 95, 255))
        .Build(); // Always call Build() at the end
}
```

### Building the Appearance

**Important**: Always call `Build()` at the end of your appearance configuration. This:
- Generates the NPC's mugshot
- Applies the appearance to the avatar
- Finalizes the visual changes

```csharp
Appearance
    .Set<CustomizationFields.Gender>(0.5f)
    .Set<CustomizationFields.Height>(1.0f)
    .Build(); // Required!
```

## Customization Fields

### Basic Physical Properties

```csharp
// Gender (0.0 = male, 1.0 = female)
Appearance.Set<CustomizationFields.Gender>(0.0f);

// Height (0.0 = short, 1.0 = tall)
Appearance.Set<CustomizationFields.Height>(1.0f);

// Weight (0.0 = thin, 1.0 = heavy)
Appearance.Set<CustomizationFields.Weight>(0.35f);

// Skin color
Appearance.Set<CustomizationFields.SkinColor>(new Color32(150, 120, 95, 255));

// Eye color
Appearance.Set<CustomizationFields.EyeBallTint>(Color.blue);

// Hair color
Appearance.Set<CustomizationFields.HairColor>(new Color(0.35f, 0.2f, 0.1f));

// Hair style
Appearance.Set<CustomizationFields.HairStyle>(CustomizationFields.HairStyle.Spiky);
```

### Facial Features

```csharp
// Eye properties
Appearance.Set<CustomizationFields.PupilDilation>(0.66f);
Appearance.Set<CustomizationFields.EyeBallTint>(Color.white);

// Eyebrow properties
Appearance.Set<CustomizationFields.EyebrowScale>(0.85f);
Appearance.Set<CustomizationFields.EyebrowThickness>(0.6f);
Appearance.Set<CustomizationFields.EyebrowRestingHeight>(0.1f);
Appearance.Set<CustomizationFields.EyebrowRestingAngle>(0.05f);

// Eyelid states (top lid, bottom lid)
Appearance.Set<CustomizationFields.EyeLidRestingStateLeft>((0.5f, 0.5f));
Appearance.Set<CustomizationFields.EyeLidRestingStateRight>((0.5f, 0.5f));
```

### Color Values

Use appropriate color types for different properties:

```csharp
// Color32 for skin (RGBA values 0-255)
Appearance.Set<CustomizationFields.SkinColor>(new Color32(150, 120, 95, 255));

// Color for eyes, hair, etc. (RGB values 0-1)
Appearance.Set<CustomizationFields.EyeBallTint>(Color.blue);
Appearance.Set<CustomizationFields.HairColor>(new Color(0.1f, 0.1f, 0.1f));
```

## Face Layers

Face layers control facial features and expressions:

```csharp
// Face expression
Appearance.WithFaceLayer<FaceLayerFields.Face>(FaceLayerFields.Face.Smile, Color.black);

// Details around the eyes
Appearance.WithFaceLayer<FaceLayerFields.Eyes>(FaceLayerFields.Eyes.TiredEyes, Color.black);

// Facial hair
Appearance.WithFaceLayer<FaceLayerFields.FacialHair>(FaceLayerFields.FacialHair.Goatee, new Color(0.35f, 0.2f, 0.1f));
```

### Available Face Layer Fields

- `FaceLayerFields.Face`: Expressions, such as `Neutral`, `Smile` and `Agitated`
- `FaceLayerFields.Eyes`: Details around the eyes, such as `TiredEyes`, `EyeShadow` and `Freckles`
- `FaceLayerFields.FacialHair`: `Goatee`, `Stubble` and `Swirl`
- `FaceLayerFields.FaceTattoos`: Face tattoos

## Body Layers

Body layers control clothing and body appearance:

```csharp
// Shirts
Appearance.WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.TShirt, Color.red);
Appearance.WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.Buttonup, Color.white);
Appearance.WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.RolledButtonUp, Color.blue);

// Pants
Appearance.WithBodyLayer<BodyLayerFields.Pants>(BodyLayerFields.Pants.Jeans, Color.blue);
Appearance.WithBodyLayer<BodyLayerFields.Pants>(BodyLayerFields.Pants.Jorts, new Color(0.15f, 0.2f, 0.3f));

// Gloves
Appearance.WithBodyLayer<BodyLayerFields.Accessories>(BodyLayerFields.Accessories.FingerlessGloves, Color.black);
```

### Available Body Layer Fields

- `BodyLayerFields.Shirts`: Tops, such as `TShirt`, `VNeck` and `Overalls`
- `BodyLayerFields.Pants`: Bottoms, such as `Jeans`, `CargoPants` and `FemaleUnderwear`
- `BodyLayerFields.Accessories`: `Gloves` and `FingerlessGloves`
- `BodyLayerFields.ChestTattoos`, `LeftArmTattoos` and `RightArmTattoos`: Tattoos

## Accessory Layers

Accessory layers control shoes, hats, and other accessories:

```csharp
// Shoes
Appearance.WithAccessoryLayer<AccessoryFields.Feet>(AccessoryFields.Feet.Sneakers, Color.red);
Appearance.WithAccessoryLayer<AccessoryFields.Feet>(AccessoryFields.Feet.CombatBoots, new Color(0.35f, 0.2f, 0.1f));

// Hats
Appearance.WithAccessoryLayer<AccessoryFields.Head>(AccessoryFields.Head.Cap, Color.blue);

// Jewelry
Appearance.WithAccessoryLayer<AccessoryFields.Neck>(AccessoryFields.Neck.GoldChain, new Color(1f, 0.84f, 0f));
```

### Available Accessory Fields

- `AccessoryFields.Head`: Hats and glasses, such as `Cap`, `Beanie` and `RectangleFrameGlasses`
- `AccessoryFields.FacialHair`: `Chevron`
- `AccessoryFields.Neck`: `GoldChain`
- `AccessoryFields.Chest`: Jackets and vests, such as `Blazer` and `OpenVest`
- `AccessoryFields.Hands`: `Polex`
- `AccessoryFields.Waist`: Belts and aprons, such as `Belt` and `Apron`
- `AccessoryFields.Bottom`: `LongSkirt` and `MediumSkirt`
- `AccessoryFields.Feet`: Shoes, such as `Sneakers`, `CombatBoots` and `Sandals`

## Random Appearance Generation

### Generate Random Appearance

For quick testing or random NPCs:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    // Generate completely random appearance
    Appearance.GenerateRandomAppearance();
    Appearance.Build();
}
```

### Partial Random Generation

`GenerateRandomAppearance` overwrites earlier settings, so call it first and then set the properties you want to choose yourself:

```csharp
Appearance.GenerateRandomAppearance();
Appearance
    .Set<CustomizationFields.Gender>(0.0f) // Force male
    .Set<CustomizationFields.Height>(1.0f) // Force height
    .Build();
```

## Advanced Customization

### Complex Appearance Example

Here's a complete example with all customization options:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    Appearance
        // Core biometrics
        .Set<CustomizationFields.Gender>(0.0f) // Male
        .Set<CustomizationFields.Height>(1.0f)
        .Set<CustomizationFields.Weight>(0.35f)
        .Set<CustomizationFields.SkinColor>(new Color32(150, 120, 95, 255))
        
        // Eye properties
        .Set<CustomizationFields.EyeBallTint>(Color.white)
        .Set<CustomizationFields.PupilDilation>(0.66f)
        
        // Eyebrow properties
        .Set<CustomizationFields.EyebrowScale>(0.85f)
        .Set<CustomizationFields.EyebrowThickness>(0.6f)
        .Set<CustomizationFields.EyebrowRestingHeight>(0.1f)
        .Set<CustomizationFields.EyebrowRestingAngle>(0.05f)
        
        // Eyelid states
        .Set<CustomizationFields.EyeLidRestingStateLeft>((0.5f, 0.5f))
        .Set<CustomizationFields.EyeLidRestingStateRight>((0.5f, 0.5f))
        
        // Hair
        .Set<CustomizationFields.HairColor>(new Color(0.1f, 0.1f, 0.1f))
        .Set<CustomizationFields.HairStyle>(CustomizationFields.HairStyle.Spiky)
        
        // Face layers
        .WithFaceLayer<FaceLayerFields.Face>(FaceLayerFields.Face.Agitated, Color.black)
        
        // Body layers
        .WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.TShirt, Color.red)
        .WithBodyLayer<BodyLayerFields.Pants>(BodyLayerFields.Pants.Jeans, new Color(0.15f, 0.2f, 0.3f))
        
        // Accessories
        .WithAccessoryLayer<AccessoryFields.Feet>(AccessoryFields.Feet.Sneakers, Color.red)
        
        .Build(); // Always call Build() at the end
}
```

### Gender-Specific Customization

You can customize based on gender:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    float gender = 0.5f; // 0 = male, 1 = female
    
    Appearance
        .Set<CustomizationFields.Gender>(gender);
    
    if (gender < 0.5f) // Male
    {
        Appearance
            .Set<CustomizationFields.HairStyle>(CustomizationFields.HairStyle.Spiky)
            .WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.TShirt, Color.blue);
    }
    else // Female
    {
        Appearance
            .Set<CustomizationFields.HairStyle>(CustomizationFields.HairStyle.LongCurly)
            .WithBodyLayer<BodyLayerFields.Shirts>(BodyLayerFields.Shirts.VNeck, new Color(1f, 0.75f, 0.8f));
    }
    
    Appearance.Build();
}
```

## Best Practices

### Best Practices for Appearance Customization

Appearance configuration is a dynamic process and must be handled during the runtime initialization phase of the NPC.

### Do's

-   **Configure Appearance in `OnCreated()`**: Always apply appearance changes (using the `Appearance` property) within the `protected override void OnCreated()` method of your custom NPC class.
-   **Finalize Configuration with `Build()`**: The `Build()` method is mandatory to apply all pending changes to the NPC's visual state. Always call it once after defining all customization fields.
-   **Provide Error Fallbacks**: Use `GenerateRandomAppearance()` within a `catch` block to ensure the NPC is visually stable even if customization parameters fail to apply.
-   **Use Appropriate Value Types**: Ensure you pass float or Color types for customization values, as required by the specific `CustomizationFields` type.

### Don'ts

-   **Don't Use `Appearance` in `ConfigurePrefab()`**: The property is for `OnCreated()` and later. To set a default look on the prefab, use `builder.WithAppearanceDefaults(...)`.
-   **Don't Omit `Build()`**: Appearance changes will not take effect unless `Build()` is explicitly called.
-   **Don't Guess Asset Paths**: Use the constants in the field classes.

### Error Handling

Wrapping appearance configuration ensures robustness. If your custom configuration fails (e.g., due to bad parameters or missing assets), the NPC will fall back to a safe, random appearance.

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    try
    {
        // Define dynamic appearance here
        Appearance
            .Set<CustomizationFields.Gender>(0.0f)
            .Set<CustomizationFields.Height>(1.0f)
            .Build();
    }
    catch (Exception ex)
    {
        // Use MelonLogger to report failure
        MelonLogger.Error($"Failed to set appearance for {FullName}: {ex.Message}");
        
        // Fallback: Generate a random, safe appearance
        Appearance.GenerateRandomAppearance();
        Appearance.Build();
    }
}
```


## Complete Appearance Examples

If you want a working reference to copy/paste from, the **[S1API NPC Example Repository](https://github.com/ifBars/S1APINPCExample)** includes multiple NPCs with fully-specified `WithAppearanceDefaults(...)` blocks:

- **[ExamplePhysicalNPC1](https://github.com/ifBars/S1APINPCExample/blob/master/NPCs/ExamplePhysicalNPC1.cs)**
- **[ExamplePhysicalNPC2](https://github.com/ifBars/S1APINPCExample/blob/master/NPCs/ExamplePhysicalNPC2.cs)**
- **[ExamplePhysicalDealerNPC](https://github.com/ifBars/S1APINPCExample/blob/master/NPCs/ExamplePhysicalDealerNPC.cs)**

## Next Steps

Now that you understand appearance customization, explore:

- **[Scheduling System](scheduling-system.md)** - NPC movement and activities
- **[Dialogue System](dialogue-system.md)** - Interactive conversations
- **[Runtime Management](runtime-management.md)** - NPC lifecycle and properties
