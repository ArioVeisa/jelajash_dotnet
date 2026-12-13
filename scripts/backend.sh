#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
: "${JELAJAH_ENV_FILE:=.env}"
set -a
source "$JELAJAH_ENV_FILE"
set +a
: "${JELAJAH_DB_PASSWORD:?Generate a local database password first}"
export ConnectionStrings__Jelajah="Host=127.0.0.1;Port=${JELAJAH_DB_PORT:-55432};Database=jelajah;Username=jelajah;Password=$JELAJAH_DB_PASSWORD"
export Demo__Seed=true
export Demo__AdminPassword="${JELAJAH_ADMIN_PASSWORD:-}"
export Demo__WebhookSecret="${JELAJAH_WEBHOOK_SECRET:-}"
export Jelajah__PublicUrl="${JELAJAH_PUBLIC_URL:-http://127.0.0.1:${JELAJAH_WEB_PORT:-3000}}"
if [ -n "${JELAJAH_SMTP_HOST:-}" ]; then
  export Smtp__Host="$JELAJAH_SMTP_HOST"
  export Smtp__Port="${JELAJAH_SMTP_PORT:-1025}"
  export Smtp__Tls="${JELAJAH_SMTP_TLS:-false}"
fi
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS="http://127.0.0.1:${JELAJAH_API_PORT:-5090}"
cd backend
exec dotnet run --project src/Jelajah.Api -- "$@"
