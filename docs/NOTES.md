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

## Map editor (2026-12-18)
- Map > Edit Map edits the current map; Map > New Map picks an image anywhere on disk and names the map.
- Paint: left drag paints the active state (buttons on the panel, or keys 1 clear, 2 challenging, 3 impassable);
  Ctrl + left drag erases to clear. One finger paints on a touch screen; a second finger turns it into a pinch
  and takes the stroke back. Navigation is unchanged.
- Overlays: gray impassable, brown-orange challenging, none for clear. Always on in the editor; View > Terrain
  toggles them in play.
- Grid: hex size and offset sliders. Auto-read: a brightness threshold (0 = off) marks darker cells impassable
  and the rest clear, never deciding challenging; borderline cells (within 4 points) are outlined in yellow.
- Choice made: cells painted by hand in this editing session are never changed by auto-read, and neither are
  challenging cells. Moving the grid re-reads with the current threshold.
- Every slider has a number box that can be typed into.
- Undo: Ctrl+Z, 3 steps by default (Steps kept on the panel, saved in settings). One stroke, or one slider drag,
  is one step.
- Save (Ctrl+S); Done leaves. Leaving, switching maps, starting a new map or quitting with unsaved changes
  asks: Save, Discard or Cancel.

## Map editor, loose ends (2026-12-18)
- The panel has three tabs: Paint, Grid, Info. History and Save / Done stay below them.
- Brushes: Small (one cell) and Large (the cell and its six neighbours). Buttons on the Paint tab, and B
  switches. In the editor the cursor outlines every cell the brush covers. Decided: a key (B) toggles the
  brush, the panel buttons cover touch screens, and the mouse wheel stays as zoom.
- Fill map: Clear... or Impassable... makes every cell that state, after a confirm dialog. One undo step.
  It's a fresh start for auto-read: no cell counts as hand-painted afterwards (undo brings the marks back).
- Info tab: the map's name and lore. Map-wide mechanics are a placeholder: the file carries a
  "mechanics" list ({id, note}), the tab lists any, nothing uses them yet. Name and lore count as unsaved
  changes but aren't part of undo (the text boxes have their own).
- Where maps live:
  - user://maps/ is the player's folder (on Windows, %APPDATA%/Godot/app_userdata/Domain Lib/maps). New maps,
    saves, copies and renames go there, so saving works in an exported game.
  - res://data/maps/ holds the built-in starters, read-only. Saving an edited built-in writes a copy with the
    same file name into user://maps/, and the copy is used instead of the built-in from then on (the starter
    arena, and its demo party, included). Delete the copy to get the original back.
  - Map > Open Map File... opens a .map.json from anywhere on disk; saving writes it back in place.
- Map menu: Rename Map... (your maps only; changes the name and the file name to match), Duplicate Map
  (any map, copied into your folder as "Name (copy)" with its image), Delete Map... (your maps only, after a
  confirm dialog; the image goes too unless another of your maps uses it). Switch Map lists maps by name,
  tagged (built-in) or (file).
- A map's image sits next to its map file and is brought along when a map is saved somewhere new.
  In an exported game a built-in image exists only in imported form, so it's written out as a PNG then.

## Tokens and movement (2026-12-18)
- Click a token to select it: it glows (a pulsing edge and a slight brightness lift) and gets thin corner
  brackets. Click another token to switch; click empty ground out of reach, right-click anywhere on the map
  (a right press released without dragging; right-drag still pans), or press Esc, to deselect.
- Action bar (lower left): the token's name and movement left, then Move (the default, and the only working
  action), Skills and Powers (placeholders), four hot bar slots (placeholders) and New Round.
- Reach: very faint teal-blue cells are within the token's movement, faint violet ones need double movement.
  The shading uses hues opposite the green / yellow guideline on purpose, so the line keeps its contrast. Hovering a cell in
  reach shows the path and its cost; clicking it walks the token there and notes the move in the log.
- Costs: 1 per cell; impassable blocks; challenging costs 1.5 per cell. In whole points that alternates
  within a turn (1st one entered costs 2, 2nd costs 1, 3rd costs 2...), carrying over between moves in the
  same turn.
- Guideline: hovering a cell draws a thin line from the token through the centres of the path's cells:
  green within movement, yellow within double movement, red beyond (the route it would take), or a straight
  red line when there's no way there at all.
- Planning readout: while a token is selected with Move active, a small panel follows the cursor: "Planning
  movement", the path's cells (and how many are challenging) and cost, movement and double movement left,
  what's left after the move, or how far out of reach it is / why there's no way there.
