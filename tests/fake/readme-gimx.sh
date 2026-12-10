#!/bin/bash
# Fake gimx for the README screenshot: wheel base 540°, the game asks for 900°, wheel turned 90° to the right.
# 90° of 540° = 1/3 of the half range -> wheel value 8192 / 3 = 2731 (G27: -8192..8191)
trap 'echo "Exiting"; exit 0' INT
echo "global option --status"
echo "steering scaling enabled for controller 1: wheel base range is 540 degrees"
echo "Haptic core has sink os for joystick 0 (Simucube 3 Pro)"
sleep 0.3
echo "steering scaled for a 900 degrees range requested by the game (wheel base: 540 degrees)"
echo "the game requests more than your wheel base: steering stretched so that full lock is reached (540 -> 900 degrees)"
i=0
while true; do
  echo "0 $i.000000, wheel (2731), gas (178), brake (0)"
  echo "< CONSTANT, level: -9000"
  i=$((i+1)); sleep 0.05
done
