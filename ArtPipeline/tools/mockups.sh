#!/bin/sh
# Mockups = the real game page (same code, same asset files), frozen, captured at 1080x1920.
OUT="C:/Users/zod/Downloads/new-game/monster-tower-art/mockups"; mkdir -p "$OUT"
EDGE="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
shot() { # name query
  "$EDGE" --headless=new --disable-gpu --hide-scrollbars --mute-audio --window-size=360,640 --force-device-scale-factor=3 \
    --virtual-time-budget=9000 --screenshot="$OUT/$1.png" "http://127.0.0.1:8765/?$2" >/dev/null 2>&1
  echo "$1"
}
for th in ${THEMES:-meadow candy sunset}; do shot "mockup_${th}" "mock&theme=$th&lv=9&aim=6"; done
