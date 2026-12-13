# Legacy notes: what to keep from Luggage

Spike for issue #5. Stack Attack is a rebrand of the old **Luggage** game. This file records what the legacy repos do, what we keep, change or drop, and what still needs a decision from the owner. It is a reference for the Stage 1 rules engine spec; it is **not** a spec itself.

- Sources (read-only, explored with the `explore-legacy` skill):
  - `luggage-game`: old React UI (Create React App, Redux, socket.io client). Paths below start with `ui:`.
  - `luggage-game-api`: old Node/Express API (socket.io, Mongo via Mongoose, Redis via redis-om). Paths below start with `api:`.
- Verdicts: **keep** (port the idea as is), **change** (port it in a different form), **drop** (do not port).
- Nothing here is copied code. Every rule must be rewritten in `backend/game/Game.Rules` with an xUnit test (hard rule 1).

## 1. Summary

Luggage is a **Shithead / Palace style shedding game**. Each player has 3 face-down cards, 3 face-up cards on top of them and a hand of 3. You must play a card of equal or higher rank on the pile, or pick the whole pile up. Power cards (2, 5, 10) break the ordering. The first player to get rid of all their cards wins, and the last one left loses.

Only one rule set ("Classic") was implemented on the server. Three more ("Classic, any of same kind", "More power cards", "Shithead") exist only as rules text and a disabled dropdown in the UI.

The legacy server logic and the legacy rules text **disagree in several places** (section 2.9). The code is the more reliable record of how the game actually played, but some of its behaviour looks like bugs. Those cases are listed as open questions (section 6), not decided here.

## 2. Rules

### 2.1 Deck and cards

| What | Legacy | Verdict |
| --- | --- | --- |
| Deck | One standard 52-card deck, no jokers. Ranks `2..10, J, Q, K, A` (2 low, A high); suits `C D H S`. `api:src/utils/Deck.ts` | **Keep.** Model `Rank` and `Suit` as enums and `Card` as a record. Do not use strings. |
| Card encoding | A string such as `"10H"` whose rank is read from its length (`api:src/features/game/engine/BaseEngine.ts`, `valueStatic`) | **Drop.** Stringly typed and easy to break. If the wire format needs a compact form, define it in `Game.Messages`. |
| Suits | "Kind of the card does not matter in this game" (`ui:src/components/templates/GameRulesTab/rules/SharedRules.tsx`). Suits only affect display. | **Keep.** |
| Shuffle | `cards.sort(() => Math.random() - 0.5)` (`api:src/utils/Deck.ts`) | **Change.** That shuffle is biased. Use Fisher-Yates with an injected, seedable `Random` (ADR 0005 §3) so tests are deterministic. |

### 2.2 Setup (deal)

| What | Legacy | Verdict |
| --- | --- | --- |
| Deal | Each player gets 3 face-down cards, 3 face-up cards on top of them and 3 cards in hand. The rest is the draw pile. Server: `api:src/features/game/actions/startGame/StartGame.ts` (takes 3 for the hand, then 6 for the "luggage"). Text: `SharedRules.tsx`. | **Keep.** |
| Luggage storage | The 6 table cards are one comma-separated string. Slots 0–2 are face down and 3–5 face up; a taken card leaves an empty slot (`",,,,,"` means all gone). `api:.../playCards/PlayCards.ts` `takeUpLuggage` | **Drop** the encoding. Use two typed lists. |
| First card | Text says to reveal the first card of the draw pile to start the pile. Not implemented: the pile starts empty. | **Open question** (Q4). |
| Starting player | Text: the player to the dealer's right. Code: always seat 1, the room creator (`activeSeatId: 1`). | **Change.** Seat 1 always starting favours the host. **Open question** (Q4). |
| Swap phase | The Shithead variant text lets players swap hand cards with face-up cards before play (`ShitheadRules.tsx`). Not implemented. | **Open question** (Q3). |

### 2.3 Turn flow

A turn is **one or more play intents, then an end-turn intent**. The server keeps a per-turn `submitQueue` of the cards played so far this turn.

