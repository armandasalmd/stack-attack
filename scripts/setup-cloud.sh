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
# Stories that add toolchains extend the "Toolchains" section below.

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
# Installed from npm (@go-task/cli) because the cloud environment's default
# "package managers" allowlist reaches npm, while GitHub release downloads are
# not always allowed there.
install_task() {
  if have task; then log "task already installed: $(task --version)"; return; fi
  if have npm; then
    npm install -g --silent "@go-task/cli@${TASK_VERSION#v}" || warn "npm install of task failed"
  else
    warn "npm is not available, cannot install task"
  fi
}

install_gh
install_task

# --- Toolchains ---------------------------------------------------------------
# Node + pnpm: enable via corepack when pnpm is missing.
install_pnpm() {
  if have pnpm; then log "pnpm already installed: $(pnpm --version)"; return; fi
  if have corepack; then
    corepack enable && return
    warn "corepack enable failed"
  fi
  have npm && npm install -g --silent pnpm || warn "could not install pnpm"
}

# --- .NET SDK ------------------------------------------------------------------
# The services target net11.0 (backend/Directory.Build.props), so an 11.x SDK is required.
# - apt first: works wherever a feed carries dotnet-sdk-11.0 (Ubuntu's own feed and
#   packages.microsoft.com don't for Ubuntu 24.04 yet).
# - Fallback: copy the SDK out of Microsoft's official SDK container image. The cloud
#   environment allows mcr.microsoft.com but not builds.dotnet.microsoft.com, so the
#   dotnet-install script can't be used there.
DOTNET_CHANNEL="${DOTNET_CHANNEL:-11.0}"
DOTNET_IMAGE="mcr.microsoft.com/dotnet/sdk:${DOTNET_CHANNEL}"
if [ "$(id -u)" -eq 0 ]; then DOTNET_DIR=/usr/share/dotnet; else DOTNET_DIR="$HOME/.dotnet"; fi

have_dotnet_sdk() {
  # `dotnet --list-sdks` prints lines like "11.0.101 [/usr/share/dotnet/sdk]".
  have dotnet && dotnet --list-sdks 2>/dev/null | grep -q "^${DOTNET_CHANNEL}\\."
}

install_dotnet_apt() {
  { $SUDO apt-get update -qq && $SUDO apt-get install -y -qq "dotnet-sdk-${DOTNET_CHANNEL}"; } >/dev/null 2>&1
}

# Starts the Docker daemon if the CLI is there but no daemon answers (cloud sessions ship
# dockerd without starting it). The daemon is left running so `task up` works afterwards.
ensure_docker() {
  have docker || return 1
  docker info >/dev/null 2>&1 && return 0
  have dockerd && [ "$(id -u)" -eq 0 ] || return 1
  log "starting the Docker daemon"
  nohup dockerd >/var/log/dockerd.log 2>&1 &
  for _ in $(seq 1 30); do
    docker info >/dev/null 2>&1 && return 0
    sleep 1
  done
  return 1
}

install_dotnet_from_image() {
  ensure_docker || { warn "no working Docker, cannot copy the SDK from ${DOTNET_IMAGE}"; return 1; }
  log "copying the .NET SDK from ${DOTNET_IMAGE} into ${DOTNET_DIR}"
  docker pull -q "$DOTNET_IMAGE" >/dev/null || return 1
  local id
  id="$(docker create "$DOTNET_IMAGE")" || return 1
  mkdir -p "$DOTNET_DIR"
  # "/." copies the folder's contents, merging into any SDKs already in DOTNET_DIR.
  docker cp "$id:/usr/share/dotnet/." "$DOTNET_DIR/"
  local copied=$?
  docker rm "$id" >/dev/null
  [ "$copied" -eq 0 ] || return 1
  ln -sf "$DOTNET_DIR/dotnet" "$BIN_DIR/dotnet"
}

install_dotnet() {
  if have_dotnet_sdk; then log "dotnet SDK ${DOTNET_CHANNEL} already installed: $(dotnet --version)"; return; fi
  log "installing .NET SDK ${DOTNET_CHANNEL} via apt"
  install_dotnet_apt && have_dotnet_sdk && return
  log "apt has no .NET SDK ${DOTNET_CHANNEL}, falling back to the official SDK image"
  install_dotnet_from_image && have_dotnet_sdk && { log "dotnet installed: $(dotnet --version)"; return; }
  warn "could not install .NET SDK ${DOTNET_CHANNEL}"
}

# --- .NET local tools (Tapper, for `task gen`) --------------------------------
# Pinned in backend/.config/dotnet-tools.json. Needs the repo checked out, so it is skipped when
# the script runs before the clone (it is cheap to re-run later).
restore_dotnet_tools() {
  have_dotnet_sdk || { warn "no .NET SDK, skipping dotnet tool restore"; return; }
  local root
  root="$(git rev-parse --show-toplevel 2>/dev/null || pwd)"
  if [ ! -f "$root/backend/.config/dotnet-tools.json" ]; then
    warn "backend/.config/dotnet-tools.json not found from $(pwd); run 'dotnet tool restore' in backend/ later"
    return
  fi
  log "restoring .NET local tools (Tapper)"
  (cd "$root/backend" && dotnet tool restore >/dev/null) || warn "dotnet tool restore failed"
}

install_pnpm
install_dotnet
restore_dotnet_tools

# --- Summary ---------------------------------------------------------------
missing=0
for tool in git gh task dotnet node pnpm; do
  if have "$tool"; then
    log "ok: $tool -> $(command -v "$tool")"
  else
    warn "missing: $tool"
    missing=1
  fi
done
if [ "$missing" -eq 0 ]; then log "toolchain ready"; else warn "some tools are missing (see above)"; fi
exit 0
