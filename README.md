# Stack Attack

A multiplayer card game for the browser and phone. Create a room, share the code with a friend and play in real time. The game server (Go, WebSockets) owns the rules and the match state; the React web app renders it; .NET services will add accounts, progression and leaderboards. It is also a deliberate backend-engineering showcase: contract-first APIs, realtime concurrency, messaging and observability, built with a visible AI-assisted workflow.

Status: Stage 0 (foundations). Nothing playable yet.

- Architecture, rules and workflow for humans and agents: [`AGENTS.md`](AGENTS.md) (also read by Claude Code via [`CLAUDE.md`](CLAUDE.md))
- Decisions: [`docs/adr/`](docs/adr/)
- Domain language: [`GLOSSARY.md`](GLOSSARY.md)
