# 8. Build the rules engine from a base rule set, Decorator house rules and Strategy power cards

- **Status**: Accepted
- **Date**: 2026-12-16

## Context

ADR 0007 makes **Hybrid** the only rule set in Stage 1. The owner wants rooms to change the rules later. The room owner would open a settings drawer in the lobby and set **house rules** before the match starts, for example "three of a kind gives an extra play" or "what the 5 does". The owner's list is in `docs/house-rules.md`.

The legacy game went the other way: one engine class per rule set (`ClassicEngine`, with the others never built), plus a copy of the engine in the UI. Adding a variant meant copying an engine.

Constraints:

- `Game.Rules` stays pure (ADR 0005 §3): no I/O, no clock, injected random. It takes state plus an intent and returns new state plus events, or a rejection.
- The frontend never knows what a rule does (hard rule 1). It only renders the legal moves and the house-rule switches the server sends.
- The owner is rusty on .NET, and the repo is interview material. The design should use well-known patterns, each in one obvious place.

The words used here (**Rule set**, **House rule**, **Power card**, **Stack**, **Burn**) are defined in `GLOSSARY.md`.

## Decision

We will build the engine from three GoF patterns, each with one job.

### 1. A base rule set behind one interface

`IRules` is the engine's only surface. It has two operations:

- `LegalMoves(state, seat)`: the intents that seat may send. It takes a seat, not just "the current player", because the swap phase is simultaneous and any player may forfeit at any time.
- `Apply(state, intent)`: either the new state plus events, or a typed rejection.

It also deals: `NewMatch(playerCount, random)` shuffles with the injected `Random` and returns a match in the swap phase. A player count outside 2–5 throws `ArgumentOutOfRangeException` (there is no `ApplyResult` to reject with), so `Game.Api` must check the count before calling it, for example when a room is created. Inside `Game.Rules` an intent is an `Intent` record that names the seat that sent it; `Game.Api` maps `Game.Messages` records to intents.

`HybridRules` implements the base rules from ADR 0007: dealing, the swap phase, ordering, playing sets, picking up, drawing, the reserve and the end of the match.

### 2. Decorator for house rules

Each house rule is a class that wraps an `IRules` and changes `LegalMoves`, `Apply`, or both, before or after calling the rules it wraps. An abstract `RulesDecorator` forwards both calls by default, so each house rule overrides only what it changes. Examples:

- `FourOfAKindBurn`: after a play, if the top four cards of the stack share a rank, burn the stack and give the same player another play. This is on by default, because Hybrid includes it.
- `ThreeOfAKindExtraPlay`: after a play of three of a kind, the same player may play again. This is on by default.
- `PairsOnlyOnEmptyStack`: used when "Allow pairs" is off. It removes pair plays from the legal moves unless the stack is empty.

### 3. Strategy for power cards

Each power card's effect is an `ICardEffect`, looked up by rank in a table that is passed to `HybridRules`. The effect answers three questions:

- Can this card go on anything?
- Can anything follow it?
- What happens after it is played (another play, a burn, …)?

Hybrid's table is 2, 5 and 10. House rules that change what a card does pick a different effect for that rank: the 5 (ordinary, wild, or wild + play again), the 10 (wild, or wild + burns), and the advanced card rules for 7, 8, 3 and the Joker. The base rules never change for this. Power cards are not decorators, because they are data about cards, not changes to how a turn flows.

### 4. Factory for assembly

The house rules a room has set are an immutable `RuleOptions` record in `Game.Rules`, with defaults equal to Hybrid. A house rule is either on/off or one of a few named choices (an enum, e.g. the 5). `RuleOptions` also decides the deck: "Joker reverses" adds 2 Jokers. `RulesFactory.Create(RuleOptions)` builds the base, picks the power-card table, and wraps the decorators in **one fixed, documented order**. That is the only place where order is decided.

The base rules leave the turn open after a play. The outermost decorator, `AutoEndTurn`, is always applied: it ends the turn (draw, next seat) unless the play earned an extra play and the player can still play. It is a fixed rule, not a house rule. It is a decorator because it must run after the house rules have decided on any extra play, and because "can still play" must be asked of the fully decorated rules.

### 5. House rules at the boundary

- `Game.Rules` exposes a catalogue of the house rules: id, group ("House rules" or "Advanced card rules"), label, description, choices, default, and `requires`, the other rule a house rule depends on (the drawer greys it out when that rule is off). `Game.Api` sends this catalogue to the lobby. The UI renders the switches blindly, so adding a house rule needs no frontend change.
- The room owner changes switches with an intent that is only allowed before the match starts. `Game.Api` maps the `Game.Messages` record to `RuleOptions`; `Game.Rules` references nothing, so it never sees message types.
- When a match starts, its `RuleOptions` are frozen into the match state. A running match never changes rules. The options can later be stored with the match history.

### Stage order

Stage 1 builds this structure but ships only `RuleOptions.Default`, which is Hybrid, with no settings drawer, catalogue message or settings intent. The drawer and the settings intent come in their own issue after Stage 1.

## Alternatives considered

- **Flags checked inside one engine** (`if (options.ThreeOfAKindExtraPlay) …`). This is the simplest start, but every new house rule touches the core and the conditions tangle together. Hybrid itself becomes harder to read.
- **A pipeline of rule hooks** (Chain of Responsibility: an ordered list of `IRule` validators and after-play effects). Just as valid, and order is equally explicit. We chose Decorator because each house rule stays a self-contained class over one small interface, it is the better-known pattern, and the owner asked for it.
- **One subclass per variant.** With *n* house rules this needs 2ⁿ subclasses.
- **One engine per rule set** (the legacy approach). Variants duplicate shared rules and drift apart.

## Consequences

- **Order is a real behaviour.** For example, a four-of-a-kind burn must be checked before the three-of-a-kind extra play. The factory owns the order, and tests cover each combination of options. The catalogue in `docs/house-rules.md` gives 1,152 combinations, which is few enough to test them all. If the catalogue grows past a few thousand, switch to every pair of house rules plus a seeded random sample of full combinations.
- **Decorators must change `LegalMoves` and `Apply` together.** One contract test, run for every combination of `RuleOptions`, guards this: every move returned by `LegalMoves` must be accepted by `Apply`.
- **A seeded simulation test** plays many random matches for each combination and checks that every match ends with exactly one loser and that no cards are lost or duplicated.
- **The rules page in `apps/web`** describes the base rules and can list the house rules from the catalogue. It still contains no rule logic.
- **Stage 4:** `MatchFinished` can carry the frozen `RuleOptions`, so history and stats can tell variants apart.
