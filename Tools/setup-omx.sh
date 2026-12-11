#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd -- "$(dirname -- "$0")/.." && pwd)"
export PATH="$HOME/.local/bin:$PATH"
cd "$project_dir"

for executable in node npm git codex; do
  if ! command -v "$executable" >/dev/null; then
    printf 'Install %s before setting up OMX.\n' "$executable" >&2
    exit 1
  fi
done
if ! node -e 'process.exit(Number(process.versions.node.split(".")[0]) >= 20 ? 0 : 1)'; then
  printf 'OMX requires Node.js 20 or later.\n' >&2
  exit 1
fi
test -f AGENTS.md
git rev-parse --show-toplevel >/dev/null
codex --version

omx_version='0.22.62'
npm install --global --prefix "$HOME/.local" "oh-my-codex@$omx_version"
"$HOME/.local/bin/omx" setup --scope project --merge-agents
"$HOME/.local/bin/omx" doctor
