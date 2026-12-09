using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Whisper;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// Checks the offline speech recognition without a person at the microphone: a German sentence spoken by a macOS voice
    /// is turned into a 16 kHz recording and transcribed with the same Whisper model the game uses.
    /// </summary>
    public static class SpeechCheck
    {
        const string Sentence = "Am ersten Tag war ich sehr nervös, aber eine Nachbarin hat mir den Weg zum Bus gezeigt.";

        public static void Run()
        {
            string folder = Path.Combine(Path.GetTempPath(), "onair-speech-check");
            Directory.CreateDirectory(folder);
            string text = Path.Combine(folder, "sentence.txt"), wav = Path.Combine(folder, "sentence.wav");
            File.WriteAllText(text, Sentence);
            using (Process say = Process.Start(new ProcessStartInfo("/usr/bin/say", "-v \"Reed (German (Germany))\" -f \"" + text + "\" -o \"" + wav + "\" --file-format=WAVE --data-format=LEI16@16000") { UseShellExecute = false }))
                say.WaitForExit(20000);

            float[] samples = ReadPcm16(wav, out int frequency);
            string model = Path.Combine(Application.streamingAssetsPath, "Whisper/ggml-base-q5_1.bin");
            var watch = Stopwatch.StartNew();
            WhisperWrapper whisper = WhisperWrapper.InitFromFile(model);
            long load = watch.ElapsedMilliseconds;
            WhisperParams param = WhisperParams.GetDefaultParams();
            param.Language = "de";
            WhisperResult result = whisper.GetText(samples, frequency, 1, param);
            UnityEngine.Debug.Log("[SpeechCheck] said: " + Sentence);
            UnityEngine.Debug.Log("[SpeechCheck] heard: " + result.Result.Trim() + "  (load " + load + " ms, total " + watch.ElapsedMilliseconds + " ms, " + (samples.Length / (float)frequency).ToString("F1") + " s audio)");
        }

        /// <summary>Reads a mono 16-bit PCM WAV (the format the macOS voice writes) into floats.</summary>
        static float[] ReadPcm16(string path, out int frequency)
        {
            byte[] bytes = File.ReadAllBytes(path);
            frequency = BitConverter.ToInt32(bytes, 24);
            int pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(bytes, pos, 4);
                int size = BitConverter.ToInt32(bytes, pos + 4);
                if (id == "data")
                {
                    var samples = new float[size / 2];
                    for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, pos + 8 + i * 2) / 32768f;
                    return samples;
                }

                pos += 8 + size + (size & 1);
            }

            throw new InvalidDataException("no data chunk in " + path);
        }
    }
}
