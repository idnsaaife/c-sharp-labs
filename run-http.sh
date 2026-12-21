#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"

docker compose up -d --wait database
dotnet build SkipMaster.HistoryService -v:q
dotnet build SkipMaster.TeacherService -v:q

pids=()
cleanup() {
    for pid in "${pids[@]}"; do
        kill "$pid" 2>/dev/null || true
    done
    wait
}
trap cleanup EXIT
trap 'exit 130' INT TERM

export Logging__LogLevel__Default=Warning
export HistoryService__BaseUrl=http://127.0.0.1:5100
export Teacher__RuleSecret=local-skipmaster
dotnet SkipMaster.HistoryService/bin/Debug/net10.0/SkipMaster.HistoryService.dll --urls "$HistoryService__BaseUrl" &
pids+=("$!")
port=5100
for subject in Calculus LinearAlgebra DiscreteMath Programming Physics English; do
    port=$((port + 1))
    Teacher__Subject="$subject" dotnet SkipMaster.TeacherService/bin/Debug/net10.0/SkipMaster.TeacherService.dll --urls "http://127.0.0.1:$port" &
    pids+=("$!")
done

for i in "${!pids[@]}"; do
    port=$((5100 + i))
    for attempt in {1..100}; do
        kill -0 "${pids[i]}" 2>/dev/null || exit 1
        if curl -fs --max-time 1 "http://127.0.0.1:$port/health" >/dev/null; then
            break
        fi
        if [ "$attempt" -eq 100 ]; then
            echo "Service unavailable on port $port" >&2
            exit 1
        fi
        sleep 0.2
    done
done
echo "HTTP services ready on ports 5100–5106."
wait
