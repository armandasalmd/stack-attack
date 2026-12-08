#!/usr/bin/env bash
# Install / verify the toolchain Stack Attack needs.
#
# Used as the setup script of the Claude Code on the web environment (see
# "Cloud sessions" in AGENTS.md), and fine to run on any fresh Ubuntu/Debian box.
#
# - Idempotent: tools already present are left alone, so re-running is cheap.
# - Always exits 0: a flaky download must not stop a cloud session from
#   starting. Read the summary at the end to see what is missing.
# - No secrets: never put tokens in here. In cloud sessions the GitHub proxy
#   authenticates `gh` for you.
#
# Stories that add toolchains (Go version pin, .NET SDK, Node + pnpm, TypeSpec)
# extend the "Toolchains added by later stories" section below.

set -uo pipefail

# Where to put binaries we install ourselves. Root (cloud) -> /usr/local/bin,
# otherwise ~/.local/bin.
if [ "$(id -u)" -eq 0 ]; then
  BIN_DIR=/usr/local/bin
  SUDO=""
else
  BIN_DIR="$HOME/.local/bin"
  SUDO="$(command -v sudo || true)"
fi
mkdir -p "$BIN_DIR"
export PATH="$BIN_DIR:$PATH"

TASK_VERSION="${TASK_VERSION:-v3.55.0}"

log()  { printf '\033[1;34m[setup]\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m[setup] WARN:\033[0m %s\n' "$*" >&2; }
have() { command -v "$1" >/dev/null 2>&1; }

# --- gh (GitHub CLI) -------------------------------------------------------
# Pre-installed in Claude Code cloud sessions. Fall back to apt elsewhere.
install_gh() {
  if have gh; then log "gh already installed: $(gh --version | head -n1)"; return; fi
  log "installing gh via apt"
  { $SUDO apt-get update -qq && $SUDO apt-get install -y -qq gh; } || warn "could not install gh"
}

# --- task (Taskfile runner, https://taskfile.dev) --------------------------
# Built with `go install` because it only needs the Go module proxy, which the
# cloud environment's default "package managers" allowlist reaches. GitHub
# release downloads are not always allowed there. npm is the fallback.
install_task() {
  if have task; then log "task already installed: $(task --version)"; return; fi
  if have go; then
    log "installing task $TASK_VERSION with go install (about a minute)"
    if GOBIN="$BIN_DIR" go install "github.com/go-task/task/v3/cmd/task@$TASK_VERSION"; then return; fi
    warn "go install of task failed, trying npm"
  fi
  if have npm; then
    npm install -g --silent "@go-task/cli@${TASK_VERSION#v}" || warn "npm install of task failed"
  else
    warn "neither go nor npm is available, cannot install task"
  fi
}

install_gh
install_task

# --- Toolchains ---------------------------------------------------------------
# Go: pre-installed in cloud sessions; version is pinned by services/game/go.mod.
# Node + pnpm: enable via corepack when pnpm is missing.
install_pnpm() {
  if have pnpm; then log "pnpm already installed: $(pnpm --version)"; return; fi
  if have corepack; then
    corepack enable && return
    warn "corepack enable failed"
  fi
  have npm && npm install -g --silent pnpm || warn "could not install pnpm"
}

# .NET 10 SDK (current LTS) from the distro feed; the dotnet.microsoft.com
# installer is not reachable from the cloud environment's network allowlist.
install_dotnet() {
  if have dotnet; then log "dotnet already installed: $(dotnet --version)"; return; fi
  log "installing .NET SDK 10 via apt"
  { $SUDO apt-get update -qq && $SUDO apt-get install -y -qq dotnet-sdk-10.0; } || warn "could not install dotnet-sdk-10.0"
}

install_pnpm
install_dotnet

# TypeSpec compiler, Spectral and the TS generators come from contracts/typespec/package.json;
# the Go generators (oapi-codegen, go-jsonschema, oasdiff) are `go tool` entries in services/game/go.mod.
install_contracts_deps() {
  if have pnpm && [ -f contracts/typespec/package.json ]; then
    log "installing contracts toolchain (pnpm)"
    (cd contracts/typespec && pnpm install --frozen-lockfile) || warn "pnpm install in contracts/typespec failed"
  fi
}
install_contracts_deps

# --- Summary ---------------------------------------------------------------
missing=0
for tool in git gh task go dotnet node pnpm; do
  if have "$tool"; then
    log "ok: $tool -> $(command -v "$tool")"
  else
    warn "missing: $tool"
    missing=1
  fi
done
if [ "$missing" -eq 0 ]; then log "toolchain ready"; else warn "some tools are missing (see above)"; fi
exit 0
