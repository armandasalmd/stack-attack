# House rules catalogue

The **house rules** a **Room** owner can set in the lobby's settings drawer before a **Match** starts. The engine design is in ADR 0008; the default game (**Hybrid**) is in ADR 0007. The owner decided this list on 2026-12-16. Words in **bold** are defined in `GLOSSARY.md`.

The defaults below **are** Hybrid. A room that changes nothing plays Hybrid.

The drawer shows two groups. The UI never knows what a rule does: the server sends this catalogue (id, group, label, description, choices, default, `requires`) and the UI renders it (hard rule 1).

## 1. House rules

| House rule | Choices | Default | What it does |
| --- | --- | --- | --- |
| **5** | Ordinary · Wild · Wild + play again | **Wild + play again** | *Ordinary*: a normal card between 4 and 6. *Wild*: plays on anything, and anything may follow it. *Wild + play again*: as Wild, and the same player may play again with any card (or end their **Turn**). |
| **10** | Wild · Wild + burns | **Wild + burns** | *Wild*: plays on anything, and anything may follow it. *Wild + burns*: also **burns** the **Stack**, and the same player plays again. |
| **Four of a kind burns** | On · Off | **On** | Four cards of the same rank on top of the Stack burn it, even if more than one player played them. The player who completed the four plays again. |
| **Allow pairs** | On · Off | **On** | *On*: a pair of the same rank can be played at once wherever it beats the top card. *Off*: a pair only on an empty Stack (legacy Luggage). Singles, triples and quads are always allowed. |
| **Three of a kind, play again** | On · Off | **On** | After playing three of a kind, the same player may play again (or end their Turn). |

## 2. Advanced card rules

Extra **power cards**, all off by default.

| Advanced card rule | Choices | Default | What it does |
| --- | --- | --- | --- |
| **7 goes lower** | On · Off | **Off** | The next player must play a 7 or lower, or a wild power card. After that, play returns to normal. |
| **8 skips** | On · Off | **Off** | The next player loses their Turn. With 2 players, the same player plays again. |
| **3** | Ordinary · Attack · Invisible | **Ordinary** | *Ordinary*: a normal card between 2 and 4. *Attack*: plays on anything; the next player **picks up** the Stack and loses their Turn, and the 3 itself is burned rather than picked up. *Invisible*: plays on anything and takes the rank of the card under it, so the next player must beat that card. |
| **Joker reverses** | On · Off | **Off** | *Off*: the deck has no Jokers (52 cards). *On*: 2 Jokers are added (54 cards). A Joker plays on anything and reverses the turn order, and the next player must beat the card under it. With 2 players, reversing changes nothing. |

## Fixed rules (not configurable)

These are Hybrid rules that the drawer does not offer:

- **2** resets the Stack: it plays on anything, and anything may follow it.
- Playing again after any burn.
- The **Swap phase**, and the lowest non-power card in hand starting the Match.
- **Pick up** is allowed at the start of a **Turn** whenever the Stack is not empty, but not during an extra play. Nobody may pass on an empty Stack.
- Drawing back up to 3 happens at the end of the **Turn**, and the turn ends by itself after a play when there is no extra play or nothing more to play (auto end turn).
- A **Hand** of 3, and **Face-up cards** played straight from the table.
- **Forfeit** ends the Match for everyone.

## Room settings (shown separately, not house rules)

These decide who plays and on what terms, not how cards behave:

- player count, 2–5;
- private room;
- turn timer (Stage 2);
- **Entry fee** (Stage 4).

## Behaviour to pin in tests

These are interactions the rules engine spec (#19 and its follow-ups) must cover. Each is a default chosen here; change it in this file first.

- With **10: Wild**, four of a kind is the only burn.
- **Wild** power cards (2, a wild 5, a wild 10, an Attack or Invisible 3, a Joker) still play on a **7 goes lower**.
- **8 skips**: one skip per 8 played, so a pair of 8s skips two players.
- An **Invisible 3** or a Joker on an empty Stack: the next player may play anything.
- **Four of a kind** counts ranks as played, so an Invisible 3 does not count as the rank it copies.
- **Allow pairs: Off** blocks a pair even after a wild 5. A pair is only allowed when the Stack is empty.
