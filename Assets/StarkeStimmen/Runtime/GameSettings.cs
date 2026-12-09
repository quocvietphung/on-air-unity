using System;
using StarkeStimmen.Core;
using UnityEngine;

namespace StarkeStimmen
{
    /// <summary>
    /// Player preferences, kept in PlayerPrefs like Arcane Courtyard's GameSettings, so they survive a restart and never touch
    /// the project's configuration assets. The mode choices (topic, difficulty, audience) are remembered too.
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "ss.";

        public static event Action Changed;

        public static float MasterVolume { get => PlayerPrefs.GetFloat(Prefix + "volume", 0.8f); set { Set("volume", Mathf.Clamp01(value)); Apply(); } }

        /// <summary>Index into QualitySettings.names (the project has a light and a full rendering profile).</summary>
        public static int Quality { get => PlayerPrefs.GetInt(Prefix + "quality", QualitySettings.names.Length - 1); set { SetInt("quality", Mathf.Clamp(value, 0, QualitySettings.names.Length - 1)); Apply(); } }

        public static bool Fullscreen { get => GetBool("fullscreen", false); set { SetBool("fullscreen", value); Apply(); } }

        /// <summary>Bigger text and buttons on every screen.</summary>
        public static bool LargeText { get => GetBool("largeText", false); set => SetBool("largeText", value); }

        /// <summary>The Vietnamese help line under every German sentence.</summary>
        public static bool ShowTranslation { get => GetBool("translation", true); set => SetBool("translation", value); }

        /// <summary>AI follow-ups (local Ollama by default). Off: the script asks, and the screen says so.</summary>
        public static bool AiFollowUps { get => GetBool("ai", true); set => SetBool("ai", value); }

        /// <summary>The MC and the audience read their German lines aloud (macOS voices, offline).</summary>
        public static bool ReadAloud { get => GetBool("readAloud", true); set => SetBool("readAloud", value); }

        /// <summary>The camera cuts between the stage and the audience instead of gliding.</summary>
        public static bool ReduceMotion { get => GetBool("reduceMotion", false); set => SetBool("reduceMotion", value); }

        public static Difficulty Difficulty { get => (Difficulty)PlayerPrefs.GetInt(Prefix + "difficulty", (int)Difficulty.Normal); set => SetInt("difficulty", (int)value); }

        public static int AudienceSize { get => PlayerPrefs.GetInt(Prefix + "audience", 12); set => SetInt("audience", value); }

        public static int Topic { get => PlayerPrefs.GetInt(Prefix + "topic", 0); set => SetInt("topic", value); }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            if (QualitySettings.GetQualityLevel() != Quality) QualitySettings.SetQualityLevel(Quality, true);
            if (!Application.isEditor) Screen.fullScreen = Fullscreen;
        }

        public static void ResetToDefaults()
        {
            foreach (string key in new[] { "volume", "quality", "fullscreen", "largeText", "translation", "ai", "readAloud", "reduceMotion", "difficulty", "audience", "topic" })
                PlayerPrefs.DeleteKey(Prefix + key);
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(Prefix + key, fallback ? 1 : 0) != 0;

        static void SetBool(string key, bool value) => SetInt(key, value ? 1 : 0);

        static void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(Prefix + key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static void Set(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
