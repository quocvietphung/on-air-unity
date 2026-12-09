# On Air

**A live podcast in Unity, where you are the guest.** A host interviews you about a topic, a seated audience then
asks its own questions in German, and a local AI model writes the follow-up questions. You can type your answers
or speak them: speech is turned into text offline on your computer. At the end, the show gives you feedback that
quotes your own words.

[![A short clip of On Air (click for the full MP4)](docs/walkthrough.gif)](docs/walkthrough.mp4)

*A recording of a real playthrough in Play mode, 1600×900, no sound. The clip above is 20 seconds of it;
[the full 111-second MP4](docs/walkthrough.mp4) runs from the title screen through the interview, the audience
questions and the incident to the feedback. The host's follow-ups come from the local AI model. The player is
scripted: it types the answers, and one answer goes through the microphone picture with a simulated voice level,
because nobody is speaking during the recording.*

I built this as a Unity showcase: a complete, playable slice with a code-built set, characters, UI, game logic with
tests, a local AI model, speech output and speech input.

## How a show works

1. **Title and mode screens.** Pick a topic, a difficulty (easy, normal, hard) and an audience size (6 or 12 people).
2. **Interview.** The host, Mira, welcomes the audience and asks you about the topic. Starter phrases help you begin.
3. **Follow-ups.** After each answer the host asks one follow-up. With the AI switched on, a local model writes it
   from your actual answer. Without it, a scripted reply is used.
4. **Audience questions.** Hands go up. The host calls on a person, who asks a question in German. Harder levels
   bring more and sharper questions.
5. **An incident.** On normal and hard, an audience member interrupts. You choose how to react, and the choice
   shows up in your feedback.
6. **Feedback.** The show quotes your strongest answer, points out short or example-free answers and counts what
   you did.

All spoken lines are German, with an optional Vietnamese translation under each line (Settings → translation).

## Features

| Area | What is in the project |
|---|---|
| Set | Podcast hall with two armchairs, boom microphones, an acoustic foam wall, a coffee table with a mixer, an ON AIR sign and twelve seated audience members. Built from code by an editor tool, so the scene can be rebuilt at any time. |
| Characters | Humanoid people (MPFB, CC0) in a sitting pose made from Humanoid muscles, with idle, talk and hand-raise animations on a leg-only mask layer. |
| Game logic | Plain C# in `Core` with no engine references. It holds the show stages, the audience queue, incidents, difficulty and feedback, and is covered by nine EditMode tests. |
| Local AI | Follow-up questions from [Ollama](https://ollama.com) (`qwen2.5:7b`) through its OpenAI-compatible API. Any compatible endpoint works. Nothing leaves your computer by default. |
| Speech output | Every character has its own German macOS voice, played from the character's head. |
| Speech input | Press **Sprechen**: a desk microphone rises into view, its light follows your voice, and [whisper.unity](https://github.com/Macoron/whisper.unity) transcribes your German offline. The text goes into the answer box so you can fix it before sending. |
| Menus | Title, mode, settings (volume, quality, fullscreen, large text, translation, AI follow-ups, read-aloud, reduced motion) and a pause screen. All built in code with uGUI. |
| Tools | Editor menu **On Air** with *Build Podcast Stage*, *Play Podcast Show* and *Capture Podcast Show* (renders every screen to `Captures/`). |

## Run it

Requirements: **Unity 6000.6.12f1** with the Universal Render Pipeline. Speech output needs macOS. Everything
else also works elsewhere, but without read-aloud.

1. Clone the repository and open the folder in Unity Hub. The first import takes a few minutes.
2. Optional, for AI follow-ups: install Ollama and run
   ```bash
   ollama pull qwen2.5:7b
   ```
3. In Unity choose **On Air → Build Podcast Stage**, then **On Air → Play Podcast Show**.

To use another AI endpoint, set `STARKE_AI_ENDPOINT`, `STARKE_AI_MODEL` and, if needed, `STARKE_AI_KEY` and
`STARKE_AI_KEY_HEADER`, or place an `ai-config.json` in the player's persistent data folder. No key is stored in
the project.

### Microphone and privacy

macOS asks for microphone access the first time you press **Sprechen**. The microphone records only between your
two clicks. The audio is processed on your computer by the Whisper model in `Assets/StreamingAssets/Whisper` and
is never sent anywhere. The AI follow-ups go only to the endpoint you configure (by default your own computer).

## Tests and captures

```bash
# EditMode tests
Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml

# Render every screen to Captures/
Unity -batchmode -projectPath . -executeMethod StarkeStimmen.EditorTools.StudioCapture.CaptureFromCli -quit

# Check offline German recognition with a macOS voice as the speaker
Unity -batchmode -projectPath . -executeMethod StarkeStimmen.EditorTools.SpeechCheck.Run -quit

# Record a new walkthrough video (opens the editor with a window, needs ffmpeg and, for AI follow-ups, Ollama)
tools/record-walkthrough.sh
```

## Project layout

```
Assets/StarkeStimmen/
  Core/       show logic, content, scripted replies, feedback (no engine references)
  Runtime/    director and UI, AI client, voices, speech input, settings
  Editor/     stage builder, desk microphone builder, capture, play and recording tools, character import
  Tests/      EditMode tests
Assets/Art/   characters (MPFB) and textures (Poly Haven)
Captures/     renders of every screen
docs/         walkthrough video and GIF
tools/        script that records and encodes the walkthrough
```

## Known limits

- The offline speech model is small (Whisper base, quantised). It sometimes mishears German words, which is why
  the text lands in the answer box for you to check.
- The first AI reply after starting Ollama can take about a minute while the model loads. The game warms it up when
  a show starts, and falls back to scripted replies if the AI does not answer.
- The walkthrough video has no sound, and its microphone level is simulated (see above).
- Read-aloud uses macOS voices and is unavailable on other systems.

## Credits and licences

- Characters: MPFB / MakeHuman (CC0). Textures and HDRI: [Poly Haven](https://polyhaven.com) (CC0). Licence notes
  are in `ThirdParty/Licenses`.
- Speech input: [whisper.unity](https://github.com/Macoron/whisper.unity) (MIT) with the Whisper *base* model
  converted by [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (MIT). Source and checksum are in
  `Assets/StreamingAssets/Whisper/MODEL_SOURCE.txt`.
- Game code: written for this project.
