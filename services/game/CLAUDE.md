# services/game: Go conventions (being replaced)

> **The game service is moving to .NET** (ADR 0005). The Go skeleton below is deleted by the "Rewrite game service from Go to .NET" issue, which also replaces this file with .NET conventions (actor-per-match with `Channel<T>`, pure rules library, xUnit). Do not add new Go code.

Root rules live in `../../AGENTS.md`. This file adds Go-specific conventions.

- **Game rules live only here.** Never duplicate them in the web app or .NET.
- Layout: `cmd/game/` is `main` only; everything else is under `internal/` (config, server, later rooms/match/rules).
- Stdlib first: `net/http` with Go 1.22+ method routing (`"GET /healthz"`), `log/slog` for logging. Add a dependency only with a reason (WebSockets in Stage 1 will need one; record it).
- Config comes from environment variables (`GAME_*`) in `internal/config`; see `/.env.example`.
- Tests: table-driven, standard `testing`, `httptest` for handlers. Run `go test ./...`. Rules code gets thorough unit tests (Stage 1).
- Format and lint: `gofmt` and `go vet` must be clean (`task lint`).
- Errors: return them, wrap with `%w`, log once at the edge. No panics for control flow.
- Concurrency (Stage 1): one goroutine owns each match's state and receives intents over a channel; avoid shared mutable state behind mutexes where a channel is clearer. Explain non-obvious goroutine/channel code in comments, the owner is new to Go.
- Dockerfile builds a static binary into distroless; keep it that way.
