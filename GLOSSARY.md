# Glossary

The shared language for Stack Attack. Use these terms in issues, code, tests and PRs; don't drift to the synonyms listed under _Avoid_. `/grill-with-docs` and `/domain-modeling` add terms as they get resolved.

The card game's rules are decided in ADR 0007 (the **Hybrid** rule set); this file only names things.

## Platform

| Term | Meaning | Avoid |
| --- | --- | --- |
| **Match** | One game from deal to result, played by two or more players. Owned and run by the game service. | game (ambiguous with the product), round |
| **Room** | The lobby a match is created in; players join it before the match starts. | lobby (that's the UI screen), session |
| **Room code** | Short human-shareable code (and link) used to join a room. | invite id |
| **Guest** | A player identified only by a guest ID stored in the browser; no account. Stage 1–2. | anonymous user |
| **Guest ID** | Random ID generated and stored client-side that identifies a guest across reloads. | user id (reserved for accounts) |
| **Guest name** | The friendly name the server gives a **Guest**, e.g. "Brave Otter". Always the same for one **Guest ID**, with a number added if the **Room** already has it. | nickname, username (reserved for accounts) |
| **Intent** | A message from a client asking to do something (e.g. play a card). The server validates it against the rules and may reject it. | move, action (when meaning the client's request) |
| **Legal moves** | The set of intents the server says the current player may send right now. The frontend only offers these. | valid actions |
| **Match state** | The authoritative state of a match, held by the game service. Clients receive views of it. | game state on the client |
| **Contract** | A boundary type written as a C# record (REST DTO or WebSocket message) from which OpenAPI and TS types are generated. | shared types, DTO library |
| **Stage** | One of the delivery stages 0–5 in `AGENTS.md`. Issues carry a `stage-N` label. | phase, milestone |

## Card game

| Term | Meaning | Avoid |
| --- | --- | --- |
| **Rule set** | The rules a **Match** is played by: a named base (Stage 1 has one, **Hybrid**) plus the **House rules** set for its **Room**. | game mode, variant |
| **House rule** | An optional rule the **Room** owner sets before the **Match** starts, changing the base rules (e.g. what the 5 does, or whether three of a kind gives an extra play). | toggle, modifier, setting |
| **Advanced card rule** | A **House rule** that gives an extra card a power (7, 8, 3, Joker). Shown in its own group and off by default. | extra rule |
| **Seat** | A player's fixed position in a **Match**, 1 to 5. Turn order follows seats. | position, slot |
| **Hand** | The cards a player holds and can see. Refilled to 3 from the **Draw pile** while it lasts. | |
| **Draw pile** | The undealt cards players draw from. | deck, source deck |
| **Stack** | The face-up pile in the middle that players play onto. | pile, table, play deck |
| **Reserve** | A player's 6 cards on the table: 3 **Face-up cards** on top of 3 **Blind cards**. Played only once the **Hand** and **Draw pile** are empty. | luggage |
| **Face-up cards** | The 3 visible cards of a **Reserve**. | |
| **Blind cards** | The 3 face-down cards of a **Reserve**, flipped one at a time without looking. | face-down luggage |
| **Swap phase** | The step before the first **Turn** when players may swap **Hand** cards with their own **Face-up cards**. | |
| **Turn** | One player's plays onto the **Stack**. It ends when they **Pick up**, end an optional extra play, or have played with no extra play or nothing more to play (it then ends by itself: auto end turn). They draw back up to 3 at the end. | move |
| **Power card** | A card with a special effect. In **Hybrid**: 2, 5 and 10. | powercard, special card |
| **Burn** | To remove the whole **Stack** from the **Match**. | destroy, eliminate, clear |
| **Pick up** | To take the whole **Stack** into your **Hand** instead of playing. | take home |
| **Place** | A player's finishing position in a **Match** (1st, 2nd, ...). | player state |
| **Loser** | The last player left holding cards; the **Match** ends when only they remain. | looser |
| **Forfeit** | To quit a **Match** before it ends. The forfeiting player is the **Loser** and the match ends for everyone. | surrender, leave |

## Economy

| Term | Meaning | Avoid |
| --- | --- | --- |
| **Coins** | The in-game currency players earn and spend. Not real money. | credits, money |
| **Entry fee** | The **Coins** each player pays to join a **Room**, set when the room is created. | stake, bet, game price, buy-in |
| **Payout** | The **Coins** a player receives at the end of a **Match**, by **Place**. | reward, winnings |
| **Daily reward** | **Coins** granted for signing in on consecutive days. | login bonus |