- Icons instead of words: an up-right arrow (icons/move.svg) stands for movement, coloured like the
  guideline: green for movement, yellow for double movement. A red X (icons/cross.svg, reusable) marks
  out of reach / can't get there. Used in the readout and the action bar; scripts/IconText.cs builds
  lines with {move} / {double} / {out} (red X) / {x} (X in the text's colour) markers.
- Palette: green / yellow / red mean movement / double movement / out of reach, for lines and icons alike.
- Choices made: cells holding another token can't be entered or passed through. With no turn tracker yet,
  New Round resets everyone's movement and challenging count. Movement values are arbitrary demo numbers
  (knight 5, cleric 5, mage 6, rogue 7, beast 8, demon 6).

## Game state and actions (2026-12-18)
- Design rules for later networking and other platforms are in CLAUDE.md ("Design rules"); nothing network
  related is built.
- `Encounter` (engine) holds a map in play: its tokens by permanent id (`Token`: id, name, movement value,
  team, picture), where they stand, movement spent and the challenging count. The UI reads it and changes it
  only with actions (`MoveToken`, `StartNewRound`) through `Encounter.Apply`, which checks them first and
  keeps a history of applied actions.
- Ids look like "token-" plus 32 hex digits. The demo party gets new ids each time the arena loads (there's
  no scenario file to keep them in yet); the Embers effect got an id too and points at the demon by id.
- Local identity: `LocalSeat.Identity`, always the GM for now. Only the GM may act; nothing is hidden from
  anyone yet. The checks sit in `Encounter.CanSee` / `CanDo` so rules can go there later.

## Play-test fixes (2026-12-18)
- WASD and the arrow keys move the map itself: W pushes it up the screen, D to the right (was the reverse).
- Grid lines are 1 pixel (were 1.5) at opacity 0.45 (was 0.8); the cursor and selection outlines stay 1.5.
- Impassable cells are shaded near-black (were mid gray).
- Walls: every edge between an impassable cell and one that can be entered gets a 3 px light line
  (`BattleMap.WallEdges`, drawn by `scripts/map/WallLayer.cs` above the grid). Edges along the outside of the
  grid aren't walls. Shown with the terrain overlays (View > Terrain, always in the editor).
- Right-click deselects (see Tokens and movement).
- The dice log starts minimized to its dice icon, so the keyboard goes to the map at startup (WASD pans
  without clicking first). Its minimize button is labelled "Minimize" (was a small "_"); minimizing also
  takes the keyboard off the log's input.

## UI direction
- Show as much information as possible in the UI for now; options to suppress readouts come later.

## To do
- Dice log as a floating panel in the lower right that minimizes to a dice icon (done 2026-12-18; history is
  kept while minimized).
- Menu bar along the bottom that hides off the edge (done 2026-12-18): File (save/load map states, placeholders),
  Map (switch map; edit and new map are placeholders until the editor), View (fit, terrain, grid, dice log,
  auto-hide). Maybe later: a setting to move the bar to the top.
- File > Save/Load Map State: save and load token positions, effects and the like.
- Map editor (first pass and loose ends done 2026-12-18). Not in it: tokens and effects (see scenarios).
- Scenarios: build a scene by picking a map and placing tokens, then save that as a scenario (a save of its
  own, built on top of a map). Token placement stays out of the map editor.
- Map-wide mechanics: decide what they are and let the Info tab edit them.
- Exporting (set up 2026-12-18): export_presets.cfg has a Windows Desktop preset whose non-resource filter is
  res://data/*.json, so the rules pack, the sample character and the arena test map ship as built-in data
  (people get a map to play with straight away). Checked with a pack-only export. Export templates aren't
  installed yet, so a full game export needs them first.
- Action categories (Skills, Powers...) that open into lists of options that check themselves and only
  offer valid moves.
- Hot bar next to the categories for presets: groups of skills and powers placed there.
- Turn tracker: turn order and whose turn it is; movement and the challenging count should reset per turn.
- Settings to suppress UI readouts (planning readout by the cursor, status line, log notes...).
- Decide whether allies can pass through each other's cells.
- Selection brackets in the token's team colour (once tokens have teams).
- Ids for maps (and other saved things) once there's a reason to point at them, e.g. from scenarios.
- Rules for what each role and team may see and do; a way to switch the local identity to test them.
- Logging system: settings for how detailed the log is, and for which kinds of messages produce notifications.
- When the log is minimized, the icon shows an indicator when a new entry matches the notification settings.

## Workflow
domain-lib is the test bed; port to a library after testing.

## Links
- Class design notes: https://claude.ai/artifact/31uiAu5PMv2Zs74kDPgdfZ
