#!/bin/bash
# Fake gimx for UI screenshots: streams status and force feedback like the real one
trap 'echo "Exiting"; exit 0' INT
echo "global option --status"
echo "steering scaling enabled for controller 1: wheel base range is 900 degrees"
echo "Haptic core has sink os for joystick 0 (Simucube 3 Pro)"
echo "Press the PS button to activate the controller."
sleep 0.5
echo "steering scaled for a 599 degrees range requested by the game (wheel base: 900 degrees)"
i=0
while true; do
  w=$(( 4000 + (i % 40) * 100 )); g=$(( (i * 7) % 256 )); f=$(( (40 - i % 80) * 300 ))
  echo "0 $i.000000, wheel ($w), gas ($g), brake (40), select (255), start (255), cross (255), r1 (255)"
  echo "< CONSTANT, level: $f"
  i=$((i+1)); sleep 0.05
done
