#!/usr/bin/env bash
# Records a real playthrough in Play mode (no sound) and encodes docs/walkthrough.mp4 and docs/walkthrough.gif.
# Opens the Unity editor with a window (batch mode renders no frames) and closes it when done.
# Needs Unity 6000.6.12f1 (UNITY env var to override), ffmpeg, and optionally Ollama for the AI follow-ups.
set -euo pipefail
cd "$(dirname "$0")/.."
UNITY=${UNITY:-/Applications/Unity/Hub/Editor/6000.6.12f1/Unity.app/Contents/MacOS/Unity}
"$UNITY" -projectPath "$PWD" -executeMethod StarkeStimmen.EditorTools.StudioRecord.Run -logFile Logs/record.log
ls Recordings/frames | wc -l
ffmpeg -y -loglevel error -framerate 30 -i Recordings/frames/frame_%05d.jpg -c:v libx264 -crf 27 -preset slow -pix_fmt yuv420p -movflags +faststart docs/walkthrough.mp4
ffmpeg -y -loglevel error -i docs/walkthrough.mp4 -vf "fps=8,scale=720:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=96[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" docs/walkthrough.gif
ls -lh docs/walkthrough.mp4 docs/walkthrough.gif
