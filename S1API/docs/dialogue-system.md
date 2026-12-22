# Dialogue System

The dialogue system allows you to create interactive conversations with branching dialogue trees, choice-based interactions, and dynamic responses.

## Table of Contents

1. [Overview](#overview)
2. [Native Dialogue Reference](#native-dialogue-reference)
3. [Basic Dialogue Setup](#basic-dialogue-setup)
4. [Dialogue Lines](#dialogue-lines)
5. [Dialogue Containers](#dialogue-containers)
6. [Choice Callbacks](#choice-callbacks)
7. [Dynamic Navigation](#dynamic-navigation)
8. [Dialogue Events](#dialogue-events)
9. [Advanced Features](#advanced-features)
10. [Best Practices](#best-practices)

## Overview

The dialogue system uses keyed dialogue lines and containers:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    // Set keyed dialogue lines
    Dialogue.SetDialogueLines("Reaction/greeting", "Hello there!")
        .SetDialogueLines("Reaction/angry", "I'm not happy about this!");
    
    // Create dialogue container
    Dialogue.BuildAndRegisterContainer("ShopDialogue", c => {
        c.AddNode("ENTRY", "Welcome to my shop! What can I help you with?", ch => {
            ch.Add("BUY_ITEM", "I'd like to buy something", "ITEM_SELECTION")
              .Add("SELL_ITEM", "I want to sell something", "SELL_DIALOGUE")
              .Add("LEAVE", "Never mind", "EXIT");
        });
        
        c.AddNode("ITEM_SELECTION", "Here's what I have available...", ch => {
            ch.Add("PURCHASE", "I'll take it", "PURCHASE_CONFIRM")
              .Add("BACK", "Let me think", "ENTRY");
        });
        
        c.AddNode("PURCHASE_CONFIRM", "That'll be $100. Deal?", ch => {
            ch.Add("YES", "Yes, deal!", "PURCHASE_COMPLETE")
              .Add("NO", "Too expensive", "ENTRY");
        });
        
        c.AddNode("PURCHASE_COMPLETE", "Pleasure doing business!");
        c.AddNode("EXIT", "Come back anytime!");
    });
    
    // Set up choice callbacks
    Dialogue.OnChoiceSelected("PURCHASE", () => {
        // Handle purchase logic
        var playerCash = Money.GetCashBalance();
        if (playerCash >= 100f) {
            Money.ChangeCashBalance(-100f, visualizeChange: true);
            Dialogue.JumpTo("ShopDialogue", "PURCHASE_COMPLETE");
        } else {
            Dialogue.JumpTo("ShopDialogue", "NOT_ENOUGH_CASH");
        }
    });
    
    // Use container when player interacts
    Dialogue.UseContainerOnInteract("ShopDialogue");
}
```

## Native Dialogue Reference

S1API's builders create dialogue that follows the same native model, but they do not expose the game-owned dialogue controller or its serialized content directly. This section explains that model so you can choose the correct dialogue key and avoid assuming that a custom container replaces a native interaction.

### How a Native NPC Interaction Runs

Each NPC has a `DialogueHandler`, a collection of dialogue lines, and usually a `DialogueController`:

1. The controller decides whether interaction is currently allowed and gathers its enabled choices.
2. If at least one choice is available, the controller opens its generic dialogue container at `ENTRY`; the greeting becomes that entry's displayed text.
3. If no choice is available, it displays only a world-space greeting.
4. A temporary greeting override wins before the normal time- and weather-based greeting selection.

Native controllers can also add temporary choices and greeting overrides for gameplay state. Customer requests, supplier meetings, police interactions, and scripted characters use that layer; a container alone does not automatically opt your NPC into those systems.

### Native Dialogue Keys

Since game 0.4.8 there are no dialogue databases or modules. Every line belongs to a dialogue key, and the game groups its keys by prefix. Pass the full key, including the prefix, to `SetDialogueLines` and `GetDialogueLine`. Keys are case-insensitive.

| Key prefix | Native use | Example keys observed in native behaviour |
| --- | --- | --- |
| `Greeting/` | The default response when a player talks to an NPC without an active choice. | `Greeting/rainy_greeting`, `Greeting/morning_greeting`, `Greeting/afternoon_greeting`, `Greeting/night_greeting` |
| `Reaction/` | Short reactive world-space lines used by NPC response behaviour and `PlayReaction`. | `Reaction/noticed_pickpocket`, `Reaction/hurt` |
| `Customer/` | Deal, product-request, sample, and post-deal dialogue. | `Customer/awaiting_deal`, `Customer/deal_request`, `Customer/deal_completed` |
| `Police/` | Arrest, body-search, and vehicle-search dialogue. | `Police/arrest`, `Police/bodysearch_begin` |
| `Supplier/` | Supplier unlock, meeting, dead-drop, and repayment dialogue. | `Supplier/dead_drop_requested`, `Supplier/request_repayment` |
| `Dealer/` | Dealer robbery and inventory-status messages. | `Dealer/fully_defended_against_robbery`, `Dealer/inventory_depleted` |
| `CartelGoon/` | Cartel ambush dialogue. | `CartelGoon/ambush_start` |
| No prefix | Keys your mod defines for its own use. | `my_intro` |

These keys describe the currently inspected game build, not a compatibility promise from S1API. Do not overwrite a game-owned key unless your mod intentionally replaces that native line; prefer a distinct key for dialogue used only by your own code.

### Greeting Selection

The stock `DialogueController` checks active greeting overrides first, in list order. If no override is active, it chooses a `Greeting/` line as follows:

- `Greeting/rainy_greeting` may be selected when the local weather is rainy (above the native threshold) and the random rainy check succeeds.
- `Greeting/morning_greeting` is used from 04:00 through 12:00.
- `Greeting/afternoon_greeting` is used from 12:00 through 18:00.
- `Greeting/night_greeting` is used at other times.

The greeting is independent of a conversation tree. It becomes the text of the controller's generic `ENTRY` node when there are active choices, or appears as a short world-space line when there are none. For custom NPCs, set the relevant `Greeting/` keys only when you rely on this native controller behaviour; otherwise, put your intended opening text directly in your container's `ENTRY` node.

### Line Lookup and Fallback

A key is looked up in this order: lines set with `SetDialogueLines` for that NPC, then the NPC's own native lines, then the game's shared role dialogue (for example `Supplier/*` and `Dealer/*` keys). This is why a custom NPC should set every key that its own native-style behaviour requires instead of depending on a particular vanilla NPC's lines.

```csharp
Dialogue.SetDialogueLines("my_intro", "I have something to discuss.")
    .SetDialogueLines("Greeting/morning_greeting", "Morning.")
    .SetDialogueLines("Greeting/afternoon_greeting", "Afternoon.")
    .SetDialogueLines("Greeting/night_greeting", "Evening.")
    .SetDialogueLines("Reaction/noticed_pickpocket", "Hey! What was that?");
```

> **Updating from game 0.4.7 or earlier:** `BuildAndSetDatabase`, `DialogueDatabaseBuilder.WithGeneric`, and `DialogueDatabaseBuilder.WithModuleEntry` are obsolete. They still apply each entry through `SetDialogueLines`: `Greetings` entries become `Greeting/key`, `Reactions` entries become `Reaction/key`, `Generic` entries keep the bare key, and any other module becomes `Module/key`. Every line is now a random variant, where single-line uses previously showed only the first line. Native keys were also renamed (for example `supplier_unlocked` is now `Supplier/unlocked`), so lines set under old key names no longer replace native lines.

### Native Systems Versus Custom Containers

Use `BuildAndRegisterContainer` and `UseContainerOnInteract` for an interaction that your mod owns. Use [Dialogue Injection](dialogue-injection.md) to add a branch to an existing vanilla container. Do not use either approach to replace a native customer, supplier, dealer, police, or cartel state machine: those systems can add their own greeting overrides, choices, validation, and callbacks as gameplay state changes.

If you need a native line for reference, inspect your locally installed game build and record only the key in your mod's source or documentation. Do not commit or redistribute game assemblies, decompiled source, prefabs, or dialogue assets.

## Basic Dialogue Setup

### Setting Up Dialogue

Dialogue configuration is done in the `OnCreated` method:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    // Basic dialogue setup
    Dialogue.SetDialogueLines("Reaction/greeting", "Hello!");
    
    Dialogue.BuildAndRegisterContainer("BasicDialogue", c => {
        c.AddNode("ENTRY", "Hello there!", ch => {
            ch.Add("GREET", "Hello!", "RESPONSE");
        });
        c.AddNode("RESPONSE", "Nice to meet you!");
    });
    
    Dialogue.UseContainerOnInteract("BasicDialogue");
}
```

## Dialogue Lines

### Setting Lines

`SetDialogueLines` sets this NPC's lines for a dialogue key. Every line you pass is a random variant of the key:

```csharp
// Reaction lines
Dialogue.SetDialogueLines("Reaction/greeting", "Hello there!");
Dialogue.SetDialogueLines("Reaction/angry", "I'm not happy about this!");
Dialogue.SetDialogueLines("Reaction/happy", "That's great news!", "Good to hear!");

// Question lines
Dialogue.SetDialogueLines("Questions/how_are_you", "How are you doing?");
Dialogue.SetDialogueLines("Questions/what_do_you_do", "What do you do for work?");

// Response lines
Dialogue.SetDialogueLines("Responses/good", "I'm doing well, thanks!");
Dialogue.SetDialogueLines("Responses/bad", "Not so good, actually.");
```

### Reading and Playing Lines

```csharp
// A random line for the key, or an empty string when the key has no line
string question = Dialogue.GetDialogueLine("Questions/how_are_you");

// Looks up "Reaction/angry"; a key that contains '/' is used as given
Dialogue.PlayReaction("angry");

// Shows raw text above the NPC for exactly three seconds
Dialogue.ShowWorldText("Over here!", 3f);
```

`GetDialogueLine` returns placeholders such as `{Name}` unreplaced. `PlayReaction` with the default duration of `-1` derives the duration from the line length. `ShowWorldText` shows its text as given, not as a dialogue key, and replaces the obsolete `OverrideText`, which does nothing.

> **Game 0.4.8:** world-space text is local to the client that shows it. `PlayReaction(..., network: true)` no longer sends the reaction to other clients, so call it on every client that should see the reaction.

### Line Features

- **Random Variants**: Each key can hold several lines; one is picked at random
- **Per-NPC Lines**: Lines replace this NPC's native lines for the same key and apply only to this NPC
- **Reusable Keys**: Read the same key from multiple containers and callbacks
- **Local Only**: Lines are not saved or synchronized, so set them on every client, for example in `OnCreated`

Calling `SetDialogueLines` again for the same key replaces its lines. Passing no non-empty lines removes this NPC's S1API lines for the key and restores the native ones.

## Dialogue Containers

### Creating Containers

Containers define the flow of a conversation:

```csharp
Dialogue.BuildAndRegisterContainer("ShopDialogue", c => {
    // Entry node
    c.AddNode("ENTRY", "Welcome to my shop! What can I help you with?", ch => {
        ch.Add("BUY_ITEM", "I'd like to buy something", "ITEM_SELECTION")
          .Add("SELL_ITEM", "I want to sell something", "SELL_DIALOGUE")
          .Add("LEAVE", "Never mind", "EXIT");
    });
    
    // Item selection node
    c.AddNode("ITEM_SELECTION", "Here's what I have available...", ch => {
        ch.Add("ITEM_1", "Buy Item 1 ($50)", "PURCHASE_1")
          .Add("ITEM_2", "Buy Item 2 ($100)", "PURCHASE_2")
          .Add("BACK", "Let me think", "ENTRY");
    });
    
    // Purchase nodes
    c.AddNode("PURCHASE_1", "That'll be $50. Deal?", ch => {
        ch.Add("YES_1", "Yes, deal!", "PURCHASE_COMPLETE")
          .Add("NO_1", "Too expensive", "ITEM_SELECTION");
    });
    
    c.AddNode("PURCHASE_2", "That'll be $100. Deal?", ch => {
        ch.Add("YES_2", "Yes, deal!", "PURCHASE_COMPLETE")
          .Add("NO_2", "Too expensive", "ITEM_SELECTION");
    });
    
    // Completion nodes
    c.AddNode("PURCHASE_COMPLETE", "Pleasure doing business!");
    c.AddNode("EXIT", "Come back anytime!");
});
```

### Container Structure

- **Nodes**: Individual dialogue points with text and choices
- **Choices**: Player options that lead to other nodes
- **Flow**: Linear or branching conversation paths
- **Names**: Unique identifiers for nodes and choices

### Node Types

**Entry Node**: Starting point of the conversation
```csharp
c.AddNode("ENTRY", "Welcome! How can I help you?", ch => {
    ch.Add("OPTION_1", "I need help", "HELP_NODE")
      .Add("OPTION_2", "Just browsing", "BROWSE_NODE");
});
```

**Choice Node**: Node with player choices
```csharp
c.AddNode("HELP_NODE", "What kind of help do you need?", ch => {
    ch.Add("HELP_1", "I need information", "INFO_NODE")
      .Add("HELP_2", "I need items", "ITEMS_NODE")
      .Add("BACK", "Never mind", "ENTRY");
});
```

**End Node**: Terminal node without choices
```csharp
c.AddNode("INFO_NODE", "Here's the information you requested.");
c.AddNode("EXIT", "Thanks for your time!");
```

## Choice Callbacks

### Setting Up Callbacks

Handle player choices with callbacks:

```csharp
// Purchase callback
Dialogue.OnChoiceSelected("PURCHASE", () => {
    const float price = 100f;
    var balance = Money.GetCashBalance();
    if (balance >= price) {
        Money.ChangeCashBalance(-price, visualizeChange: true, playCashSound: true);
        Dialogue.JumpTo("ShopDialogue", "PURCHASE_COMPLETE");
    } else {
        Dialogue.JumpTo("ShopDialogue", "NOT_ENOUGH_CASH");
    }
});

// Information callback
Dialogue.OnChoiceSelected("GET_INFO", () => {
    // Give player information
    SendTextMessage("Here's the information you requested!");
    Dialogue.JumpTo("InfoDialogue", "INFO_GIVEN");
});

// Relationship callback
Dialogue.OnChoiceSelected("COMPLIMENT", () => {
    Relationship.Add(0.5f); // Increase relationship
    Dialogue.JumpTo("SocialDialogue", "COMPLIMENT_RESPONSE");
});
```

### Callback Best Practices

- **Handle success and failure cases**
- **Use `Dialogue.JumpTo()` to navigate programmatically**
- **Don't call `Dialogue.StopOverride()` from `OnNodeDisplayed`** (causes infinite recursion)
- **Use `Dialogue.StopOverride()` from `OnChoiceSelected`** when appropriate

## Dynamic Navigation

### Programmatic Navigation

Jump between dialogue nodes without player input:

```csharp
// Jump to specific node
Dialogue.JumpTo("ShopDialogue", "PURCHASE_COMPLETE");

// Jump to different container
Dialogue.JumpTo("InfoDialogue", "ENTRY");
```

### Conditional Navigation

Navigate based on game state:

```csharp
Dialogue.OnChoiceSelected("CHECK_INVENTORY", () => {
    // Check whether this NPC has room for the item
    if (Inventory.CanItemFit("ogkush")) {
        Dialogue.JumpTo("QuestDialogue", "HAS_ROOM");
    } else {
        Dialogue.JumpTo("QuestDialogue", "NO_ROOM");
    }
});
```

## Dialogue Events

### Node Events

Subscribe to dialogue events:

```csharp
// When a node is displayed
Dialogue.OnNodeDisplayed("PURCHASE_COMPLETE", () => {
    Debug.Log("Purchase completed!");
    // Don't call StopOverride() here!
});

// When a choice is selected
Dialogue.OnChoiceSelected("LEAVE", () => {
    Debug.Log("Player chose to leave");
    Dialogue.StopOverride(); // Safe to call here
});

// When any interaction handled by this NPC ends
Dialogue.OnDialogueEnded(() => {
    Debug.Log("Conversation ended");
});

// Enable or disable a controller-level choice by its destination container
bool updated = Dialogue.SetChoiceEnabled("ShopDialogue", enabled: false);
```

`OnNodeDisplayed` matches the node label supplied by the dialogue container and
`OnChoiceSelected` matches the `ChoiceLabel` of a node choice. Both labels are
case-insensitive. `OnDialogueEnded` is handler-wide: it does not identify the
container that ended. It fires when the native handler ends the interaction,
including when code calls `Dialogue.End()`; the native handler controls the
exact ordering relative to other dialogue events.

`SetChoiceEnabled` targets a controller-level choice, not a choice inside the
current dialogue node. Its key is the destination dialogue container name, not
the displayed choice text. Matching is case-insensitive. The change is live
runtime state only; it is not saved, synchronized, or applied to node choices.
The method returns `false` when the NPC has no matching controller choice.

Callbacks are registered on the NPC's current dialogue handler. Callbacks are
invoked in registration order, duplicate registrations are preserved, and
`ClearCallbacks()` removes all four callback categories and their native event
hooks. Callback exceptions are isolated from other callbacks.

### Important: StopOverride Usage

`Dialogue.StopOverride()` clears the container override set by `UseContainerOnInteract` or `UseContainerOnInteractOnce`, so later interactions use the NPC's normal dialogue flow.

**Safe**: Call `Dialogue.StopOverride()` from `Dialogue.OnChoiceSelected(...)` when you want a temporary container to stop after a choice.

**Unsafe**: Do NOT call `Dialogue.StopOverride()` from `Dialogue.OnNodeDisplayed(...)` — it re-displays the current node and re-fires the event, causing infinite recursion and a stack overflow.

If you hit this, the stack may look like:
```
Stack overflow.
   at UnityEngine.GameObject.GetComponentInChildren(...)
   at S1API.Entities.NPCDialogue.get_Handler()
   at S1API.Entities.NPCDialogue.StopOverride()
   at S1API.Entities.NPCDialogue.<callback>()
   at S1API.Entities.NPCDialogue.Internal_OnNode(System.String)
```

## Advanced Features

### Large Choice Lists (Paging)

Vanilla dialogue UI only displays 8 visible choices (based on the prefab). If a dialogue node has more choices than that, you can opt-in to paging.

This utility patches `DialogueCanvas` to show a page of choices as:

- Up to `ChoicesPerPage` real choices
- A final "More (x/y)" entry to advance to the next page

Enable paging once during your mod initialization:

```csharp
using S1API.Dialogues;

DialogueChoicePaging.Enable(new DialogueChoicePagingOptions
{
    ChoicesPerPage = 7,
    MoreTextFormat = "More ({0}/{1})",
    WrapPages = true
});
```

To stop affecting dialogues:

```csharp
DialogueChoicePaging.Disable();
```

Notes:

- Paging is opt-in and does nothing unless enabled.
- Paging remaps the visible choice index back to the real choice index, so validity checks match the correct underlying choice.

### Multiple Containers

Use different containers for different contexts:

```csharp
// Shop dialogue
Dialogue.BuildAndRegisterContainer("ShopDialogue", c => {
    c.AddNode("ENTRY", "Welcome to my shop!", ch => {
        ch.Add("BUY", "I want to buy", "BUY_MENU");
    });
});

// Social dialogue
Dialogue.BuildAndRegisterContainer("SocialDialogue", c => {
    c.AddNode("ENTRY", "How are you doing?", ch => {
        ch.Add("GOOD", "I'm doing well", "GOOD_RESPONSE");
    });
});

// Quest dialogue
Dialogue.BuildAndRegisterContainer("QuestDialogue", c => {
    c.AddNode("ENTRY", "I have a task for you", ch => {
        ch.Add("ACCEPT", "I'll help", "QUEST_ACCEPTED");
    });
});
```

### Context-Sensitive Dialogue

Change dialogue based on game state:

```csharp
Dialogue.OnChoiceSelected("CHECK_STATUS", () => {
    var relationship = Relationship.Delta;
    if (relationship >= 3.0f) {
        Dialogue.JumpTo("FriendlyDialogue", "ENTRY");
    } else if (relationship >= 1.0f) {
        Dialogue.JumpTo("NeutralDialogue", "ENTRY");
    } else {
        Dialogue.JumpTo("HostileDialogue", "ENTRY");
    }
});
```

### Dynamic Text

Node text is fixed when the container is built. To show current game state, build the container again when a conversation starts:

```csharp
Dialogue.OnConversationStart(() => {
    float cash = Money.GetCashBalance();
    Dialogue.BuildAndRegisterContainer("DynamicDialogue", c => {
        c.AddNode("ENTRY", $"You have ${cash:F2}. What would you like to do?", ch => {
            ch.Add("SPEND", "Spend money", "SPEND_MENU");
        });
        c.AddNode("SPEND_MENU", "Take a look.");
    });
});
```

## Best Practices

### Do's

- **Use meaningful node and choice names** for debugging
- **Handle all possible outcomes** in choice callbacks
- **Test dialogue flows thoroughly** to ensure they work correctly
- **Use `Dialogue.JumpTo()` for programmatic navigation**
- **Call `Dialogue.StopOverride()` from choice callbacks** when appropriate

### Don'ts

- **Don't call `Dialogue.StopOverride()` from `OnNodeDisplayed`** (causes infinite recursion)
- **Don't create infinite loops** in dialogue flows
- **Don't forget to handle error cases** in choice callbacks
- **Don't use overly complex dialogue trees** that are hard to maintain

### Error Handling

Wrap dialogue configuration in try-catch blocks:

```csharp
protected override void OnCreated()
{
    base.OnCreated();
    
    try
    {
        Dialogue.BuildAndRegisterContainer("MyDialogue", c => {
            // Dialogue configuration
        });
        
        Dialogue.OnChoiceSelected("MY_CHOICE", () => {
            // Choice handling
        });
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"Failed to set up dialogue for {FullName}: {ex.Message}");
    }
}
```

### Performance Considerations

- **Keep dialogue trees reasonable** - overly complex trees can impact performance
- **Use efficient choice callbacks** - avoid expensive operations in callbacks
- **Test with multiple NPCs** - ensure dialogue works well together
- **Monitor dialogue performance** in multiplayer environments

## Complete Example

For a working NPC that wires up a dialogue container, callbacks, and programmatic navigation, see **[ExamplePhysicalNPC1](https://github.com/ifBars/S1APINPCExample/blob/master/NPCs/ExamplePhysicalNPC1.cs)**.

## Next Steps

Now that you understand the dialogue system, explore:

- **[Customer Behavior](customer-behavior.md)** - Customer system details
- **[Relationship Management](relationship-management.md)** - Relationship system
- **[Runtime Management](runtime-management.md)** - NPC lifecycle and properties
