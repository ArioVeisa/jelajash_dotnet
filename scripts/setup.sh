#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ ! -e .env ]]; then
  umask 077
  set -o noclobber
  printf 'JELAJAH_DB_PORT=55432\nJELAJAH_DB_PASSWORD=%s\nJELAJAH_ADMIN_PASSWORD=%s\nJELAJAH_WEBHOOK_SECRET=%s\nJELAJAH_API_PORT=5090\nJELAJAH_WEB_PORT=3000\n' \
    "$(openssl rand -hex 24)" "$(openssl rand -hex 14)" "$(openssl rand -hex 32)" > .env
  set +o noclobber
fi
docker compose up -d --wait postgres
npm --prefix frontend ci --no-audit --no-fund
