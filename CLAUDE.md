# Domain Lib

Godot 4.8 project (mono build), written in **C#**. Godot executable:
`F:\godot_projects\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe`
(use `Godot_v4.8-stable_mono_win64_console.exe` for headless/CLI runs).

This project is a **test bed**: infrastructure is built and tested here first, then ported to a reusable engine library.
Keep engine code free of Godot so it can move into the library unchanged.

## Layout
- `engine/Domain.Dice/`: dice engine, plain C# (net10.0), no Godot dependency. Namespace `Domain.Dice`.
- `tests/Domain.Dice.Tests/`: xUnit tests for the engine.
- `scripts/`, `scenes/`: Godot side (namespace `DomainLib`). `scenes/log_window.tscn` is the main scene.
- `DomainLib.csproj` excludes `engine/**` and `tests/**` from its own compile and references the engine project.
- `engine/` and `tests/` carry a `.gdignore` so Godot doesn't import them.

## Commands
- Build: `dotnet build DomainLib.sln`
- Test: `dotnet test tests/Domain.Dice.Tests`
- Check the project opens cleanly: `Godot_v4.8-stable_mono_win64_console.exe --headless --path . --editor --quit`

Planning notes: `docs/NOTES.md`.
