# Design ideas (not decisions)

Everything here is an idea parked for later, **not** a decision. Nothing in this file is built.
The character data only holds typed placeholder lists for these (`classes`, `conditions`,
`features`, `racialFeatures`); the objects themselves are content and still fluid.

## Conditions as cards

A condition is a card the holder carries, with:

- **Name** and **text** (what it does, in plain words).
- **Domain** it belongs to (Body, Mind, Ego).
- **Severity**: Minor or Major.
- **Elevated** or ordinary. Statuses from magic and power moves are normally Elevated and must be
  countered (resist, downgrade, strip, turn) before a resilience skill's ordinary clear works.
- **Modifiers** it applies (flat, additive, like character modifiers).
- **Blocked keywords**: kinds of action it stops (e.g. Asleep blocks anything needing awareness).
- **Granted keywords**: kinds of action it allows.
- **Duration** and **exit events**: how it ends (rounds, a rest, damage, an action, leaving the situation).

Examples:

- **Asleep**: Mind, Elevated when magical. Blocks actions needing awareness. Lasts five rounds, or
  ends on Stamina damage (wake rule: damage at least domain value minus resilience ranks, minimum 1;
  for sleep any Stamina damage counts), or when dispelled.
- **Comfort**: a card that downgrades the difficulty of the holder's next roll by 5 (or gives +5 to a
  roll with no difficulty). One at a time. Discarded when used, or lost when the character moves on
  from the situation without using it.

## Actions

- A base **Action** class that gathers keywords from its source (skill, item, power, condition) and has
  a default check: *is any active condition blocking one of my keywords?*
- Subclasses by **kind of action** (attack, defense, power move, ...) rather than one class per ability.
  Individual abilities become data on top of those kinds.

## Odds in the game UI

`/odds` in the log window uses `OddsCalculator` in `Domain.Rules`, so the game UI can show the same
tier chances before a player commits to a roll ("players can judge the risk before they act").
