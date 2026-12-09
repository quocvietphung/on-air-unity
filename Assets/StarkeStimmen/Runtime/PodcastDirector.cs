using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using StarkeStimmen.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarkeStimmen
{
    public enum MenuScreen { Title, Mode, Settings, Playing, Paused }

    /// <summary>
    /// The game's screens, built like Arcane Courtyard's: a title screen, a mode screen (mode, topic, difficulty, audience),
    /// settings that are saved, a pause menu (Esc), and the live podcast itself: the player is the guest on stage, the MC
    /// interviews them, then the audience asks in German. Moves the camera and drives the people's animations.
    /// </summary>
    public sealed class PodcastDirector : MonoBehaviour
    {
        public PersonView host;
        public PersonView player;
        public PersonView[] audience;
        public Camera viewCamera;
        public Transform stageView;
        public Transform audienceView;
        public Transform menuView;
        public int seed = 11;
        /// <summary>Follow-ups come at once (no thinking pause, no network): used by the Editor capture.</summary>
        public bool instantReplies;
        /// <summary>With instant replies: where the follow-up comes from instead of the script (the capture asks the AI this way).</summary>
        public Func<VoiceRequest, string> instantAi;

        static readonly Color Accent = new Color(1f, 0.82f, 0.42f);
        static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.1f, 0.9f);
        static readonly Color ButtonColor = new Color(0.95f, 0.78f, 0.36f, 0.97f);
        static readonly Color ButtonIdle = new Color(0.24f, 0.27f, 0.34f, 0.95f);
        static readonly Color ButtonOff = new Color(0.18f, 0.19f, 0.22f, 0.8f);
        static readonly string[] Starters = { "Für mich war wichtig, dass …", "Zum Beispiel …", "Danke für die Frage. Kurz gesagt: …", "Ehrlich gesagt …" };

        PodcastShow show;
        AiConfig ai;
        string aiNote;
        Font font;
        Canvas canvas;
        CanvasScaler scaler;
        MenuScreen screen = MenuScreen.Title;
        MenuScreen settingsReturn = MenuScreen.Title;
        GameObject gameUi, titleUi, modeUi, settingsUi, pauseUi;
        RectTransform modeBody, settingsBody;
        Text header, status, speaker, lineDe, lineVi, transcript, hint;
        RectTransform choices;
        InputField input;
        GameObject answerRow, feedbackPanel, dialogPanel, logPanel;
        Text feedbackText;
        readonly Dictionary<string, PersonView> people = new Dictionary<string, PersonView>();
        VoiceOver voice;
        SpeechInput speech;
        Button micButton;
        Text micLabel;
        [Tooltip("Desk microphone parented to the camera; rises into view while recording")]
        public Transform deskMic;
        public Renderer deskMicLed;
        float previewSeconds;
        Vector3 deskMicRest;
        float deskMicShown;
        MaterialPropertyBlock ledBlock;
        float previewLevel = -1f;
        int lastSpoken;

        public PodcastShow Show => show;
        public MenuScreen Screen => screen;

        void Start()
        {
            GameSettings.Apply();
            Setup();
            ShowScreen(MenuScreen.Title);
        }

        /// <summary>Builds the screens once. Safe to call twice; the Editor capture calls it outside Play mode.</summary>
        public void Setup()
        {
            if (canvas != null) return;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            people.Clear();
            foreach (PersonView p in audience.Concat(new[] { host, player }).Where(p => p != null)) people[p.personId] = p;
            voice = GetComponent<VoiceOver>();
            if (voice == null) voice = gameObject.AddComponent<VoiceOver>();
            speech = GetComponent<SpeechInput>();
            if (speech != null)
            {
                speech.Transcribed += OnTranscribed;
                speech.Failed += reason => { if (hint != null) hint.text = "Spracherkennung: " + reason + Vi(" · Không nhận ra, hãy thử lại hoặc gõ."); };
            }
            BuildScreens();
            if (deskMic != null) { deskMicRest = deskMic.localPosition; deskMic.gameObject.SetActive(false); }
        }

        // ---------- flow ----------

        public void ShowScreen(MenuScreen next)
        {
            if (next == MenuScreen.Settings && screen != MenuScreen.Settings && screen != MenuScreen.Paused && screen != MenuScreen.Title) settingsReturn = screen;
            screen = next;
            scaler.referenceResolution = GameSettings.LargeText ? new Vector2(1300, 731) : new Vector2(1600, 900);
            titleUi.SetActive(next == MenuScreen.Title);
            modeUi.SetActive(next == MenuScreen.Mode);
            settingsUi.SetActive(next == MenuScreen.Settings);
            pauseUi.SetActive(next == MenuScreen.Paused);
            gameUi.SetActive((next == MenuScreen.Playing || next == MenuScreen.Paused) && show != null);
            if (next == MenuScreen.Mode) BuildModeBody();
            if (next == MenuScreen.Settings) BuildSettingsBody();
            if (next == MenuScreen.Playing && show != null) Refresh();
        }

        /// <summary>Starts a show with the choices from the mode screen (saved in GameSettings).</summary>
        public void StartShow()
        {
            if (Application.isPlaying) { voice.Stop(); if (speech != null) speech.Cancel(); }
            var options = new ShowOptions { Difficulty = GameSettings.Difficulty, AudienceSize = GameSettings.AudienceSize };
            show = new PodcastShow(PodcastContent.Default(), seed++, options);
            foreach (PersonView p in audience) p.gameObject.SetActive(show.Content.Audience.Any(g => g.Id == p.personId));
            ai = GameSettings.AiFollowUps ? AiConfig.Load() : null;
            aiNote = ai != null ? "KI-Nachfragen: " + ai.label : "KI-Nachfragen: aus (Einstellungen)";
            if (ai != null && Application.isPlaying) StartCoroutine(AiVoiceClient.WarmUp(ai));
            lastSpoken = 0;
            show.ChooseTopic(Mathf.Clamp(GameSettings.Topic, 0, show.Content.Topics.Length - 1));
            ShowScreen(MenuScreen.Playing);
        }

        public void SubmitAnswer(string text)
        {
            if (show == null || show.Phase != ShowPhase.Answer) return;
            if (string.IsNullOrWhiteSpace(text))
            {
                hint.text = "Schreib zuerst deine Antwort auf Deutsch." + Vi(" · Hãy viết câu trả lời bằng tiếng Đức trước.");
                return;
            }

            if (speech != null) speech.Cancel();
            VoiceRequest request = show.Answer(text);
            if (input != null) input.text = "";
            Refresh();
            if (request == null) return;
            if (instantReplies || !Application.isPlaying)
            {
                string reply = instantAi?.Invoke(request);
                if (reply != null) { show.ReceiveReply(new Line(reply, "(KI-Antwort, không có bản dịch)"), "ai"); Refresh(); }
                else ReceiveScripted(request);
            }
            else StartCoroutine(Reply(request));
        }

        public void ChooseIncident(string id)
        {
            show.ResolveIncident(id);
            Refresh();
        }

        IEnumerator Reply(VoiceRequest request)
        {
            yield return new WaitForSeconds(1.2f);
            if (ai == null)
            {
                ReceiveScripted(request);
                yield break;
            }

            string reply = null, error = null;
            yield return AiVoiceClient.Ask(ai, request, text => reply = text, e => error = e);
            if (show == null) yield break;
            if (reply != null)
            {
                show.ReceiveReply(new Line(reply, "(KI-Antwort, không có bản dịch)"), "ai");
                Refresh();
            }
            else
            {
                aiNote = "KI nicht erreichbar, Skript statt KI (" + error + ")";
                ReceiveScripted(request);
            }
        }

        void ReceiveScripted(VoiceRequest request)
        {
            show.ReceiveReply(ScriptedVoice.Reply(show.Content, request), "script");
            Refresh();
        }

        // ---------- speaking instead of typing (Whisper, offline) ----------

        /// <summary>First click: the microphone starts (the characters stop talking). Second click: Whisper writes the text into the box.</summary>
        void ToggleMicrophone()
        {
            if (show == null || show.Phase != ShowPhase.Answer) return;
            if (speech == null || !speech.HasMicrophone)
            {
                hint.text = "Kein Mikrofon gefunden. Bitte tippen." + Vi(" · Không tìm thấy micro, hãy gõ.");
                return;
            }

            if (speech.Busy) return;
            if (!speech.IsRecording) voice.Stop();
            speech.Toggle();
            hint.text = speech.IsRecording
                ? "Aufnahme läuft … sprich Deutsch und klicke dann auf Stopp." + Vi(" · Đang thu âm, nói tiếng Đức rồi bấm Dừng.")
                : "Whisper erkennt deine Antwort (offline) …" + Vi(" · Whisper đang nhận dạng (ngoại tuyến).");
        }

        /// <summary>The answer box that the player types or speaks into (the walkthrough recorder fills it).</summary>
        public InputField AnswerInput => input;

        /// <summary>Puts a transcription into the answer box as if Whisper had just returned it (walkthrough recording).</summary>
        public void PreviewTranscribed(string text) => OnTranscribed(text);

        void OnTranscribed(string text)
        {
            if (show == null || show.Phase != ShowPhase.Answer) return;
            input.text = string.IsNullOrWhiteSpace(input.text) ? text : input.text.TrimEnd() + " " + text;
            input.ActivateInputField();
            input.caretPosition = input.text.Length;
            hint.text = "Erkannt (Whisper, offline). Prüfe den Text und klicke auf Antworten." + Vi(" · Kiểm tra chữ rồi bấm Trả lời.");
        }

        /// <summary>The Editor capture shows the recording picture without a real microphone (level 0..1; below 0 hides it).</summary>
        public void PreviewMicrophone(float level, float seconds = 0f)
        {
            previewLevel = level;
            previewSeconds = seconds;
            UpdateMicButton();
        }

        void UpdateMicButton()
        {
            if (micButton == null) return;
            bool recording = (speech != null && speech.IsRecording) || previewLevel >= 0f;
            bool busy = speech != null && speech.Busy;
            int secs = previewLevel >= 0f ? Mathf.FloorToInt(previewSeconds) : speech != null ? Mathf.FloorToInt(speech.RecordingSeconds) : 0;
            micLabel.text = recording ? "■ Stopp " + secs / 60 + ":" + (secs % 60).ToString("00") : busy ? "… Whisper" : "● Sprechen";
            micButton.GetComponent<Image>().color = recording ? new Color(0.78f, 0.16f, 0.18f) : new Color(0.2f, 0.24f, 0.32f);
            micButton.interactable = show != null && show.Phase == ShowPhase.Answer && !busy;
            UpdateMicOverlay(recording, busy);
        }

        /// <summary>The desk microphone right in front of the screen: it rises while recording, its light follows the voice, amber while Whisper works.</summary>
        void UpdateMicOverlay(bool recording, bool busy)
        {
            if (deskMic == null) return;
            bool visible = (recording || busy) && show != null && screen == MenuScreen.Playing;
            float target = visible ? 1f : 0f;
            if (!Application.isPlaying || GameSettings.ReduceMotion) deskMicShown = target;
            else deskMicShown = Mathf.MoveTowards(deskMicShown, target, Time.deltaTime * 3.5f);
            bool active = deskMicShown > 0.001f;
            if (deskMic.gameObject.activeSelf != active) deskMic.gameObject.SetActive(active);
            if (!active) return;

            float ease = 1f - Mathf.Pow(1f - deskMicShown, 3f);
            deskMic.localPosition = deskMicRest + new Vector3(0, -0.06f * (1f - ease), 0);
            deskMic.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, ease);

            if (deskMicLed == null) return;
            float level = previewLevel >= 0f ? previewLevel : speech != null ? speech.Level : 0f;
            Color glow = recording
                ? new Color(0.1f, 1f, 0.3f) * (1.5f + 7f * level)
                : new Color(1f, 0.6f, 0.1f) * (Mathf.PingPong(Time.realtimeSinceStartup * 2f, 1f) * 3f + 0.5f);
            if (ledBlock == null) ledBlock = new MaterialPropertyBlock();
            deskMicLed.GetPropertyBlock(ledBlock);
            ledBlock.SetColor("_EmissionColor", glow);
            deskMicLed.SetPropertyBlock(ledBlock);
        }

        void Update()
        {
            UpdateMicButton();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (screen == MenuScreen.Playing) ShowScreen(MenuScreen.Paused);
                else if (screen == MenuScreen.Paused) ShowScreen(MenuScreen.Playing);
                else if (screen == MenuScreen.Settings) ShowScreen(settingsReturn);
                else if (screen == MenuScreen.Mode) ShowScreen(MenuScreen.Title);
            }

            Transform target = CameraTarget();
            if (viewCamera == null || target == null) return;
            if (GameSettings.ReduceMotion) { viewCamera.transform.SetPositionAndRotation(target.position, target.rotation); return; }
            float k = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
            viewCamera.transform.position = Vector3.Lerp(viewCamera.transform.position, target.position, k);
            viewCamera.transform.rotation = Quaternion.Slerp(viewCamera.transform.rotation, target.rotation, k);
        }

        Transform CameraTarget()
        {
            bool inMenu = show == null || screen == MenuScreen.Title || screen == MenuScreen.Mode || (screen == MenuScreen.Settings && settingsReturn == MenuScreen.Title);
            if (inMenu) return menuView != null ? menuView : stageView;
            return show.Stage == ShowStage.AudienceQna ? audienceView : stageView;
        }

        /// <summary>Puts the camera on its view at once (the capture has no frames to blend over).</summary>
        public void SnapCamera()
        {
            Transform target = CameraTarget();
            if (viewCamera != null && target != null) viewCamera.transform.SetPositionAndRotation(target.position, target.rotation);
        }

        string Vi(string text) => GameSettings.ShowTranslation ? text : "";

        // ---------- the show screen ----------

        void Refresh()
        {
            if (show == null) return;
            header.text = Brand.Show.ToUpperInvariant() + " · " + StageLabel() + "\n" + show.Topic.Title.De + " · " + DifficultyName(show.Options.Difficulty);
            status.text = aiNote;
            hint.text = "";

            ShowTurn last = show.Transcript.LastOrDefault(t => t.Speaker != Speaker.Player);
            if (show.Phase == ShowPhase.Incident)
            {
                speaker.text = Name(show.CurrentIncident.SpeakerId) + " (Publikum)";
                lineDe.text = show.CurrentIncident.Text.De + "\n<i>" + show.CurrentIncident.Prompt.De + "</i>";
                lineVi.text = Vi(show.CurrentIncident.Text.Vi + " · " + show.CurrentIncident.Prompt.Vi);
            }
            else if (last != null && show.Phase != ShowPhase.Feedback)
            {
                string role = last.Speaker == Speaker.Host ? "Moderatorin" : "Publikum";
                string tag = last.Source == "ai" ? " · KI" : " · Skript";
                speaker.text = last.SpeakerName + " (" + role + ")" + tag;
                lineDe.text = show.Phase == ShowPhase.WaitingReply ? "<i>" + show.CurrentAsker.Name + " denkt nach …</i>" : show.CurrentQuestion.De;
                lineVi.text = show.Phase == ShowPhase.WaitingReply ? "" : Vi(show.CurrentQuestion.Vi);
            }

            transcript.text = string.Join("\n", show.Transcript.Skip(Mathf.Max(0, show.Transcript.Count - 3)).Select(t => "<b>" + t.SpeakerName + ":</b> " + t.Text.De));

            Clear(choices);
            answerRow.SetActive(show.Phase == ShowPhase.Answer || show.Phase == ShowPhase.WaitingReply);
            input.interactable = show.Phase == ShowPhase.Answer;
            feedbackPanel.SetActive(show.Phase == ShowPhase.Feedback);
            dialogPanel.SetActive(show.Phase != ShowPhase.Feedback);
            logPanel.SetActive(show.Phase != ShowPhase.Feedback);

            if (show.Phase == ShowPhase.Answer)
                foreach (string starter in Starters)
                    AddChoice(choices, starter, null, () => { input.text = starter.Replace("…", "").TrimEnd() + " "; input.ActivateInputField(); }, small: true);
            else if (show.Phase == ShowPhase.Incident)
                foreach (IncidentChoice c in show.CurrentIncident.Choices)
                {
                    string id = c.Id;
                    AddChoice(choices, c.Label.De, Vi(c.Label.Vi), () => ChooseIncident(id));
                }
            else if (show.Phase == ShowPhase.Feedback)
                ShowFeedbackText();

            UpdatePeople();
        }

        string StageLabel()
        {
            switch (show.Stage)
            {
                case ShowStage.Interview: return "Podcast: Interview mit dir";
                case ShowStage.AudienceQna: return "Fragen aus dem Publikum";
                case ShowStage.Closing: return "Dein letztes Wort";
                case ShowStage.Done: return "Feedback";
                default: return "Vorbereitung";
            }
        }

        void ShowFeedbackText()
        {
            ShowFeedback f = show.Feedback;
            var lines = new List<string>
            {
                "<b>Das hat gut funktioniert</b>  " + f.DoneWell.De,
                "„" + f.DoneWellQuote + "“",
                Vi("<color=#9aa4b5>" + f.DoneWell.Vi + "</color>"),
                "",
                "<b>Probier es anders</b>  " + f.TryDifferently.De,
                "„" + f.TryQuote + "“",
                Vi("<color=#9aa4b5>" + f.TryDifferently.Vi + "</color>"),
                "",
                "<b>Satz für das nächste Mal</b>  " + f.Phrase.De,
                Vi("<color=#9aa4b5>" + f.Phrase.Vi + "</color>"),
                "",
                f.Counts.De,
            };
            if (f.IncidentNote != null) lines.Add("Zwischenfall: " + f.IncidentNote.De);
            lines.Add("<color=#9aa4b5>Keine Punkte, keine Prozent: Das Feedback zitiert nur, was du gesagt hast.</color>");
            feedbackText.text = string.Join("\n", lines);
        }

        void UpdatePeople()
        {
            foreach (PersonView p in people.Values)
            {
                p.SetMarker(false);
                p.HandUp = false;
            }

            if (show.Stage == ShowStage.AudienceQna && show.Phase != ShowPhase.Incident)
                foreach (Guest g in show.RaisedHands.Where(g => show.CurrentAsker == null || g.Id != show.CurrentAsker.Id))
                    if (people.TryGetValue(g.Id, out PersonView raised)) raised.HandUp = true;

            if (show.CurrentAsker != null && people.TryGetValue(show.CurrentAsker.Id, out PersonView asker)) asker.SetMarker(true);

            for (int i = lastSpoken; i < show.Transcript.Count; i++)
            {
                ShowTurn turn = show.Transcript[i];
                PersonView who = turn.Speaker == Speaker.Player ? player : people.TryGetValue(turn.SpeakerId, out PersonView p) ? p : null;
                if (who != null) who.Talk(Mathf.Clamp(turn.Text.De.Length * 0.06f, 1.5f, 6f));
                if (who != null && turn.Speaker != Speaker.Player && Application.isPlaying) voice.Say(who, turn.Text.De);
            }

            lastSpoken = show.Transcript.Count;
        }

        string Name(string id) => show.Content.Audience.FirstOrDefault(g => g.Id == id)?.Name ?? id;

        static string DifficultyName(Difficulty d) => d == Difficulty.Easy ? "Leicht" : d == Difficulty.Normal ? "Mittel" : "Schwer";

        static string DifficultyHelp(Difficulty d) =>
            d == Difficulty.Easy ? "2 câu khán giả, không có tình huống" : d == Difficulty.Normal ? "3 câu khán giả, 1 tình huống" : "4 câu khán giả, KI hỏi gắt hơn";

        // ---------- menus ----------

        void BuildModeBody()
        {
            Clear(modeBody);
            float y = 0;
            Row(modeBody, ref y, "Spielmodus", "Chế độ chơi", new[]
            {
                ("Podcast: Du bist Gast", "Podcast: bạn là khách mời", true, true, (Action)null),
                ("Podcast: Du moderierst", "bạn làm MC (sắp có)", false, false, (Action)null),
                ("Vorstellungsgespräch", "phỏng vấn (sắp có)", false, false, (Action)null),
                ("Präsentation", "thuyết trình (sắp có)", false, false, (Action)null),
            });
            Topic[] topics = PodcastContent.Default().Topics;
            Row(modeBody, ref y, "Thema", "Chủ đề", topics.Select((t, i) => (t.Title.De, t.Title.Vi, GameSettings.Topic == i, true, (Action)(() => { GameSettings.Topic = i; BuildModeBody(); }))).ToArray());
            Row(modeBody, ref y, "Schwierigkeit", "Độ khó", new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard }
                .Select(d => (DifficultyName(d), DifficultyHelp(d), GameSettings.Difficulty == d, true, (Action)(() => { GameSettings.Difficulty = d; BuildModeBody(); }))).ToArray());
            Row(modeBody, ref y, "Publikum", "Khán giả", new[]
            {
                ("Klein (6 Personen)", "nhỏ (6 người)", GameSettings.AudienceSize <= 6, true, (Action)(() => { GameSettings.AudienceSize = 6; BuildModeBody(); })),
                ("Voll (12 Personen)", "đầy (12 người)", GameSettings.AudienceSize > 6, true, (Action)(() => { GameSettings.AudienceSize = 12; BuildModeBody(); })),
            });
        }

        void BuildSettingsBody()
        {
            Clear(settingsBody);
            float y = 0;
            int volume = Mathf.RoundToInt(GameSettings.MasterVolume * 10);
            Row(settingsBody, ref y, "Lautstärke: " + volume * 10 + " %", "Âm lượng", new[]
            {
                ("− leiser", "nhỏ hơn", false, volume > 0, (Action)(() => { GameSettings.MasterVolume = (volume - 1) / 10f; BuildSettingsBody(); })),
                ("+ lauter", "to hơn", false, volume < 10, (Action)(() => { GameSettings.MasterVolume = (volume + 1) / 10f; BuildSettingsBody(); })),
            });
            Row(settingsBody, ref y, "Grafik", "Đồ họa", QualitySettings.names.Select((n, i) => (QualityName(n), n, GameSettings.Quality == i, true, (Action)(() => { GameSettings.Quality = i; BuildSettingsBody(); }))).ToArray());
            Toggle(ref y, "Vollbild", "Toàn màn hình", GameSettings.Fullscreen, v => GameSettings.Fullscreen = v);
            Toggle(ref y, "Große Schrift", "Chữ lớn", GameSettings.LargeText, v => { GameSettings.LargeText = v; ShowScreen(MenuScreen.Settings); });
            Toggle(ref y, "Vietnamesische Hilfe", "Dòng dịch tiếng Việt", GameSettings.ShowTranslation, v => GameSettings.ShowTranslation = v);
            Toggle(ref y, "KI-Nachfragen", "Câu hỏi tiếp bằng KI · " + AiConfig.Load().label, GameSettings.AiFollowUps, v => GameSettings.AiFollowUps = v);
            Toggle(ref y, "Vorlesen" + (VoiceOver.Available ? " (macOS-Stimmen)" : " (nur macOS)"), "Nhân vật đọc to tiếng Đức", GameSettings.ReadAloud, v => GameSettings.ReadAloud = v);
            Toggle(ref y, "Weniger Kamerabewegung", "Giảm chuyển động camera", GameSettings.ReduceMotion, v => GameSettings.ReduceMotion = v);
        }

        static string QualityName(string name) =>
            name.IndexOf("mobile", StringComparison.OrdinalIgnoreCase) >= 0 ? "Leicht (schneller)" : name.IndexOf("pc", StringComparison.OrdinalIgnoreCase) >= 0 ? "Hoch (schöner)" : name;

        void Toggle(ref float y, string de, string vi, bool on, Action<bool> set)
        {
            Row(settingsBody, ref y, de, vi, new[]
            {
                ("An", "bật", on, true, (Action)(() => { set(true); BuildSettingsBody(); })),
                ("Aus", "tắt", !on, true, (Action)(() => { set(false); BuildSettingsBody(); })),
            });
        }

        void Row(RectTransform parent, ref float y, string de, string vi, (string de, string vi, bool selected, bool enabled, Action action)[] options)
        {
            Text label = Label(parent, 24, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, Vector2.zero);
            label.text = de + Vi("\n<size=17><color=#9aa4b5>" + vi + "</color></size>");
            RectTransform lr = label.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(0, 1);
            lr.pivot = new Vector2(0, 1);
            lr.anchoredPosition = new Vector2(0, y);
            lr.sizeDelta = new Vector2(360, 70);
            bool longText = options.Any(o => o.de.Length > 26);
            float x = 380;
            float width = (1240 - 380 - 12 * (options.Length - 1)) / (float)options.Length;
            foreach ((string ode, string ovi, bool selected, bool enabled, Action action) in options)
            {
                Action act = action;
                Color fill = selected ? ButtonColor : enabled ? ButtonIdle : ButtonOff;
                Color ink = selected ? new Color(0.12f, 0.12f, 0.16f) : enabled ? Color.white : new Color(0.55f, 0.57f, 0.62f);
                Button b = MakeButton(parent, ode, Vi(ovi), () => act?.Invoke(), longText ? 16 : 19, fill, ink);
                b.interactable = enabled;
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0, 1);
                rt.anchoredPosition = new Vector2(x, y);
                rt.sizeDelta = new Vector2(width, longText ? 76 : 66);
                x += width + 12;
            }

            y -= 78;
        }

        // ---------- building ----------

        void BuildScreens()
        {
            var root = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = viewCamera;
            canvas.planeDistance = 1f;
            scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            BuildGameUi(root.transform);

            // title screen
            titleUi = Group(root.transform, "Title");
            RectTransform titlePanel = Panel(titleUi.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(600, 660), PanelColor);
            Text title = Label(titlePanel, 66, FontStyle.Bold, Accent, TextAnchor.UpperLeft, new Vector2(40, 36));
            title.text = Brand.Name.ToUpperInvariant();
            Text sub = Label(titlePanel, 24, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(40, 210));
            sub.text = "Live-Podcast: Sprich vor Publikum\n<size=19><color=#9aa4b5>Podcast trực tiếp: nói trước khán giả</color></size>";
            float by = -330;
            foreach ((string de, string vi, Action action) in new (string, string, Action)[]
            {
                ("Spielen", "Chơi", () => ShowScreen(MenuScreen.Mode)),
                ("Einstellungen", "Cài đặt", () => { settingsReturn = MenuScreen.Title; ShowScreen(MenuScreen.Settings); }),
                ("Beenden", "Thoát", Quit),
            })
            {
                Button b = MakeButton(titlePanel, de, vi, () => action(), 28);
                Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, by), new Vector2(420, 70));
                by -= 84;
            }

            Text note = Label(titlePanel, 16, FontStyle.Italic, new Color(0.62f, 0.66f, 0.74f), TextAnchor.LowerLeft, new Vector2(40, 22));
            note.text = "Offline-Übung. KI-Nachfragen laufen über Ollama auf diesem Computer.";

            // mode screen
            modeUi = Group(root.transform, "Mode");
            RectTransform modePanel = Panel(modeUi.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1340, 680), PanelColor);
            Text modeTitle = Label(modePanel, 46, FontStyle.Bold, Accent, TextAnchor.UpperLeft, new Vector2(50, 30));
            modeTitle.text = "Spiel einrichten";
            modeBody = Body(modePanel, new Vector2(50, -120));
            Button back = MakeButton(modePanel, "Zurück", "Quay lại", () => ShowScreen(MenuScreen.Title), 26);
            Place((RectTransform)back.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 34), new Vector2(300, 70));
            Button start = MakeButton(modePanel, "Show starten", "Bắt đầu", StartShow, 30);
            Place((RectTransform)start.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-50, 34), new Vector2(380, 80));

            // settings screen
            settingsUi = Group(root.transform, "Settings");
            RectTransform settingsPanel = Panel(settingsUi.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1340, 880), PanelColor);
            Text settingsTitle = Label(settingsPanel, 46, FontStyle.Bold, Accent, TextAnchor.UpperLeft, new Vector2(50, 30));
            settingsTitle.text = "Einstellungen";
            settingsBody = Body(settingsPanel, new Vector2(50, -110));
            Button reset = MakeButton(settingsPanel, "Zurücksetzen", "Mặc định", () => { GameSettings.ResetToDefaults(); ShowScreen(MenuScreen.Settings); }, 24);
            Place((RectTransform)reset.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 30), new Vector2(300, 66));
            Button done = MakeButton(settingsPanel, "Zurück", "Quay lại", () => ShowScreen(settingsReturn), 28);
            Place((RectTransform)done.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-50, 30), new Vector2(320, 72));

            // pause menu
            pauseUi = Group(root.transform, "Pause");
            RectTransform pausePanel = Panel(pauseUi.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 420), PanelColor);
            Text pauseTitle = Label(pausePanel, 40, FontStyle.Bold, Accent, TextAnchor.UpperCenter, new Vector2(20, 26));
            pauseTitle.text = "Pause";
            float py = -100;
            foreach ((string de, string vi, Action action) in new (string, string, Action)[]
            {
                ("Weiter", "Tiếp tục", () => ShowScreen(MenuScreen.Playing)),
                ("Einstellungen", "Cài đặt", () => { settingsReturn = MenuScreen.Paused; ShowScreen(MenuScreen.Settings); }),
                ("Hauptmenü", "Menu chính", () => { voice.Stop(); show = null; ShowScreen(MenuScreen.Title); }),
            })
            {
                Button b = MakeButton(pausePanel, de, vi, () => action(), 26);
                Place((RectTransform)b.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, py), new Vector2(380, 70));
                py -= 86;
            }
        }

        void BuildGameUi(Transform root)
        {
            gameUi = Group(root, "Show");
            RectTransform top = Panel(gameUi.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(820, 92), new Color(0.07f, 0.09f, 0.13f, 0.82f));
            header = Label(top, 22, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(16, 10));

            RectTransform statusBox = Panel(gameUi.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(420, 44), new Color(0.07f, 0.09f, 0.13f, 0.82f));
            status = Label(statusBox, 17, FontStyle.Normal, new Color(0.75f, 0.85f, 1f), TextAnchor.MiddleLeft, new Vector2(14, 6));

            RectTransform log = Panel(gameUi.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -82), new Vector2(360, 300), new Color(0.07f, 0.09f, 0.13f, 0.5f));
            logPanel = log.gameObject;
            transcript = Label(log, 16, FontStyle.Normal, new Color(0.88f, 0.9f, 0.95f), TextAnchor.LowerLeft, new Vector2(14, 10));

            Button menuButton = MakeButton(gameUi.transform, "Menü (Esc)", null, () => ShowScreen(MenuScreen.Paused), 18);
            Place((RectTransform)menuButton.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(860, -24), new Vector2(160, 44));

            RectTransform dialog = Panel(gameUi.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(1180, 196), new Color(0.98f, 0.96f, 0.91f, 0.96f));
            dialogPanel = dialog.gameObject;
            speaker = Label(dialog, 20, FontStyle.Bold, new Color(0.62f, 0.27f, 0.2f), TextAnchor.UpperLeft, new Vector2(22, 12));
            lineDe = Label(dialog, 30, FontStyle.Normal, new Color(0.1f, 0.13f, 0.18f), TextAnchor.UpperLeft, new Vector2(22, 44));
            lineVi = Label(dialog, 19, FontStyle.Italic, new Color(0.38f, 0.42f, 0.5f), TextAnchor.LowerLeft, new Vector2(22, 14));

            var choicesGo = new GameObject("Choices", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            choicesGo.transform.SetParent(gameUi.transform, false);
            choices = (RectTransform)choicesGo.transform;
            Place(choices, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1180, 80));
            var layout = choicesGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;

            answerRow = new GameObject("Answer", typeof(RectTransform));
            answerRow.transform.SetParent(gameUi.transform, false);
            Place((RectTransform)answerRow.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(1180, 74));
            input = InputBox(answerRow.transform, new Vector2(-195, 0), new Vector2(770, 64));
            micButton = MakeButton(answerRow.transform, "● Sprechen", null, ToggleMicrophone, 20, new Color(0.2f, 0.24f, 0.32f), Color.white);
            Place((RectTransform)micButton.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(290, 0), new Vector2(148, 64));
            micLabel = micButton.GetComponentInChildren<Text>();
            input.onSubmit.AddListener(SubmitAnswer);
            Button send = MakeButton(answerRow.transform, "Antworten", null, () => SubmitAnswer(input.text));
            Place((RectTransform)send.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(485, 0), new Vector2(210, 64));
            hint = Label((RectTransform)answerRow.transform, 16, FontStyle.Italic, new Color(1f, 0.85f, 0.6f), TextAnchor.LowerLeft, new Vector2(4, -26));

            RectTransform fb = Panel(gameUi.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1100, 600), new Color(0.07f, 0.09f, 0.13f, 1f));
            feedbackPanel = fb.gameObject;
            Text fbTitle = Label(fb, 34, FontStyle.Bold, Accent, TextAnchor.UpperLeft, new Vector2(32, 24));
            fbTitle.text = "Feedback zu deinem Auftritt · Nhận xét";
            feedbackText = Label(fb, 21, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(32, 84));
            Button again = MakeButton(fb, "Neue Show", "Chơi lại", StartShow);
            Place((RectTransform)again.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(240, 64));
            Button toMenu = MakeButton(fb, "Hauptmenü", "Menu chính", () => { voice.Stop(); show = null; ShowScreen(MenuScreen.Title); });
            Place((RectTransform)toMenu.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-300, 40), new Vector2(240, 64));
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static GameObject Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return go;
        }

        static RectTransform Body(RectTransform parent, Vector2 topLeft)
        {
            var go = new GameObject("Body", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = new Vector2(1240, 560);
            return rt;
        }

        static void Clear(Transform parent)
        {
            foreach (Transform child in parent.Cast<Transform>().ToList())
            {
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        void AddChoice(Transform parent, string de, string vi, UnityEngine.Events.UnityAction action, bool small = false)
        {
            Button b = MakeButton(parent, de, string.IsNullOrEmpty(vi) ? null : vi, action, small ? 18 : 20);
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = 76;
        }

        static RectTransform Panel(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var rt = (RectTransform)go.transform;
            Place(rt, anchor, pivot, pos, size);
            return rt;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Text Label(RectTransform parent, int size, FontStyle style, Color color, TextAnchor align, Vector2 inset)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset.x, inset.y);
            rt.offsetMax = new Vector2(-inset.x, -inset.y);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        Button MakeButton(Transform parent, string de, string vi, UnityEngine.Events.UnityAction action, int size = 22, Color? fill = null, Color? textColor = null)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = fill ?? ButtonColor;
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(action);
            Color ink = textColor ?? new Color(0.12f, 0.12f, 0.16f);
            Text t = Label((RectTransform)go.transform, size, FontStyle.Bold, ink, TextAnchor.MiddleCenter, new Vector2(10, 4));
            string viColor = ink.grayscale > 0.5f ? "#c9ced8" : "#5b4a2a";
            t.text = string.IsNullOrEmpty(vi) ? de : de + "\n<size=" + (size - 6) + "><color=" + viColor + ">" + vi + "</color></size>";
            return button;
        }

        InputField InputBox(Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = Color.white;
            Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var field = go.GetComponent<InputField>();
            Text text = Label((RectTransform)go.transform, 24, FontStyle.Normal, new Color(0.1f, 0.1f, 0.15f), TextAnchor.MiddleLeft, new Vector2(16, 6));
            text.supportRichText = false;
            Text placeholder = Label((RectTransform)go.transform, 22, FontStyle.Italic, new Color(0.5f, 0.5f, 0.55f), TextAnchor.MiddleLeft, new Vector2(16, 6));
            placeholder.text = "Deine Antwort auf Deutsch …";
            field.textComponent = text;
            field.placeholder = placeholder;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }
    }
}
