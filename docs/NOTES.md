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
- Save (Ctrl+S) writes data/maps/<name>.map.json; Done leaves. Leaving, switching maps, starting a new map or
  quitting with unsaved changes asks: Save, Discard or Cancel.

## Tokens and movement (2026-12-18)
- Click a token to select it: it glows (a pulsing edge and a slight brightness lift) and gets thin corner
  brackets. Click another token to switch; click empty ground out of reach, or press Esc, to deselect.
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

## UI direction
- Show as much information as possible in the UI for now; options to suppress readouts come later.

## To do
- Dice log as a floating panel in the lower right that minimizes to a dice icon (done 2026-12-18; history is
  kept while minimized).
- Menu bar along the bottom that hides off the edge (done 2026-12-18): File (save/load map states, placeholders),
  Map (switch map; edit and new map are placeholders until the editor), View (fit, terrain, grid, dice log,
  auto-hide). Maybe later: a setting to move the bar to the top.
- File > Save/Load Map State: save and load token positions, effects and the like.
- Map editor, first pass (done 2026-12-18). Not in it yet: bigger brushes; editing tokens or effects; renaming a
  map; deleting maps. New map images are copied into data/maps on first save and load from disk until the Godot
  editor imports them. Saving writes into the project folder (fine for the test bed, not for an exported game).
- Action categories (Skills, Powers...) that open into lists of options that check themselves and only
  offer valid moves.
- Hot bar next to the categories for presets: groups of skills and powers placed there.
- Turn tracker: turn order and whose turn it is; movement and the challenging count should reset per turn.
- Settings to suppress UI readouts (planning readout by the cursor, status line, log notes...).
- Decide whether allies can pass through each other's cells.
- Logging system: settings for how detailed the log is, and for which kinds of messages produce notifications.
- When the log is minimized, the icon shows an indicator when a new entry matches the notification settings.

## Workflow
domain-lib is the test bed; port to a library after testing.

## Links
- Class design notes: https://claude.ai/artifact/31uiAu5PMv2Zs74kDPgdfZ