1. **Play cards** (`api:.../playCards/PlayCards.ts`): the player sends one or more hand cards. The server checks they are in the hand, that it is their turn and that `canPlayCards(pile, submitQueue, newCards)` passes (section 2.4). The cards move from the hand to the pile and are appended to `submitQueue`. If they burn the pile (section 2.5), the pile is cleared. **Change:** in Stack Attack this becomes one `PlayCards` intent validated by `Game.Rules`.
2. **Finish turn** (`api:.../finishTurn/FinishTurn.ts`):
   - If the player played nothing (`submitQueue` empty) and the pile is not empty, they **take the whole pile into their hand** ("Take home" in the UI). **Keep** as a rule. The intent name is still open (rebrand map).
   - If they played nothing and the pile is empty, the turn just passes. **Open question** (Q6).
   - They draw from the draw pile back up to **3 cards in hand** (`tryDrawCards`). **Keep.**
   - Play moves to the next seat that has not finished (`nextSeatId`). Seats wrap around, so play is clockwise in seat order. **Keep.**
3. **Auto-complete**: the client ends the turn by itself when no further play is allowed (`ui:src/gameEngine/engine/ClassicEngine.ts`, `shouldAutoComplete`, plus a user setting `autoComplete`). **Change:** this is rule logic on the client, which hard rule 1 forbids. The server ends the turn automatically when no continuation is legal, or offers "end turn" as the only legal move. Drop the setting.
4. **Choice to pick up**: nothing forces a player to play when they can. They may end the turn with no plays and pick up the pile on purpose. **Open question** (Q6).

### 2.4 Playing order (what can go on what)

From `ClassicEngine.canPlayCards` / `canPutOver` (`api:src/features/game/engine/ClassicEngine.ts`):

- A card may go on the pile's top card if its rank is **equal or higher** (`indexOf(top) <= indexOf(new)`). **Keep.**
- **Power cards** 2, 5 and 10 can go on anything, and **anything can go on them** (the check passes if *either* card is a power card). **Keep** for 2 and 5. For 10 it does not matter, because the pile is burned.
- Every card played within the same turn must also obey the ordering against the card before it in `submitQueue`.
- **Play count** (`putCountCorrect`): one card per turn, unless a **continuation** lets you add more:
  - a **5** lets you add another play;
  - a **10** lets you add another play;
  - **3 or 4 of the same rank** in a row let you add another play.
  - A **pair** (2 of the same rank) is allowed only as the first play of a turn on an **empty pile**.
- **Keep** the ordering and the continuation idea. Several edge cases are inconsistent; see section 2.9.

### 2.5 Burning the pile

From `ClassicEngine.shouldDestroy` and `PlayCards.ts`:

- Playing a **10** burns the pile: all its cards leave the game (`deadCardsCount` goes up).
- Playing **4 of the same rank within one turn** burns the pile.
- **Keep** both. Whether four of a kind *across* turns burns (Shithead does this) is **open** (Q5).

### 2.6 Special cards (Classic)

Text: `ui:.../rules/ClassicRules.tsx`. Behaviour: `ClassicEngine.ts`.

| Card | Rules text | Actual server behaviour | Verdict |
| --- | --- | --- | --- |
| 2 | Play any time; next player's turn | Wild: plays on anything, anything plays on it. Not a continuation, so the turn ends. | **Keep** (text and code agree). |
| 5 | Play any time, then play any other card | Wild and a continuation. Bug: see 2.9 (b). | **Keep**, fix the bug. |
| 10 | Play any time; burns the pile | Burns the pile and is a continuation. Bug: see 2.9 (a). | **Keep.** Whether you play again after a burn is **open** (Q2). |
| Triple / quad | 3 of a kind any time plus another card; 4 of a kind any time and burns | Must still obey the ordering against the top card. A triple or quad is a continuation; a quad burns. | **Open question** (Q2): does "any time" mean ignoring the ordering? |

### 2.7 Reserve cards (legacy "luggage") and endgame

