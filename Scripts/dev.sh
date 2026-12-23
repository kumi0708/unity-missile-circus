#!/usr/bin/env bash
# Client for the resident editor (Editor/DevServer.cs).  usage: dev.sh start | dev.sh op [arg] [timeoutSec]
cd "$(dirname "$0")/.."; D=Library/MCDev; mkdir -p $D
if [ "$1" = start ]; then
  nohup "${UNITY_EDITOR:-/c/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Unity.exe}" -batchmode -projectPath "$(pwd -W)" -buildTarget Win64 -force-d3d12 -mcDevServer -logFile "$(pwd -W)/$D/editor.log" >/dev/null 2>&1 &
  exit 0
fi
ID=$(date +%s%N); A=${2//\\/\\\\}; A=${A//\"/\\\"}
printf '{"id":"%s","op":"%s","arg":"%s"}' "$ID" "$1" "$A" > $D/$ID.t && mv $D/$ID.t $D/$ID.cmd
for ((i=0;i<${3:-50}*4;i++)); do [ -f $D/$ID.res ] && { cat $D/$ID.res; exit; }; sleep .25; done; echo "TIMEOUT (still running) $ID"; exit 1
