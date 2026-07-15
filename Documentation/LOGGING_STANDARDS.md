# DEAL Framework - Logging Standards

## Overview

The DEAL framework uses a centralized logging system (`DealLogger`) with configurable categories. This document establishes the standards that all contributors MUST follow.

## ⚠️ CRITICAL RULES

### DO NOT use direct Debug.Log calls

```csharp
// ❌ WRONG - Never do this in DEAL code
Debug.Log("Something happened");
Debug.LogWarning("Warning message");
Debug.LogError("Error message");

// ✅ CORRECT - Always use DealLogger with a category
DealLogger.Log(LogCategory.UI, "Dialog opened");
DealLogger.LogWarning(LogCategory.FSM, "State not found");
DealLogger.LogError(LogCategory.Card, "Card data is null");
```

### Always choose the most specific category

```csharp
// ❌ WRONG - Too generic
DealLogger.Log(LogCategory.GameLogic, "Button clicked");

// ✅ CORRECT - UI category for UI events
DealLogger.Log(LogCategory.UI, "Confirm button clicked");
```

## Log Categories Reference

| Category | Short Code | Use For |
|----------|------------|---------|
| `UI` | UI | Dialogs, views, buttons, masks, UI transitions |
| `FSM` | FSM | State machine transitions, actions, conditions |
| `Card` | CARD | Card creation, modification, trait changes |
| `Deck` | DECK | Deck shuffling, drawing, discarding |
| `Avatar` | AVATAR | Player/avatar operations, turn management |
| `Event` | EVENT | Event firing, event handling |
| `Animation` | ANIM | Animation callbacks, Feel feedbacks |
| `Network` | NET | Multiplayer, Photon, network sync |
| `Serialization` | DATA | JSON parsing, save/load operations |
| `GameLogic` | LOGIC | Game rules, scoring, win/lose conditions |
| `Input` | INPUT | Touch, mouse, keyboard input handling |
| `Audio` | AUDIO | Sound effects, music, audio management |
| `Localization` | L10N | Text localization, language switching |
| `Tutorial` | TUTOR | Tutorial steps, hints, onboarding |
| `Performance` | PERF | Profiling, performance metrics |

## Log Levels

### `DealLogger.Log()`
- For informational messages during normal operation
- Examples: "Dialog opened", "Card drawn", "State changed to X"
- These are compiled out in release builds (unless DEAL_LOGGING is defined)

### `DealLogger.LogWarning()`
- For recoverable issues that might indicate problems
- Examples: "Fallback used", "Deprecated method called", "Animation timeout"
- Can be disabled via config but enabled by default

### `DealLogger.LogError()`
- For actual errors that need developer attention
- Examples: "Null reference", "Invalid state", "Missing configuration"
- Always logged unless explicitly disabled

## Message Format Guidelines

1. **Be concise but informative**
   ```csharp
   // ❌ Too verbose
   DealLogger.Log(LogCategory.UI, "The dialog named 'ConfirmDialog' has been opened successfully and is now visible to the user");
   
   // ✅ Concise
   DealLogger.Log(LogCategory.UI, "Dialog 'ConfirmDialog' opened");
   ```

2. **Include relevant identifiers**
   ```csharp
   // ❌ Missing context
   DealLogger.Log(LogCategory.Card, "Card modified");
   
   // ✅ With context
   DealLogger.Log(LogCategory.Card, $"Card '{card.name}' trait '{traitName}' set to '{value}'");
   ```

3. **Use string interpolation for dynamic content**
   ```csharp
   DealLogger.Log(LogCategory.FSM, $"Transitioning from '{currentState}' to '{nextState}'");
   ```

## Configuration

The logging configuration is stored in `DealConfig.asset` (the DEALConfigSettings ScriptableObject).

### Runtime Configuration
```csharp
// Enable only specific categories at runtime
DealLogger.Config = DealLogConfig.WithCategories(LogCategory.UI | LogCategory.FSM);

// Use minimal logging (errors and warnings only)
DealLogger.Config = DealLogConfig.Minimal;

// Check if a category is enabled before expensive string operations
if (DealLogger.Config.IsEnabled(LogCategory.Performance))
{
    var expensiveData = ComputeExpensiveDebugData();
    DealLogger.Log(LogCategory.Performance, $"Metrics: {expensiveData}");
}
```

### Conditional Compilation
Log calls are automatically stripped from release builds unless one of these symbols is defined:
- `UNITY_EDITOR` - Logs in editor
- `DEVELOPMENT_BUILD` - Logs in development builds
- `DEAL_LOGGING` - Force enable logging (define in Player Settings)

## Adding New Categories

If you need a new category:

1. Add to the `LogCategory` enum with the next power of 2:
   ```csharp
   /// <summary>Description of what this category covers</summary>
   NewCategory = 1 << 15,    // 32768
   ```

2. Add the short string in `LogCategoryExtensions.ToShortString()`:
   ```csharp
   LogCategory.NewCategory => "NEW",
   ```

3. Add to the editor drawer in `DealLogConfigDrawer.cs`

4. Update this documentation

## Examples by Subsystem

### UI/Dialogs
```csharp
DealLogger.Log(LogCategory.UI, $"Opening dialog type: {dialogType}");
DealLogger.Log(LogCategory.UI, $"Dialog '{name}' transition lock acquired");
DealLogger.LogWarning(LogCategory.UI, "Dialog stack is empty when trying to close");
```

### State Machine
```csharp
DealLogger.Log(LogCategory.FSM, $"Entering state: {state.name}");
DealLogger.Log(LogCategory.FSM, $"Condition '{condition.name}' evaluated to {result}");
DealLogger.LogError(LogCategory.FSM, $"No transition found from state '{currentState}'");
```

### Cards/Decks
```csharp
DealLogger.Log(LogCategory.Card, $"Card '{card.name}' created with traits: {traitList}");
DealLogger.Log(LogCategory.Deck, $"Drew {count} cards from '{deck.name}'");
DealLogger.LogWarning(LogCategory.Deck, $"Deck '{deck.name}' is empty, cannot draw");
```
