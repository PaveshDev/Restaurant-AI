#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
worker=ai-services/restaurant-ai-agents
[[ -f .env && -f frontend/.env && -x "$worker/.venv/bin/python" ]] || {
  echo "Follow docs/development/local-messaging.md before starting." >&2
  exit 1
}
pids=()
cleanup() {
  for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
}
trap cleanup EXIT
trap 'exit 130' INT TERM
(cd "$worker" && exec .venv/bin/python -m uvicorn main:app --host 127.0.0.1 --port 8000 --no-access-log) >/dev/null 2>&1 &
pids+=("$!")
(cd backend/src/RestaurantAI.API && exec dotnet run --launch-profile http --urls http://localhost:5000) >/dev/null 2>&1 &
pids+=("$!")
(cd frontend && exec node node_modules/vite/bin/vite.js --strictPort --port 5173) >/dev/null 2>&1 &
pids+=("$!")
echo 'Starting frontend 5173, API 5000, AI 8000. Press Ctrl+C to stop.'
while sleep 2; do
  for pid in "${pids[@]}"; do
    kill -0 "$pid" 2>/dev/null || { echo "A service stopped. Check settings and ports." >&2; exit 1; }
  done
done
