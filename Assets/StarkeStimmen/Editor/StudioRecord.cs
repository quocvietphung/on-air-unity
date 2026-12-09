using System;
using System.Collections;
using System.IO;
using System.Linq;
using StarkeStimmen.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// Records a real playthrough as numbered JPG frames in Recordings/frames (30 per second of game time), which
    /// tools/record-walkthrough.sh turns into docs/walkthrough.mp4. The show runs in Play mode as normal: animation,
    /// camera moves, local AI follow-ups. Only the player is scripted: it types the answers, and one answer goes through
    /// the microphone picture with a simulated voice level, because there is nobody at a microphone.
    /// Command line (needs a window, batch mode never renders frames): Unity -projectPath . -executeMethod StarkeStimmen.EditorTools.StudioRecord.Run
    /// </summary>
    [InitializeOnLoad]
    public static class StudioRecord
    {
        const string Flag = "OnAir.Recording";
        public const string FramesFolder = "Recordings/frames";

        static StudioRecord()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false))
                {
                    var director = UnityEngine.Object.FindFirstObjectByType<PodcastDirector>();
                    if (director != null) director.gameObject.AddComponent<WalkthroughRecorder>().director = director;
                }
                else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Flag, false))
                {
                    SessionState.SetBool(Flag, false);
                    EditorApplication.Exit(0); // the recording run closes the editor when the show is over
                }
            };
        }

        [MenuItem("On Air/Record Walkthrough")]
        public static void Run()
        {
            if (!File.Exists(StudioBuilder.ScenePath)) StudioBuilder.Build();
            if (Directory.Exists(FramesFolder)) Directory.Delete(FramesFolder, true);
            Directory.CreateDirectory(FramesFolder);
            SessionState.SetBool(Flag, true);
            EditorSceneManager.OpenScene(StudioBuilder.ScenePath);
            EditorApplication.EnterPlaymode();
        }
    }

    public sealed class WalkthroughRecorder : MonoBehaviour
    {
        public PodcastDirector director;

        const int Width = 1600, Height = 900, Fps = 30;

        static readonly string[] Answers =
        {
            "Für mich war wichtig, dass mich eine Nachbarin an der Bushaltestelle angesprochen hat. Zum Beispiel hat sie mir den Weg zum Amt gezeigt.",
            "Ehrlich gesagt war ich am Anfang sehr nervös. Zum Beispiel habe ich im Café zuerst nur nach dem Weg gefragt, und das hat mir Mut gemacht.",
            "Danke für die Frage. Kurz gesagt: Ich habe mit kleinen Gesprächen angefangen, zum Beispiel mit dem Bäcker um die Ecke.",
            "Mir hilft ein fester Termin pro Woche. Zum Beispiel treffe ich mich jeden Donnerstag mit meiner Lerngruppe.",
            "Ich glaube, Geduld ist wichtig. Zum Beispiel habe ich jeden Tag zehn Minuten Deutsch gelesen, auch wenn ich müde war.",
            "Das sehe ich auch so. Zum Beispiel hat mir ein Nachbar geholfen, als mein Briefkasten kaputt war.",
        };

        RenderTexture target;
        Texture2D image;
        int frame;
        bool capturing = true;

        IEnumerator Start()
        {
            bool readAloud = GameSettings.ReadAloud, aiOn = GameSettings.AiFollowUps;
            Difficulty difficulty = GameSettings.Difficulty;
            int audience = GameSettings.AudienceSize, topic = GameSettings.Topic;
            GameSettings.ReadAloud = false; // the recording has no sound, so the voices stay off
            GameSettings.AiFollowUps = true;
            GameSettings.Difficulty = Difficulty.Normal;
            GameSettings.AudienceSize = 12;
            GameSettings.Topic = 0;

            Camera camera = director.viewCamera;
            target = new RenderTexture(Width, Height, 24);
            image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            Time.captureFramerate = Fps;
            float started = Time.realtimeSinceStartup;

            yield return Frames(3);
            yield return Hold(2.6f);                                  // title
            director.ShowScreen(MenuScreen.Mode); yield return Hold(2.6f);
            director.ShowScreen(MenuScreen.Settings); yield return Hold(2.2f);
            director.ShowScreen(MenuScreen.Mode); yield return Hold(0.8f);
            director.StartShow(); yield return Hold(3.2f);            // the host opens the show

            int answers = 0, waited = 0;
            PodcastShow show = director.Show;
            ShowPhase last = ShowPhase.ChooseTopic;
            while (show.Phase != ShowPhase.Feedback && Time.realtimeSinceStartup - started < 900f)
            {
                ShowPhase phase = show.Phase;
                if (phase == ShowPhase.WaitingReply)
                {
                    // the local model may need a while: keep the first moments, then wait without recording
                    capturing = waited++ < 40;
                    last = phase;
                    yield return null;
                    continue;
                }

                capturing = true;
                waited = 0;
                if (phase == ShowPhase.Answer)
                {
                    yield return Hold(2.8f);                          // read the question
                    string text = Answers[answers % Answers.Length];
                    if (answers == 0) yield return SpeakAnswer(text);
                    else yield return TypeAnswer(text);
                    answers++;
                    director.SubmitAnswer(text);
                    yield return Hold(0.6f);
                }
                else if (phase == ShowPhase.Incident)
                {
                    yield return Hold(3.4f);
                    director.ChooseIncident(show.CurrentIncident.Choices.First(c => c.Good).Id);
                    yield return Hold(2.2f);
                }
                else yield return Frames(1);

                last = phase;
            }

            capturing = true;
            yield return Hold(5f);                                    // feedback

            Debug.Log("[Walkthrough] " + frame + " frames in " + (Time.realtimeSinceStartup - started).ToString("F0") + " s, " + answers + " answers");
            Time.captureFramerate = 0;
            camera.targetTexture = null;
            GameSettings.ReadAloud = readAloud;
            GameSettings.AiFollowUps = aiOn;
            GameSettings.Difficulty = difficulty;
            GameSettings.AudienceSize = audience;
            GameSettings.Topic = topic;
            EditorApplication.isPlaying = false;
        }

        IEnumerator SpeakAnswer(string text)
        {
            // the desk microphone rises while the (simulated) voice level moves, then Whisper's text appears
            float time = 0f;
            for (int i = 0; i < Fps * 4; i++, time += 1f / Fps)
            {
                float level = Mathf.Clamp01(0.12f + 0.55f * Mathf.Abs(Mathf.Sin(time * 6.3f)) * (0.6f + 0.4f * Mathf.Sin(time * 2.1f + 1f)));
                director.PreviewMicrophone(level, time);
                yield return Frames(1);
            }

            director.PreviewMicrophone(-1f);
            yield return Hold(0.9f);
            director.PreviewTranscribed(text);
            yield return Hold(2.4f);
        }

        IEnumerator TypeAnswer(string text)
        {
            InputField input = director.AnswerInput;
            for (int i = 2; i < text.Length; i += 2)
            {
                input.text = text.Substring(0, i);
                yield return Frames(1);
            }

            input.text = text;
            yield return Hold(1.2f);
        }

        IEnumerator Hold(float seconds) => Frames(Mathf.RoundToInt(seconds * Fps));

        IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return new WaitForEndOfFrame();
                if (capturing) Save();
            }
        }

        void Save()
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(StudioRecord.FramesFolder, "frame_" + frame.ToString("D5") + ".jpg"), image.EncodeToJPG(88));
            frame++;
        }
    }
}
