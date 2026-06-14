#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUTPUT_PATH="${1:-"$ROOT_DIR/openapi/danger-monitor.openapi.json"}"
PORT="${OPENAPI_PORT:-5127}"
BASE_URL="http://127.0.0.1:${PORT}"
PUBLIC_URL="${OPENAPI_PUBLIC_URL:-http://localhost:8080}"
TMP_DB="$(mktemp -t danger-monitor-openapi.XXXXXX.db)"
LOG_FILE="$(mktemp -t danger-monitor-openapi.XXXXXX.log)"

cleanup() {
  if [[ -n "${APP_PID:-}" ]] && kill -0 "$APP_PID" 2>/dev/null; then
    kill "$APP_PID" 2>/dev/null || true
    wait "$APP_PID" 2>/dev/null || true
  fi

  rm -f "$TMP_DB" "$LOG_FILE"
}
trap cleanup EXIT

mkdir -p "$(dirname "$OUTPUT_PATH")"
dotnet build "$ROOT_DIR/DangerMonitor.Api/DangerMonitor.Api.csproj" >/dev/null

ASPNETCORE_ENVIRONMENT=Production \
ASPNETCORE_URLS="$BASE_URL" \
Database__ConnectionString="Data Source=${TMP_DB}" \
Telegram__ApiId=0 \
Telegram__ApiHash= \
Llm__Enabled=false \
dotnet run --no-build --no-launch-profile --project "$ROOT_DIR/DangerMonitor.Api/DangerMonitor.Api.csproj" >"$LOG_FILE" 2>&1 &
APP_PID=$!

for _ in {1..60}; do
  if curl --fail --silent "$BASE_URL/openapi/v1.json" --output "$OUTPUT_PATH"; then
    node - "$OUTPUT_PATH" "$PUBLIC_URL" <<'NODE'
const fs = require('node:fs');
const [path, publicUrl] = process.argv.slice(2);
const document = JSON.parse(fs.readFileSync(path, 'utf8'));
document.servers = [{ url: publicUrl.endsWith('/') ? publicUrl : `${publicUrl}/` }];
fs.writeFileSync(path, `${JSON.stringify(document, null, 2)}\n`);
NODE
    printf 'Wrote %s\n' "$OUTPUT_PATH"
    exit 0
  fi

  if ! kill -0 "$APP_PID" 2>/dev/null; then
    cat "$LOG_FILE" >&2
    exit 1
  fi

  sleep 1
done

cat "$LOG_FILE" >&2
printf 'Timed out waiting for %s/openapi/v1.json\n' "$BASE_URL" >&2
exit 1
