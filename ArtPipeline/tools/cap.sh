#!/bin/bash
# usage: cap.sh "<cmd lines>" outname [timeout_s]  -> requests capture from open editor, copies to previews/cap_<outname>.png
cd /c/Users/zod/Downloads/new-game/AnimalHomesArt
rm -f capture.png; printf "$1\n" > capture_request.txt
cscript //nologo tools/focus.vbs >/dev/null 2>&1
for i in $(seq 1 ${3:-240}); do [ -f capture.png ] && sleep 2 && cp capture.png previews/cap_$2.png && echo ok $2 && exit 0; sleep 1; done; echo TIMEOUT $2
