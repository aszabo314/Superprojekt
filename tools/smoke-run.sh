#!/bin/sh
# Starts the built server on :8002, runs tools/smoke.js with the given
# arguments, stops the server. Build first: dotnet build src/Superserver
cd "$(dirname "$0")/.." || exit 2
LOG="${TMPDIR:-/tmp}/lightdemo-server.log"
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --no-launch-profile \
    --project src/Superserver --urls http://localhost:8002 > "$LOG" 2>&1 &
SERVER_PID=$!
i=0
until grep -q "Now listening" "$LOG" 2>/dev/null; do
    i=$((i + 1))
    if [ "$i" -gt 60 ]; then echo "server did not start, see $LOG"; kill "$SERVER_PID" 2>/dev/null; exit 2; fi
    sleep 1
done
node tools/smoke.js http://localhost:8002 "$@"
CODE=$?
pkill -P "$SERVER_PID" 2>/dev/null
kill "$SERVER_PID" 2>/dev/null
exit $CODE
