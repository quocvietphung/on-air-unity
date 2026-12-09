using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace StarkeStimmen
{
    /// <summary>
    /// Reads the German lines aloud with the voices built into macOS (no download, nothing leaves the computer): each person
    /// has their own voice, the sound comes from their seat (3D audio), and the talking animation lasts as long as the line.
    /// Lines are spoken one after another. On other systems, or with "Vorlesen" off, the show stays silent.
    /// </summary>
    public sealed class VoiceOver : MonoBehaviour
    {
        /// <summary>Who speaks with which German macOS voice (Mira is the MC; the audience mixes young, older, male and female).</summary>
        static readonly Dictionary<string, string> Voices = new Dictionary<string, string>
        {
            { "Mira_Falk", "Anna" },
            { "Orrin_Vale", "Eddy (German (Germany))" }, { "Isolde_Brandt", "Sandy (German (Germany))" },
            { "Tilda_Rowe", "Shelley (German (Germany))" }, { "Gerrit_Halvard", "Reed (German (Germany))" },
            { "Villager_Bertil", "Grandpa (German (Germany))" }, { "Villager_Hanne", "Shelley (German (Germany))" },
            { "Villager_Hob", "Rocko (German (Germany))" }, { "Villager_Ilse", "Sandy (German (Germany))" },
            { "Villager_Jorn", "Flo (German (Germany))" }, { "Villager_Liesl", "Anna" },
            { "Villager_Pim", "Flo (German (Germany))" }, { "Villager_Roswitha", "Grandma (German (Germany))" },
        };

        readonly Queue<(PersonView who, string text)> queue = new Queue<(PersonView, string)>();
        Coroutine running;
        string folder;

        public static bool Available => Application.platform == RuntimePlatform.OSXEditor || Application.platform == RuntimePlatform.OSXPlayer;

        public bool Busy => running != null;

        void Awake()
        {
            folder = Path.Combine(Application.temporaryCachePath, "voice");
            Directory.CreateDirectory(folder);
        }

        public void Say(PersonView who, string text)
        {
            if (!Available || !GameSettings.ReadAloud || who == null || string.IsNullOrWhiteSpace(text)) return;
            queue.Enqueue((who, Regex.Replace(text, "<.*?>", "")));
            if (running == null) running = StartCoroutine(Run());
        }

        /// <summary>Stops the voice at once (a new show, the main menu, the player's microphone).</summary>
        public void Stop()
        {
            queue.Clear();
            if (running != null) StopCoroutine(running);
            running = null;
            foreach (AudioSource source in FindObjectsByType<AudioSource>()) if (source.gameObject.name == "Voice") source.Stop();
        }

        IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                (PersonView who, string text) = queue.Dequeue();
                string voice = Voices.TryGetValue(who.personId, out string v) ? v : "Anna";
                string wav = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".wav");
                Task<bool> render = Task.Run(() => Render(voice, text, wav));
                while (!render.IsCompleted) yield return null;
                if (!render.Result) continue;

                using (UnityWebRequest web = UnityWebRequestMultimedia.GetAudioClip("file://" + wav, AudioType.WAV))
                {
                    yield return web.SendWebRequest();
                    if (web.result == UnityWebRequest.Result.Success)
                    {
                        AudioClip clip = DownloadHandlerAudioClip.GetContent(web);
                        AudioSource source = SourceFor(who);
                        source.clip = clip;
                        source.Play();
                        who.Talk(clip.length);
                        yield return new WaitForSeconds(clip.length + 0.25f);
                    }
                }

                TryDelete(wav);
            }

            running = null;
        }

        static bool Render(string voice, string text, string wav)
        {
            string input = wav + ".txt";
            try
            {
                File.WriteAllText(input, text);
                var start = new ProcessStartInfo("/usr/bin/say", "-v \"" + voice + "\" -f \"" + input + "\" -o \"" + wav + "\" --file-format=WAVE --data-format=LEI16@22050")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (Process process = Process.Start(start))
                {
                    if (process == null || !process.WaitForExit(15000)) return false;
                    return process.ExitCode == 0 && File.Exists(wav);
                }
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                TryDelete(input);
            }
        }

        static AudioSource SourceFor(PersonView who)
        {
            Transform head = who.animator != null ? who.animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform anchor = head != null ? head : who.transform;
            Transform existing = anchor.Find("Voice");
            if (existing != null) return existing.GetComponent<AudioSource>();
            var go = new GameObject("Voice");
            go.transform.SetParent(anchor, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.55f;
            source.minDistance = 3f;
            source.maxDistance = 30f;
            return source;
        }

        static void TryDelete(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (IOException) { }
        }
    }
}