- When the draw pile **and** the hand are empty, all 3 **face-up** cards move into the hand automatically (`PlayCards.takeUpLuggage`). **Keep** the rule; whether they go to the hand or are played straight from the table is a UI choice (Q7).
- When the face-up cards are gone too, the player **picks one face-down card blind** into their hand (`api:.../takeLuggage/TakeLuggage.ts`; the UI sends one card, `ui:src/gameComponents/molecules/MyLuggage/MyLuggage.tsx`). They then play it if it is legal, or end the turn and pick up the pile with that card. **Keep.** The server accepts several cards at once, but the UI never sends more than one; **change** that to exactly one.
- A player whose hand and table cards are all gone **finishes** and gets the next place (1st, 2nd, …) (`FinishTurn.playerWonRoutine`). **Keep.**
- The match ends when only **one** player is left. That player is the **loser** (last place) (`FinishTurn.gameFinishedRoutine`). **Keep.**

### 2.8 Players, settings and rule sets

| Setting | Legacy | Verdict |
| --- | --- | --- |
| Player count | 2–5, fixed when the room is created (`api:src/features/lobby/models/CreateLobbyRequest.ts`, `ui:.../PlayersSelect.tsx`). With 5 players, 45 cards are dealt and 7 stay in the draw pile. | **Keep** 2–5. The match starts when the room is full and everyone is ready. |
| Rule set | Server: `"classic"` only (`api:src/utils/Lobby.ts`). UI lists Classic, "Classic (any of same kind)", "More power cards (3, 7, 8)" and "Shithead", the last three disabled (`ui:src/components/molecules/GameRulesSelect/GameRulesSelect.tsx`). | **Change.** Stage 1 ships **one** rule set. Variants come later as options on one engine, not as copies of it. Which one is **open** (Q1). |
| More power cards | 3: the next player picks up the pile. 7: the next player must play 7 or lower. 8: the next player plays an 8 or skips. Text only (`MorePowerCardsRules.tsx`). | **Open question** (Q1). Not in Stage 1 unless chosen. |
| Private room | `isPrivate` hides a room from the public list (`ILobbyModel`). | Stage 1 rooms are join-by-code only, which is effectively private. Public listing: see section 4. |
| Game price | 0–10K coin buy-in (`api:src/utils/Lobby.ts` `gamePrices`) | **Drop for Stage 1.** See section 4 and Q9. |
| Turn timer | 30 s ring on the avatar, client-only. `onFinish` is never wired, so nothing happens when it runs out (`ui:src/gameComponents/atoms/TimedAvatar/TimedAvatar.tsx`). | **Change.** The server owns timeouts (Stage 2, `BackgroundService`). |
| Surrender | Ends the **whole match** for everyone. The quitter loses the stake; the others split it (`api:.../surrender/Surrender.ts`). | **Change.** **Open question** (Q8). |

### 2.9 Inconsistencies found (become test cases, not ports)

Each needs a decision and then an xUnit test that pins the chosen behaviour.

- **(a) A 10 blocks most follow-ups.** After a 10 burns the pile, the pile is empty but `submitQueue` still holds the 10. A follow-up single card (`[10, 7]`) hits the "two cards on an empty pile must be a pair" branch and is rejected. Only another 10, a triple or a quad is accepted. This contradicts the code's own comment that 10 is a continuation.
- **(b) The same happens with a 5 on an empty pile.** `[5, 9]` played onto an empty pile is rejected.
- **(c) A pair after a 5 is rejected.** The text says "2 same cards can be put on an empty table or after a 5", but `[5, 8, 8]` fails the play-count check.
- **(d) "Any time" triples and quads.** The text says 3 or 4 of a kind can be played any time. The code still requires the first card to be equal to or higher than the top card.
- **(e) Four of a kind only counts within one turn.** Two players each playing a pair of 7s do not burn the pile.
- **(f) Picking up is never forced.** A player may pick up the pile even when they could play.

## 3. Rebrand map

