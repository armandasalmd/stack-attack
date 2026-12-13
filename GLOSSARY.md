# Glossary

The shared language for Stack Attack. Use these terms in issues, code, tests and PRs; don't drift to the synonyms listed under _Avoid_. `/grill-with-docs` and `/domain-modeling` add terms as they get resolved.

The card game's own rules and vocabulary are not designed yet; they will be added here when the game design is settled.

| Term | Meaning | Avoid |
| --- | --- | --- |
| **Match** | One game from deal to result, played by two or more players. Owned and run by the game service. | game (ambiguous with the product), round |
| **Room** | The lobby a match is created in; players join it before the match starts. | lobby (that's the UI screen), session |
| **Room code** | Short human-shareable code (and link) used to join a room. | invite id |
| **Guest** | A player identified only by a guest ID stored in the browser; no account. Stage 1–2. | anonymous user |
| **Guest ID** | Random ID generated and stored client-side that identifies a guest across reloads. | user id (reserved for accounts) |
| **Intent** | A message from a client asking to do something (e.g. play a card). The server validates it against the rules and may reject it. | move, action (when meaning the client's request) |
| **Legal moves** | The set of intents the server says the current player may send right now. The frontend only offers these. | valid actions |
| **Match state** | The authoritative state of a match, held by the game service. Clients receive views of it. | game state on the client |
| **Contract** | A boundary type written as a C# record (REST DTO or WebSocket message) from which OpenAPI and TS types are generated. | shared types, DTO library |
| **Stage** | One of the delivery stages 0–5 in `AGENTS.md`. Issues carry a `stage-N` label. | phase, milestone |
