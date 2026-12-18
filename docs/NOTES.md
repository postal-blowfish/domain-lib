# Domain RPG engine plan (2026-12-17)

**Goal:** one shared Godot engine library used by both a licensed computer game and an official helper app for the tabletop RPG, so a core update reaches the whole suite.

## Layers
- **Engine library:** character builder, hex map and movement, contests and dice. Small, rarely changed.
- **Rules pack (data):** versioned data template holding about 90% of the mechanics. Errata ship as small data patches; a sequel's rule changes can propagate back the same way.
- **Content:** art, maps, virtual DM. The large download.

Saved characters should record which rules version built them.

## Steps
1. Claude Code with remote control on the PC (done).
2. Draft the rules data template.
3. Hex map, tokens and movement.
4. Range, turn tracker, dice roller with a log.

## Map (first slice, 2026-12-18)
- Engine side in `engine/Domain.Map`: hex grid geometry, cell states from the map file, a table of cell
  inhabitants (token to cell, cell to tokens) and a table of cell conditions.
- **Provisional, open question:** should cells hold area effects, or should each effect enforce itself on
  the active token when its turn starts? Built for now as: the effect owns its record (id, source, cells,
  duration, later its rules) and the map keeps an index from each cell to the effects covering it, so the
  map can answer "what is here" and the effect applies itself at turn start (`BattleMap.EffectsOnTurnStart`).
- Several tokens may share a cell for now; nothing enforces one per cell yet.
- Godot view: background, a translucent brown-orange tint on challenging cells, a fixed grid drawn with a
  shader that inverts the brightness underneath, tokens. The old toolbar (Fit, Terrain, Grid) moved into the View menu; the hover readout is in
  the top-left corner. Pan: right/middle-drag on an empty cell, Shift +
  mouse move, WASD/arrows (once the map, not the log input, has focus), one-finger drag on empty map. Zoom:
  wheel, trackpad pinch, two-finger pinch. Left button kept free for tokens. Any point of the map, edges
  included, can be brought to the view centre, but no further. Token placement and the
  sample "Embers" effect are demo data in `MapView` until there is a scenario file.

## To do
- Dice log as a floating panel in the lower right that minimizes to a dice icon (done 2026-12-18; history is
  kept while minimized).
- Menu bar along the bottom that hides off the edge (done 2026-12-18): File (save/load map states, placeholders),
  Map (switch map; edit and new map are placeholders until the editor), View (fit, terrain, grid, dice log,
  auto-hide). Maybe later: a setting to move the bar to the top.
- File > Save/Load Map State: save and load token positions, effects and the like.
- Map > Edit Map and New Map: the map editor.
- Logging system: settings for how detailed the log is, and for which kinds of messages produce notifications.
- When the log is minimized, the icon shows an indicator when a new entry matches the notification settings.

## Workflow
domain-lib is the test bed; port to a library after testing.

## Links
- Class design notes: https://claude.ai/artifact/31uiAu5PMv2Zs74kDPgdfZ
