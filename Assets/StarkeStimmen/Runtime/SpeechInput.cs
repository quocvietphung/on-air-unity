using System;
using UnityEngine;
using Whisper;
using Whisper.Utils;

namespace StarkeStimmen
{
    /// <summary>
    /// Speaking instead of typing: the microphone records only between two clicks, then Whisper (whisper.unity, base q5_1
    /// model in StreamingAssets/Whisper) turns the German speech into text on this computer. The text goes into the answer
    /// box so the player can read and correct it before sending. Nothing is recorded in the background or sent anywhere.
    /// </summary>
    public sealed class SpeechInput : MonoBehaviour
    {
        public WhisperManager whisper;
        public MicrophoneRecord microphone;

        public event Action<string> Transcribed;
        public event Action<string> Failed;

        public bool IsRecording => microphone != null && microphone.IsRecording;
        public bool Busy { get; private set; }
        public bool HasMicrophone => Microphone.devices.Length > 0;
        public bool Ready => whisper != null && microphone != null && HasMicrophone;

        void Awake()
        {
            if (microphone != null) { microphone.OnRecordStop += OnRecordStop; microphone.OnChunkReady += OnChunk; }
        }

        void OnDestroy()
        {
            if (microphone != null) { microphone.OnRecordStop -= OnRecordStop; microphone.OnChunkReady -= OnChunk; }
        }

        /// <summary>Loudness of the last tenth of a second, 0 (silent) to 1, for the pulsing microphone picture.</summary>
        public float Level { get; private set; }

        /// <summary>Seconds since the recording started.</summary>
        public float RecordingSeconds => IsRecording ? Time.realtimeSinceStartup - startedAt : 0f;

        public float MaxSeconds => microphone != null ? microphone.maxLengthSec : 0f;

        float startedAt;

        void OnChunk(AudioChunk chunk)
        {
            double sum = 0;
            foreach (float s in chunk.Data) sum += s * s;
            float rms = chunk.Data.Length > 0 ? Mathf.Sqrt((float)(sum / chunk.Data.Length)) : 0f;
            Level = Mathf.Clamp01(rms * 12f);
        }

        /// <summary>First click starts the microphone, the second stops it and starts the transcription.</summary>
        public void Toggle()
        {
            if (!Ready || Busy) return;
            if (microphone.IsRecording) microphone.StopRecord();
            else { Level = 0f; startedAt = Time.realtimeSinceStartup; microphone.StartRecord(); }
        }

        /// <summary>Stops a running recording and throws it away (the answer was sent or the show ended).</summary>
        public void Cancel()
        {
            if (microphone == null || !microphone.IsRecording) return;
            discard = true;
            microphone.StopRecord();
        }

        bool discard;

        async void OnRecordStop(AudioChunk recorded)
        {
            if (discard) { discard = false; return; }
            Busy = true;
            try
            {
                WhisperResult result = await whisper.GetTextAsync(recorded.Data, recorded.Frequency, recorded.Channels);
                string text = result?.Result?.Trim() ?? "";
                if (text.Length == 0) Failed?.Invoke("Nichts verstanden");
                else Transcribed?.Invoke(text);
            }
            catch (Exception e)
            {
                Failed?.Invoke(e.Message);
            }
            finally
            {
                Busy = false;
            }
        }
    }
}
