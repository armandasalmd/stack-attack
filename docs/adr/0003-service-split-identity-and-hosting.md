# 3. Split backend into game, accounts and progression; Firebase identity; free-tier hosting

- **Status**: Accepted
- **Date**: 2026-12-07

## Context

Stack Attack is a product and also a vehicle for practising realtime work and modern .NET. It is a pet project, so cost matters, and we do not want to build or operate an identity system.

## Decision

- **Three backend services**: `services/game` (.NET: rooms, lobbies, matches, all game rules; see ADR 0005), `services/accounts` (.NET: profiles, later friends and invites, keyed by Firebase uid) and `services/progression` (.NET: stats, XP, ranks, history, leaderboards). Social stays inside accounts until it needs splitting.
- **Identity is external**: Firebase Authentication issues and manages tokens (anonymous guests, Google, email). The game and accounts services verify the JWTs locally; there is no identity service of our own (Stage 3).
- **Each fact has one owner.** Other services store only the Firebase uid, with no cross-service foreign keys, and fetch names and avatars through a batch lookup or events.
- **Free tiers, plain containers**: ASP.NET Core minimal APIs (not Azure Functions), each service in its own Docker image, so `docker compose` runs what is deployed. Host on a scale-to-zero container service or one small VM with a free-tier Postgres. Deployment itself is Stage 2.

## Alternatives considered

- **Own identity service / ASP.NET Identity**: more to build, secure and operate, for no product gain.
- **One backend for everything**: simpler, but mixes realtime and CRUD concerns and removes independent deployment.
- **Separate lobby/rooms service**: a lobby turns into a match on the same socket, so it lives in the game service.
- **Azure Functions**: do not match the compose-first, scale-to-zero-container approach.

## Consequences

- Services evolve and deploy independently and share only contract records and generated artefacts.
- Cross-service reads need a batch lookup or events, not joins.
- We depend on Firebase for sign-in.
- Details live in `AGENTS.md` (Target architecture, Cost and hosting).
