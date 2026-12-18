# Domain Lib

Godot 4.8 project (mono build), written in **C#**. Godot executable:
`F:\godot_projects\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe`
(use `Godot_v4.8-stable_mono_win64_console.exe` for headless/CLI runs).

This project is a **test bed**: infrastructure is built and tested here first, then ported to a reusable engine library.
Keep engine code free of Godot so it can move into the library unchanged.

## Layout
- `engine/Domain.Dice/`: dice expression engine, plain C# (net10.0), no Godot. Namespace `Domain.Dice`.
- `engine/Domain.Rules/`: rules pack loader, character model and sheet, result tiers, odds. No Godot. Namespace `Domain.Rules`.
- `data/rules/core.rules.json`: the versioned rules pack (provisional numbers; formulas are text in the pack).
- `data/characters/sample.character.json`: sample character. Characters store choices and current values only; maxes, recharge and tier are calculated.
- `tests/Domain.Dice.Tests/`, `tests/Domain.Rules.Tests/`: xUnit tests. Rules tests load the real files in `data/`.
- `scripts/`, `scenes/`: Godot side (namespace `DomainLib`). `scenes/log_window.tscn` is the main scene.
- `DomainLib.csproj` excludes `engine/**` and `tests/**` from its own compile and references the engine projects.
- `engine/` and `tests/` carry a `.gdignore` so Godot doesn't import them.
- `docs/NOTES.md` (plan), `docs/design-ideas.md` (parked ideas, not decisions).

## Design constraints
- Keep math additive. Division is off (`DiceSettings.AllowDivision`), and formulas can't use it.
- Rules numbers live in the rules pack, not in code.

## Commands
- Build: `dotnet build DomainLib.sln`
- Test: `dotnet test DomainLib.sln`
- Check the project opens cleanly: `Godot_v4.8-stable_mono_win64_console.exe --headless --path . --editor --quit`
