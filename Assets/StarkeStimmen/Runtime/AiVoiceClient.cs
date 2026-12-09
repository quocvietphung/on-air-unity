using System;
using System.Collections;
using System.IO;
using System.Text;
using StarkeStimmen.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace StarkeStimmen
{
    /// <summary>
    /// Where the optional AI follow-ups come from: any chat-completions endpoint (OpenAI-compatible, Azure OpenAI or a local
    /// server). Nothing is stored in the project: the settings come from environment variables (STARKE_AI_ENDPOINT,
    /// STARKE_AI_KEY, STARKE_AI_MODEL, STARKE_AI_KEY_HEADER) or from ai-config.json in the player's persistent data folder.
    /// Without settings it uses the local Ollama server (http://127.0.0.1:11434, model qwen2.5:7b), which runs on this
    /// computer: nothing leaves the machine. If that is not reachable either, the script answers, and the screen says so.
    /// </summary>
    [Serializable]
    public sealed class AiConfig
    {
        public string endpoint;
        public string apiKey;
        public string apiKeyHeader = "Authorization";
        public string model;
        public string label = "KI";

        public const string OllamaEndpoint = "http://127.0.0.1:11434/v1/chat/completions";
        public const string OllamaModel = "qwen2.5:7b";

        public static AiConfig Load()
        {
            string endpoint = Environment.GetEnvironmentVariable("STARKE_AI_ENDPOINT");
            if (!string.IsNullOrEmpty(endpoint))
            {
                return new AiConfig
                {
                    endpoint = endpoint,
                    apiKey = Environment.GetEnvironmentVariable("STARKE_AI_KEY"),
                    model = Environment.GetEnvironmentVariable("STARKE_AI_MODEL"),
                    apiKeyHeader = Environment.GetEnvironmentVariable("STARKE_AI_KEY_HEADER") ?? "Authorization",
                    label = "KI über " + new Uri(endpoint).Host,
                };
            }

            string file = Path.Combine(Application.persistentDataPath, "ai-config.json");
            if (File.Exists(file))
            {
                AiConfig config = JsonUtility.FromJson<AiConfig>(File.ReadAllText(file));
                if (config != null && !string.IsNullOrEmpty(config.endpoint)) return config;
            }

            string model = Environment.GetEnvironmentVariable("STARKE_AI_MODEL");
            if (string.IsNullOrEmpty(model)) model = OllamaModel;
            return new AiConfig { endpoint = OllamaEndpoint, model = model, label = "Ollama lokal (" + model + ")" };
        }
    }

    public static class AiVoiceClient
    {
        [Serializable] sealed class Message { public string role; public string content; }
        [Serializable] sealed class Request { public string model; public Message[] messages; public float temperature = 0.7f; public int max_tokens = 120; }
        [Serializable] sealed class Choice { public Message message; }
        [Serializable] sealed class Response { public Choice[] choices; }

        /// <summary>A one-token request at the start, so the local model is loaded before the first real follow-up.</summary>
        public static IEnumerator WarmUp(AiConfig config)
        {
            var body = new Request { model = config.model, messages = new[] { new Message { role = "user", content = "Hallo" } }, max_tokens = 1 };
            using (var web = Post(config, body)) yield return web.SendWebRequest();
        }

        static UnityWebRequest Post(AiConfig config, Request body)
        {
            var web = new UnityWebRequest(config.endpoint, "POST");
            web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
            web.downloadHandler = new DownloadHandlerBuffer();
            web.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(config.apiKey))
            {
                bool bearer = string.Equals(config.apiKeyHeader, "Authorization", StringComparison.OrdinalIgnoreCase);
                web.SetRequestHeader(config.apiKeyHeader, bearer ? "Bearer " + config.apiKey : config.apiKey);
            }

            web.timeout = 120;
            return web;
        }

        public static IEnumerator Ask(AiConfig config, VoiceRequest request, Action<string> done, Action<string> fail)
        {
            var body = new Request
            {
                model = config.model,
                messages = new[]
                {
                    new Message { role = "system", content = VoicePrompt.System(request) },
                    new Message { role = "user", content = VoicePrompt.User(request) },
                },
            };

            using (var web = new UnityWebRequest(config.endpoint, "POST"))
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                web.downloadHandler = new DownloadHandlerBuffer();
                web.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(config.apiKey))
                {
                    bool bearer = string.Equals(config.apiKeyHeader, "Authorization", StringComparison.OrdinalIgnoreCase);
                    web.SetRequestHeader(config.apiKeyHeader, bearer ? "Bearer " + config.apiKey : config.apiKey);
                }

                web.timeout = 120;
                yield return web.SendWebRequest();
                if (web.result != UnityWebRequest.Result.Success)
                {
                    fail(web.error);
                    yield break;
                }

                Response response = JsonUtility.FromJson<Response>(web.downloadHandler.text);
                string text = response?.choices != null && response.choices.Length > 0 ? response.choices[0].message?.content : null;
                if (string.IsNullOrWhiteSpace(text)) fail("empty reply");
                else done(text.Trim());
            }
        }
    }
}
