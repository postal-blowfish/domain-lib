# Domain Lib

Godot 4.8 project (mono build), written in **C#**. Godot executable:
`F:\godot_projects\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe`
(use `Godot_v4.8-stable_mono_win64_console.exe` for headless/CLI runs).

This project is a **test bed**: infrastructure is built and tested here first, then ported to a reusable engine library.
Keep engine code free of Godot so it can move into the library unchanged.

## Layout
- `engine/Domain.Dice/`: dice expression engine, plain C# (net10.0), no Godot. Namespace `Domain.Dice`.
- `engine/Domain.Rules/`: rules pack loader, character model and sheet, result tiers, odds. No Godot. Namespace `Domain.Rules`.
- `engine/Domain.Map/`: hex grid geometry, map file load and save, cell states, inhabitants, area effects (provisional), the editing session (painting, grid fit, brightness auto-read, undo), token movement (reach, costs), and the encounter: the game state of a map in play (`Encounter`, `Token`, actions in `EncounterAction.cs`, `Identity`, `Ids`). No Godot. Namespace `Domain.Map`.
- `data/maps/`: built-in map files (`*.map.json` plus background image), read-only starters. Player maps save to `user://maps/` (`scripts/map/MapLibrary.cs`); `data/tokens/`: token portraits.
- `data/rules/core.rules.json`: the versioned rules pack (provisional numbers; formulas are text in the pack).
- `data/characters/sample.character.json`: sample character. Characters store choices and current values only; maxes, recharge and tier are calculated.
- `tests/Domain.Dice.Tests/`, `tests/Domain.Rules.Tests/`, `tests/Domain.Map.Tests/`: xUnit tests. Rules and map tests load the real files in `data/`.
- `scripts/`, `scenes/`: Godot side (namespace `DomainLib`). `scenes/main.tscn` is the main scene (`scripts/MainScreen.cs`): the map view (`scenes/map_view.tscn`, `scripts/map/`) fills the window and the dice log (`scenes/log_window.tscn`) floats in the lower right, minimizing to a dice icon (`icons/`). A menu bar (`scripts/MenuDock.cs`) docks along the bottom and auto-hides off the edge. The map editor panel is `scripts/editor/`; token selection, movement and the action bar are `scripts/play/`, with the app's local identity in `scripts/play/LocalSeat.cs`. Grid shader in `shaders/`.
- `DomainLib.csproj` excludes `engine/**` and `tests/**` from its own compile and references the engine projects.
- `engine/` and `tests/` carry a `.gdignore` so Godot doesn't import them.
- `docs/NOTES.md` (plan), `docs/design-ideas.md` (parked ideas, not decisions).

## Design constraints
- Keep math additive. Division is off (`DiceSettings.AllowDivision`), and formulas can't use it.
- Rules numbers live in the rules pack, not in code.

## Design rules (keeping networking and other platforms possible later)
No network code yet, and ports, invites and networking are out of scope for now. These habits keep that door open; every change follows them:
1. **Game state lives in the engine, never in UI scripts.** Token positions, movement spent and the like sit in engine objects (`Encounter`). UI scripts hold only view state (what's selected, hovered, animating).
2. **Every change to game state goes through an action.** The UI builds an action object (`MoveToken`, `StartNewRound`...) and hands it to `Encounter.Apply`, which checks it and applies it or turns it down with a reason. The UI never edits state directly. `Encounter.Check` previews without applying; this is also the future lock-in / Commit flow.
3. **Permanent unique ids** (`Ids.New(kind)`) for tokens, and for most other things (maps, effects and so on) where that doesn't make things confusing. Show names to people, never ids.
4. **Only the engine rolls dice,** through its roller (`Domain.Dice`).
5. **The app always knows its local identity** (`LocalSeat.Identity`: a role and team). The UI asks the engine what that identity may see and do (`Encounter.CanSee`, `CanDo`) before showing or offering things, and passes it with every action. For now it's always the GM; later, rules for who can see and do what get defined, and roles are switched to test them.

## Commands
- Build: `dotnet build DomainLib.sln`
- Test: `dotnet test DomainLib.sln`
- Check the project opens cleanly: `Godot_v4.8-stable_mono_win64_console.exe --headless --path . --editor --quit`
