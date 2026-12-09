#!/usr/bin/env bash
# Builds docs/walkthrough.mp4 and docs/walkthrough.gif from the in-engine screenshots in Captures/.
# Captures/ comes from the editor tool:  Unity -batchmode -projectPath . -executeMethod StarkeStimmen.EditorTools.StudioCapture.CaptureFromCli -quit
set -euo pipefail
cd "$(dirname "$0")/.."
FONT=${FONT:-/System/Library/Fonts/Helvetica.ttc}
SHOW=3.6   # seconds per screen
FADE=0.5   # cross-fade

slides=(
  "00-titel|Title screen: menus built like a full game"
  "00-modus|Mode screen: topic, difficulty and audience size"
  "00-einstellungen|Settings: volume, quality, large text, translation, AI, read-aloud, reduced motion"
  "02-interview|The host interviews you. You play the guest"
  "02b-mikrofon|Press Sprechen: a desk microphone rises and Whisper transcribes your German offline"
  "03-nachfrage|The host asks a follow-up written by a local AI (Ollama)"
  "04-publikum|The audience raises hands and asks questions in German"
  "05-zwischenfall|An incident in the audience: choose how to react"
  "06-feedback|Feedback that quotes your own answers"
)

tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
inputs=(); filters=(); n=${#slides[@]}
for i in "${!slides[@]}"; do
  name=${slides[$i]%%|*}; text=${slides[$i]#*|}
  printf '%s' "$text" > "$tmp/$i.txt"
  inputs+=(-loop 1 -t "$SHOW" -i "Captures/$name.png")
  filters+=("[$i:v]scale=1458:820,pad=1600:900:(ow-iw)/2:0:color=0x0d0f14,setsar=1,format=yuv420p,drawtext=fontfile=$FONT:textfile=$tmp/$i.txt:fontsize=30:fontcolor=white:x=(w-text_w)/2:y=820+(80-text_h)/2[v$i]")
done
chain="[v0]"; label=v0
for ((i=1; i<n; i++)); do
  offset=$(awk -v i=$i -v s=$SHOW -v f=$FADE 'BEGIN{printf "%.2f", i*(s-f)}')
  filters+=("[$label][v$i]xfade=transition=fade:duration=$FADE:offset=$offset[x$i]")
  label=x$i
done
graph=$(IFS=';'; echo "${filters[*]}")
mkdir -p docs
ffmpeg -y -loglevel error "${inputs[@]}" -filter_complex "$graph" -map "[$label]" -r 30 -c:v libx264 -crf 22 -preset slow -movflags +faststart docs/walkthrough.mp4
ffmpeg -y -loglevel error -i docs/walkthrough.mp4 -vf "fps=5,scale=800:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=96[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" docs/walkthrough.gif
ls -lh docs/walkthrough.mp4 docs/walkthrough.gif
