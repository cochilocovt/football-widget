#!/bin/bash
# Renders the built app to images, to check it without clicking around.
set -euo pipefail
cd "$(dirname "$0")"
BIN="build/Football Widget.app/Contents/MacOS/FootballWidget"
export FW_FOLLOW="363|Chelsea,83|Barcelona"
"$BIN" --snapshot build/out/default.png 340 560
"$BIN" --snapshot build/out/wide.png 640 480
"$BIN" --snapshot build/out/teams.png 340 560 teams
ls -l build/out
