using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Linq;
using StarkeStimmen.Core;
using UnityEditor;
using UnityEngine;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// Plays one whole show with scripted answers outside Play mode and saves a picture of each step to Captures/ in the
    /// project folder: topic choice, interview, follow-up, audience questions, incident, feedback. People are posed by
    /// sampling the CC0 clips (idle, talking, hand up). Used to check the scene and the screen without a person at the keys.
    /// </summary>
    public static class StudioCapture
    {
        static readonly string[] Answers =
        {
            "Am ersten Tag war ich sehr nervös. Zum Beispiel wusste ich nicht, wo der Bus fährt.",
            "Eine Nachbarin hat mir geholfen, und ich habe einfach gefragt.",
            "Am schwierigsten war die Sprache, aber ich habe jeden Tag zehn neue Wörter gelernt.",
            "Mein Sprachkurs und meine Familie haben mir am meisten geholfen.",
            "Ja.",
            "Danke für die Frage. Für mich war wichtig, dass ich kleine Schritte mache.",
            "Ich habe in einem Verein neue Leute kennengelernt.",
            "Danke für die Frage. Kurz gesagt: Ich habe mich nicht entmutigen lassen.",
            "Fragen Sie einfach. Die meisten Menschen helfen gern.",
        };

        [MenuItem("On Air/Capture Podcast Show")]
        public static void Capture()
        {
            StudioBuilder.Build();
            var director = Object.FindAnyObjectByType<PodcastDirector>();
            director.instantReplies = true;
            int aiCalls = 0;
            // the first follow-ups come from the real AI (local Ollama by default); the rest from the script, to keep it quick
            director.instantAi = request => aiCalls++ < 3 ? AskNow(request) : null;
            director.Setup();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Captures"));
            Directory.CreateDirectory(folder);
            AnimationMode.StartAnimationMode();
            try
            {
                director.ShowScreen(MenuScreen.Title);
                Shot(director, folder, "00-titel");
                director.ShowScreen(MenuScreen.Mode);
                Shot(director, folder, "00-modus");
                director.ShowScreen(MenuScreen.Settings);
                Shot(director, folder, "00-einstellungen");
                GameSettings.Topic = 0;
                GameSettings.Difficulty = Difficulty.Normal;
                GameSettings.AudienceSize = 12;
                director.StartShow();
                Shot(director, folder, "02-interview");
                director.PreviewMicrophone(0.6f);
                Shot(director, folder, "02b-mikrofon");
                director.PreviewMicrophone(-1f);
                int answer = 0;
                bool followUpShot = false, audienceShot = false, incidentShot = false;
                for (int guard = 0; guard < 40 && director.Show.Stage != ShowStage.Done; guard++)
                {
                    PodcastShow show = director.Show;
                    if (show.Phase == ShowPhase.Incident)
                    {
                        if (!incidentShot) { Shot(director, folder, "05-zwischenfall"); incidentShot = true; }
                        director.ChooseIncident(show.CurrentIncident.Choices.First(c => c.Good).Id);
                        continue;
                    }

                    director.SubmitAnswer(Answers[answer++ % Answers.Length]);
                    if (!followUpShot && show.FollowUpAsked && show.Stage == ShowStage.Interview) { Shot(director, folder, "03-nachfrage"); followUpShot = true; }
                    if (!audienceShot && show.Stage == ShowStage.AudienceQna && show.Phase == ShowPhase.Answer) { Shot(director, folder, "04-publikum"); audienceShot = true; }
                }

                Shot(director, folder, "06-feedback");
                Debug.Log("[StarkeStimmen] captures in " + folder + " · answers " + director.Show.PlayerAnswers.Count + " · stage " + director.Show.Stage);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
            }
        }

        static void Shot(PodcastDirector director, string folder, string name)
        {
            director.SnapCamera();
            PodcastShow show = director.Show;
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(CharacterImport.AnimFile).OfType<AnimationClip>().ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n);
            string speakerId = show?.Transcript.LastOrDefault()?.SpeakerId;
            AnimationMode.BeginSampling();
            foreach (PersonView p in Object.FindObjectsByType<PersonView>())
            {
                bool handUp = p.HandUp;
                bool talking = p.personId == speakerId || (speakerId == "player" && p == director.player);
                AnimationClip clip = handUp ? Clip("Wave") : talking ? Clip("Idle_Neutral") : Clip("Idle");
                if (clip != null) AnimationMode.SampleAnimationClip(p.animator.gameObject, clip, handUp ? clip.length * 0.45f : (p.personId.GetHashCode() & 7) * 0.13f);
            }

            AnimationMode.EndSampling();
            foreach (PersonView p in Object.FindObjectsByType<PersonView>()) SitPose.Apply(p.animator);

            Camera camera = director.viewCamera;
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }

        static string AskNow(VoiceRequest request)
        {
            AiConfig config = AiConfig.Load();
            if (config == null) return null;
            string reply = null;
            Run(AiVoiceClient.Ask(config, request, text => reply = text, error => Debug.LogWarning("[StarkeStimmen] KI nicht erreichbar: " + error)));
            Debug.Log("[StarkeStimmen] KI (" + config.label + ") auf „" + request.AnswerDe + "“: " + (reply ?? "(keine Antwort, Skript)"));
            return reply;
        }

        /// <summary>Runs a coroutine to the end outside Play mode, waiting on its web requests.</summary>
        static void Run(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is AsyncOperation operation) while (!operation.isDone) Thread.Sleep(50);
                else if (top.Current is IEnumerator nested) stack.Push(nested);
            }
        }

        /// <summary>Command line: Unity -batchmode -projectPath . -executeMethod StarkeStimmen.EditorTools.StudioCapture.CaptureFromCli -quit</summary>
        public static void CaptureFromCli()
        {
            Capture();
        }
    }
}
