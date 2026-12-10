#!/bin/bash
# Fake gimx for tests. Behaviour from $FAKE_MODE: crash-once (first run crashes), always-crash, run
state=/tmp/fake_gimx_runs; n=$(( $(cat $state 2>/dev/null || echo 0) + 1 )); echo $n > $state
trap 'echo "Exiting"; exit 0' INT
echo "global option --status"
echo "0 12.000001"
echo "0 12.004001, wheel (-1234), gas (200)"
echo "< CONSTANT, level: -5000"
echo "adjust your wheel range to 599 degrees"
if [ "$FAKE_MODE" = "always-crash" ]; then echo "can't open serial port COM3" >&2; exit 254; fi
if [ "$FAKE_MODE" = "crash-once" ] && [ $n -eq 1 ]; then
  sleep 0.3; echo "[2026-12-10 17:13:15] gimx: connection lost: read error on the adapter serial port" >&2; exit 255
fi
while true; do sleep 0.1; done
