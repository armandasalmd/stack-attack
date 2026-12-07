---
name: explore-legacy
description: "Read the old Luggage game code (luggage-game, luggage-game-api) for ideas. Strictly read-only. Use when asked what the old game did, or to port an idea."
---

The old Luggage game is **read-only reference**. Stack Attack is built from scratch; we pick ideas from the old code, we never copy it wholesale. Game rules live only in Go (`services/game`), so never port rule logic into the frontend or .NET.

## Where the code is

| Repo | What it is | Local session | Cloud session |
| --- | --- | --- | --- |
| `luggage-game` | Old React UI | Sibling folder `../luggage-game` (allowed by `.claude/settings.json`, edits denied) | Attached as an extra repo; look in its checkout folder next to this repo (try `ls ..`) |
| `luggage-game-api` | Old API | Sibling folder `../luggage-game-api` (allowed by `.claude/settings.json`, edits denied) | Attached as an extra repo, same as above |

If the folder is missing, say so and ask the user. Don't clone it into this repo and don't search other folders. In a cloud session where the repo is not on disk, read it with `gh api repos/armandasalmd/<repo>/contents/<path>`.

## How to explore

1. Start from the top: `README`, `package.json` (or the API's project file), then the folder tree.
2. Find the part the question is about (cards, turn flow, scoring, lobby, UI components) and read only that.
3. Summarize, don't paste. For each finding give: file path, what it does, what to keep, what to drop, and how it maps to Stack Attack (`apps/web`, `services/game`, `contracts/`).
4. Flag anything that is a rule: it belongs in Go and needs a Go test, not a copy of the old logic.

## Hard rules

- **Never write, edit, delete, move or `git commit/push` in the legacy repos.** Edits are denied by settings locally; in cloud sessions it is a rule you follow.
- No `Bash` workarounds (`sed -i`, redirects, `git` writes) against those folders.
- Port ideas into the new repo in a normal PR, written fresh in idiomatic code for the target language.
- Write findings to `docs/legacy-notes.md` **only when the user asks**.
