# 7. Ship the Hybrid rule set first, and keep the legacy coin economy in progression

- **Status**: Accepted
- **Date**: 2026-12-16

## Context

"Game rules" was an open decision in ADR 0001. Stack Attack rebrands the old Luggage game, which is a shedding game from the **Palace** family (also sold as Karma). The spike in issue #5 (`docs/legacy-notes.md`) found several problems:

- The legacy server only implemented one rule set, "Classic" (power cards 2, 5, 10).
- That rule set had bugs, and its rules text disagreed with its code.
- Three other rule sets existed only as text in the old UI.

Luggage also had a coin economy: entry fees from 0 to 10K coins, payouts by place with a 5% house cut, and 7-day daily rewards. The game service moved those coins itself.

The owner answered the spike's open questions on 2026-12-16. This ADR records the answers that shape the rules engine and the service boundaries. The names used here are defined in `GLOSSARY.md`.

## Decision

### Stage 1 ships one rule set: Hybrid

Hybrid uses a standard Palace base and adds Luggage's 5.

- **Players and deck**: 2–5 players and one 52-card deck. Ranks run from 2 (low) to A (high); suits do not matter.
- **Deal**: each player gets 3 blind cards, then 3 face-up cards on top, then a hand of 3. The rest is the draw pile.
- **Swap phase**: before the first turn, each player may swap hand cards with their own face-up cards.
- **First turn**: the stack starts empty. The player holding the lowest non-power card in their hand starts; ties go to the lower seat. If nobody holds a non-power card, seat 1 starts. Play then follows seat order.
- **Playing**: on your turn, play one or more cards of the **same rank**. Each card must be equal to or higher than the top card of the stack. Any card goes on an empty stack. Sets of any size follow this ordering. **Three of a kind** gives the same player another play (optional).
- **Power cards**:
  - **2**: plays on anything, and anything may follow it.
  - **5**: plays on anything, anything may follow it, and the same player may play again with any card.
  - **10**: burns the stack, and the same player plays again on the empty stack.
- **Four of a kind** on top of the stack burns it, even if more than one player played the four cards. The player who completed it plays again.
- **Pick up**: a player may pick up the whole stack instead of playing whenever the stack is not empty, which ends their turn. They must pick up when they have no legal play. Nobody may pass on an empty stack. Picking up is not allowed during an extra play (after a 5 or three of a kind); the player plays again or ends their turn instead (owner decision, 2026-12-18).
- **Drawing**: at the end of a turn, the player draws back up to 3 cards while the draw pile lasts. Cards drawn are never played in the same turn.
- **End of a turn**: a turn ends when the player picks up, ends an optional extra play, or has played and has no extra play or nothing more they can play. The last case ends by itself (**auto end turn**), so nobody has to end a turn just because they are stuck. This also applies to extra plays: an extra play is only taken if the player still has a card they can play. If a 10, four of a kind or a 5 empties the hand while the draw pile still has cards, the turn ends there and the player draws, because the reserve is only played once the draw pile is empty too. Once the draw pile is empty, an extra play continues from the face-up cards, and then from the blind cards, one at a time. (Clarified by the owner on 2026-12-16 and 2026-12-17.)
- **Reserve**:
  - Once the hand and the draw pile are empty, the player plays their face-up cards straight from the table.
  - After those, they flip one blind card per play. If the card is legal, it is played. If not, they pick up the stack together with that card.
- **End**: players finish in order and get places. The last player still holding cards is the loser, and the match ends.
- **Forfeit**: a forfeit ends the match for everyone, and the forfeiting player is the loser. A player who has already finished keeps their place and cannot forfeit (owner decision, 2026-12-22).

Other variants come later as **house rules**, which are options on the same engine, not copies of it (ADR 0008). The full list, with Hybrid as the defaults, is in `docs/house-rules.md`. It covers the 5, the 10, four of a kind, pairs, three of a kind, and the advanced card rules for 7, 8, 3 and Jokers.

### The coin economy is kept, and owned by progression

We keep Luggage's economy as the baseline: coins, an entry fee chosen when the room is created, payouts by place, and daily rewards. The owner plans to make it richer and more engaging in Stage 5, but not to push it towards gambling.

The game service does **not** move coins. It reports each player's place in `MatchFinished`, and progression turns places into payouts (Stage 4). Nothing about coins is built before Stage 4.

## Alternatives considered

- **Standard Palace.** Well known, but it would drop the 5 that Luggage players knew.
- **Luggage "Classic" with its bugs fixed.** Its restrictions on playing several cards (a pair only on an empty stack, otherwise triples or quads) were confusing and inconsistent. It also moved face-up cards into the hand all at once and had no swap phase.
- **Forfeiting player drops out while the rest play on.** The owner kept the legacy behaviour (the match ends for everyone) because it is simpler and keeps the payouts easy to reason about.
- **No economy, only XP and ranks.** Simpler, and it avoids looking like gambling. The owner chose to keep coins because they are core to the game's appeal, as in Durak apps.
- **Game service moves coins (legacy).** This would mix rules with player balances in one place. ADR 0003's one-owner-per-fact rule puts balances in progression.

## Consequences

- The Stage 1 rules engine spec (`Game.Rules` plus xUnit tests) can now be written. Each rule above, and each legacy bug listed in `docs/legacy-notes.md` section 2.9, becomes a test.
- Picking up voluntarily is allowed, so the server's list of legal moves includes "pick up" whenever the stack is not empty, except during an extra play.
- The 5's extra play is optional ("may play again"), so ending the turn must also be a legal move after a 5.
- Stage 4: when a room with an entry fee is created or joined, someone must check the player's balance. The game service will need to ask progression, or progression must reserve the coins; decide that in the Stage 4 events ADR.
- The rules page in `apps/web` describes Hybrid in copy only; it never encodes the rules (hard rule 1).
