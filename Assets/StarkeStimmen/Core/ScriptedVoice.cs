using System;
using System.Linq;

namespace StarkeStimmen.Core
{
    /// <summary>
    /// The follow-up without AI: a very short answer gets "please explain", an answer that mentions a known theme gets that
    /// theme's question, anything else gets "show it with an example". Always works offline and is labelled as a script.
    /// </summary>
    public static class ScriptedVoice
    {
        public const int ShortAnswerWords = 5;

        public static Line Reply(PodcastContent content, VoiceRequest request)
        {
            string answer = (request.AnswerDe ?? "").ToLowerInvariant();
            int words = answer.Split(new[] { ' ', '\t', '\n', ',', '.', '!', '?' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (words < ShortAnswerWords) return content.ShortFollowUp;
            FollowUp match = content.FollowUps.FirstOrDefault(f => f.Keywords.Any(k => answer.Contains(k)));
            return match != null ? match.Text : content.DefaultFollowUp;
        }
    }

    /// <summary>
    /// The instructions for the optional AI follow-up: one short question in German that relates to what the guest just said.
    /// Same rules as the web game: one question at a time, no ratings or percentages, nothing private, fiction only.
    /// </summary>
    public static class VoicePrompt
    {
        public static string System(VoiceRequest request)
        {
            string who = request.FromHost
                ? "Du bist " + request.AskerName + ", die Moderatorin des Live-Podcasts „" + Brand.Show + "“. Du interviewst einen Gast."
                : "Du bist " + request.AskerName + " (" + request.AskerRoleDe + ") im Publikum des Live-Podcasts „" + Brand.Show + "“. Du hast dem Gast gerade eine Frage gestellt.";
            return string.Join("\n", new[]
            {
                who,
                "Thema der Sendung: " + request.TopicDe + ".",
                "Antworte nur auf Deutsch, in einfachen Worten, mit höchstens zwei kurzen Sätzen.",
                "Sprich den Gast immer mit „Sie“ an und schreibe korrektes, natürliches Deutsch.",
                "Stelle genau eine Nachfrage, die sich auf das bezieht, was der Gast gerade gesagt hat.",
                request.Challenging ? "Die Nachfrage darf etwas kritischer sein und den Gast fordern, bleibt aber höflich." : "Die Nachfrage ist offen und ermutigend.",
                "Keine Bewertung, keine Noten, keine Prozentwerte. Frage nicht nach privaten Daten wie Adresse, Gesundheit oder Geld.",
                "Bleib freundlich und respektvoll. Das ist ein Übungsspiel, alles ist erfunden.",
            });
        }

        public static string User(VoiceRequest request)
        {
            return string.Join("\n", new[]
            {
                "Bisheriges Gespräch:",
                string.Join("\n", request.RecentDe ?? new string[0]),
                "",
                "Deine Frage war: " + request.QuestionDe,
                "Antwort des Gastes: " + request.AnswerDe,
                "Deine Nachfrage:",
            });
        }
    }
}
