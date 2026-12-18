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

## Workflow
domain-lib is the test bed; port to a library after testing.

## Links
- Class design notes: https://claude.ai/artifact/31uiAu5PMv2Zs74kDPgdfZ
