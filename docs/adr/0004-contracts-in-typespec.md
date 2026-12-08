# 0004. Contracts in TypeSpec, emitted as OpenAPI + JSON Schema over HTTP/WebSocket, docs via Scalar

Date: 2026-12-08
Status: Accepted

## Context

Services share contracts, not code (AGENTS.md hard rules 2 and 3). The team is new to Go and rusty on .NET, so the stack should stay approachable: readable JSON on the wire, one contract language, standard tooling.

## Decision

- Contracts are written in **TypeSpec** in `contracts/typespec/` and compiled (`tsp compile --warn-as-error`) to:
  - **OpenAPI 3.1** in `contracts/openapi/` (one file per service: `Game`, `Accounts`) for HTTP;
  - **JSON Schema** in `contracts/schemas/` for WebSocket messages (a `type` discriminator on every message).
- **No Protobuf, Buf or gRPC.**
- Generated output is committed so reviewers see the real contract diff. `task gen` regenerates everything; `task gen:check` (CI) fails if any of it is stale.
- Codegen, all pinned and reproducible:
  - Go: `oapi-codegen` (models + `net/http` ServeMux server interface) and `go-jsonschema` (message structs), run with `go tool` (entries in `services/game/go.mod`) into `services/game/internal/api` and `internal/realtime`.
  - TS: `openapi-typescript` and `json-schema-to-typescript` (pnpm devDependencies in `contracts/typespec`) into `apps/web/src/gen`.
  - Generated code lives **inside each consumer**, not a root `gen/` folder, because each Docker build context is its own folder and could not see a shared one.
- **Docs with Scalar**:
  - Game (Go): the OpenAPI file is embedded (`internal/docs/openapi.yaml`, copied by `task gen`) and served at `/openapi.yaml`, with a Scalar page at `/docs` using Scalar's standalone CDN script (no extra Go dependency).
  - Accounts (.NET): we serve the TypeSpec-generated spec directly in Scalar (`/scalar`) instead of generating a second spec from code with `Microsoft.AspNetCore.OpenApi`. The docs therefore cannot drift from the contract; CI diffs the served copy against `contracts/openapi`. The tradeoff: the handlers are not checked against the spec by the compiler. Add contract tests when real endpoints arrive.
- **Checks**: Spectral lints the OpenAPI (`contracts/.spectral.yaml`); `oasdiff breaking` compares against `main`; per-project path-filtered workflows run build and tests.
- If TypeSpec's JSON Schema emitter becomes awkward for richer WebSocket messages, fall back to hand-written JSON Schema in `contracts/schemas/` and amend this ADR.

## Consequences

- One contract language and readable JSON on the wire; the learning curve stays small.
- We give up binary efficiency and gRPC streaming. WebSockets cover realtime needs.
- `go-jsonschema` does not emit a Go type for the `ServerMessage` union; the server decodes the `type` field itself and then picks the struct. TS gets a proper union.
- Breaking-change checking covers HTTP only; WebSocket schemas rely on versioned message types for now.