The old game's vocabulary, from the UI copy, socket event names and models, with a proposed Stack Attack term. Settled terms then move to `GLOSSARY.md` (section 3.1). Terms marked *proposed* need the owner's sign-off (Q10).

| Old term (where) | Meaning | Stack Attack term | Notes |
| --- | --- | --- | --- |
| Luggage, Luggage game (`manifest.json`, terms page, logo) | The product | **Stack Attack** | Logo and visual rebrand are done (#4, #6). |
| game (code, UI) | One play-through | **Match** | Already in the glossary. |
| lobby (`ILobbyModel`, `lobby *` events) | Pre-match gathering | **Room** | Already in the glossary. "Lobby" stays as the UI screen name. |
| `roomCode` / `roomId` (8 chars, `a-z0-9`) | Join code | **Room code** | Already in the glossary. A shorter, unambiguous alphabet is worth considering (no `0/o`, `1/l`). |
| seat, `seatId` 1–5 | Player position and turn order | **Seat** | *Proposed.* Keep the term. |
| `playDeck`, "table", pile | Cards played in the middle | **Stack** | *Proposed.* Fits the brand: you attack the stack. |
| `sourceDeck` | Cards still to draw | **Draw pile** | *Proposed.* |
| `deadCards`, "eliminated", "put aside" | Burned cards | **Burn** (verb), **burned cards** | *Proposed.* |
| luggage / `luggageCards` | The 6 table cards in front of a player | **Reserve** | *Proposed.* "Luggage" is the old brand, so it must go. |
| luggage face-up cards | Top 3 table cards | **Face-up cards** (part of the reserve) | *Proposed.* |
| luggage face-down cards | Bottom 3 table cards | **Blind cards** (part of the reserve) | *Proposed.* |
| "Take luggage" (`game take luggage`) | Pick a blind card into the hand | **Flip a blind card** | *Proposed.* |
| "Take home" (`ActionBar.tsx`) | Pick up the whole pile | **Pick up the stack** | *Proposed.* |
| "Finish turn" | End your turn | **End turn** | *Proposed.* |
| powercard | Card with a special effect | **Power card** | *Proposed.* Two words. |
| `submitQueue` | Cards played this turn | **Turn plays** (internal only) | Not shown in the UI. |
| "Surrender" | Quit the match | **Forfeit** | *Proposed.* Depends on Q8. |
| "looser", 1st–5th, `PlayerState` | Final placing | **Place**; last place is the **loser** | *Proposed.* Fix the "looser" spelling. A playful name for last place is an option (Q10). |
| game rules mode, `gameRules` | Variant | **Rule set** | *Proposed.* |
| game price, coins | Buy-in currency | (none yet) | Dropped for now (Q9). |
| wave (`lobby wave`), emoji (`game push emoji`) | Social reactions | **Wave**, **emoji** | Plain realtime messages (AGENTS.md). |

### 3.1 Proposed `GLOSSARY.md` rows

Add these once Q10 is answered; edit the wording to match the answers.

| Term | Meaning | Avoid |
| --- | --- | --- |
| **Seat** | A player's fixed position in a match, 1..N; turn order follows seats. | position, slot |
| **Stack** | The face-up pile in the middle that players play onto. | pile, table, play deck |
| **Draw pile** | Undealt cards players draw from to refill their hand to 3. | deck, source deck |
| **Hand** | Cards a player holds and can see. | |
| **Reserve** | A player's 6 cards on the table: 3 blind cards under 3 face-up cards. Played only after the hand and draw pile run out. | luggage |
| **Face-up cards** | The 3 visible reserve cards. | |
| **Blind cards** | The 3 face-down reserve cards; flipped one at a time without looking. | face-down luggage |
| **Power card** | A card with a special effect (Classic: 2, 5, 10). | powercard, special card |
| **Burn** | Remove the whole stack from the match (by a 10 or four of a kind). | destroy, eliminate |
| **Pick up** | Take the whole stack into your hand when you cannot or will not play. | take home |
| **Turn** | One player's sequence of plays, ended by an end-turn or a pick-up. | move |
| **Place** | Finishing position (1st, 2nd …); the last player left is the **loser**. | looser, player state |
| **Rule set** | A named set of rule options a room is created with (e.g. Classic). | game mode |

## 4. Ideas worth porting, by stage

Ideas only; each is rebuilt in the right service. Nothing here pulls a later stage forward.

| Idea | Legacy | Stage | Where in Stack Attack |
| --- | --- | --- | --- |
| Create a room with settings, join by code, lowest free seat, **ready up**, match starts automatically when everyone is ready | `api:src/features/lobby/actions/{createLobby,joinLobby,playerReady}/*` | **1** | `backend/game` room handling; the lobby turns into a match on the same socket |
| Leave a room before the match starts | `api:.../leaveLobby/*` | **1** | game service |
| Wave in the room, emoji during a match | `api:.../wave/WaveSocketController.ts`, `api:.../sendEmoji/*`, `ui:src/gameComponents/emojis/*` | **1** (nice to have) | `Game.Messages` records; no rules involved |
| Card drag/throw animation, hand fan, stacked spacing | `ui:src/gameEngine/Constants.ts`, `ui:src/gameEngine/hooks/useDynamicSprings.ts`, `ui:src/gameComponents/atoms/AnimatedCard/*` | **1** | `apps/web`, written fresh |
| Mobile: press and hold to peek at the reserve; opponent mini-reserve modal | `ui:src/gameComponents/molecules/{MyLuggage,MiniLuggageModal}/*` | **1** | `apps/web` |
| Rules page per rule set | `ui:src/components/templates/GameRulesTab/*` | **1** | `apps/web` copy only, describing the server's rules |
| Local settings: theme (light, dark blue, dark green), card sound | `ui:src/gameEngine/Settings.ts` | **1–2** | `apps/web` localStorage. Synced settings go to accounts in Stage 3. |
| Rejoin a running match | `api:.../getRunningGameId/*` | **2** | reconnect/resume |
| Server-side turn timer (legacy was a 30 s client ring) | `TimedAvatar.tsx` | **2** | game `BackgroundService` |
| Social login (Google, Facebook, local) | `api:src/core/auth/*` | **3** | Firebase Authentication. Facebook is **open** (Q11). |
| Profile: username, avatar | `api:src/database/models/user/IUserModel.ts`, `ui:.../AvatarInput/*` | **3** | `backend/accounts` |
| Friends: search, send/accept/decline request, remove | `api:src/features/friends/*` | **3** | `backend/accounts` (friends and invites) |
| Invite a friend to a room; notifications list | `api:.../inviteFriend/*`, `api:src/features/notifications/*` | **3** | accounts owns invites; game owns the room. Notification transport to be decided then. |
| Match history per player (date, place, player count, reward, room) | `api:src/database/models/gameLog/IGameLogModel.ts`, `ui:.../GamesHistoryTab/*` | **4** | `backend/progression` consumes `MatchFinished`; keep a name snapshot |
| Coins, buy-in stake, payouts by place (95 % of the stake split by place, 5 % house cut), surrender payout | `api:src/utils/Game.ts` `getReward` | **4+** | progression, if kept at all (Q9) |
| Daily login rewards (7-day streak 100…2000 coins, reset after 28 h) | `api:src/utils/Reward.ts` | **4+** | progression, if coins are kept (Q9) |
| Public room browser filtered by price and rule set | `api:.../publicLobbies/*`, `ui:.../PublicGames/*` | **4** | part of matchmaking |
| Terms of service page | `ui:src/components/pages/TermsOfServicePage/*` | **5** | needed for the Play Store; write fresh, never reuse the legal text |

## 5. What not to port

- **Mongo plus Redis coupling.** The room lived in Mongo (`api:src/database`), the running match in Redis through redis-om entities (`api:src/databaseRedis`), with state as CSV strings (`luggageCards`, `seatsDone`). Stack Attack keeps a match in memory in one actor with typed state, with Redis behind a store interface in Stage 2 (ADR 0005 §4). Postgres belongs to accounts and progression only.
- **Non-atomic saves and races.** Each socket action re-fetched the game and player from Redis and saved them with `Promise.all`, so two concurrent intents could interleave. The per-match actor (one inbox, one `Task`) removes this.
- **Rules outside the server.** `ui:src/gameEngine/engine/ClassicEngine.ts` was a full copy of the server engine, used for move validation, auto-complete and "luggage time". This breaks hard rule 1. The web app renders the legal moves the server sends.
- **Redux shape.** The `game`, `lobby`, `user` and `error` reducers (`ui:src/redux/*`) mirrored server internals (`submitQueue`, the luggage string). The web app holds the server's view of the match, not a rules model.
- **Coin transfers inside the game service.** `FinishTurn` and `Surrender` called `AddCoinsUseCase` and wrote history directly. In Stack Attack the game publishes `MatchFinished` and progression reacts (Stage 4).
- **Username as identity and Passport/JWT auth.** Identity is a guest ID (Stages 1–2), then the Firebase uid.
- **Stringly typed errors** (`"Please wait for your turn"`). Use typed rejection reasons in `Game.Messages`; the UI maps them to copy.
- **Singleton managers** (`PublicLobbiesManager`) and per-action use-case classes with I/O inside. Rules stay pure; I/O stays in `Game.Api`.
- **Unauthenticated admin endpoints** (`clearCache`, `clearLogs`, `test` router) and the deploy configs (CircleCI, Azure Static Web Apps, Vercel).
- **The biased shuffle** and **string card parsing** (section 2.1).

## 6. Open questions for the owner

Answer these in the issue thread, then run `/grill-with-docs` to settle them. That updates `GLOSSARY.md` (section 3.1) and writes an ADR for the rule set if the decision is significant. After that, `/to-spec` writes the Stage 1 rules engine issue.

- [ ] **Q1. Stage 1 rule set.** Classic (2, 5, 10) only? Or adopt standard Shithead (2 resets, 10 burns, swap phase) or "more power cards" (3, 7, 8)? Recommendation: Classic only for Stage 1, with variants later as options on one engine.
- [ ] **Q2. Continuations.** After a 5 or a 10, may the player play **any** card next (fixing bugs 2.9 a–b)? After a burn, does the same player play again on the empty stack? May a pair follow a 5 (2.9 c)? Must triples and quads obey the ordering (2.9 d)?
- [ ] **Q3. Swap phase.** May players swap hand cards with face-up cards before the first turn?
- [ ] **Q4. Start of match.** Is the first card of the draw pile turned onto the stack? Who starts: seat 1, a random seat, or the holder of the lowest card?
- [ ] **Q5. Four of a kind.** Does four of the same rank on top of the stack burn it even when played across turns by different players?
- [ ] **Q6. Forced play and passing.** Must a player play when they legally can, or may they pick up on purpose? May they pass on an empty stack?
- [ ] **Q7. Face-up cards.** Move all 3 into the hand at once (legacy), or play them straight from the table one turn at a time (Shithead)?
- [ ] **Q8. Forfeit.** With 3+ players, does a forfeit end the match for everyone (legacy) or remove only that player, who takes last place while the rest play on?
- [ ] **Q9. Economy.** Keep coins, buy-ins and daily rewards at all (Stage 4+)? This affects Play Store review and the tone of the game. Recommendation: no economy until progression; XP and ranks instead.
- [ ] **Q10. Vocabulary.** Approve or change the *proposed* terms in section 3: Stack, Draw pile, Reserve, Blind cards, Pick up, Burn, Forfeit, Rule set. Do you want a playful name for last place?
- [ ] **Q11. Sign-in providers.** Google and email/password only, or Facebook too (Stage 3)?
- [ ] **Q12. Player count.** Keep 2–5, or allow 6? One 52-card deck cannot deal 6 players (6 × 9 = 54), so 6+ would need a second deck or a smaller deal.
