#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
source "${JELAJAH_ENV_FILE:-.env}"
export JELAJAH_API_BASE="http://127.0.0.1:${JELAJAH_API_PORT:-5090}"
exec npm --prefix frontend run dev -- --hostname 127.0.0.1 --port "${JELAJAH_WEB_PORT:-3000}"
