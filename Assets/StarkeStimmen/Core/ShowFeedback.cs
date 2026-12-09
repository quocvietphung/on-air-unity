using System;
using System.Linq;

namespace StarkeStimmen.Core
{
    /// <summary>
    /// Feedback after the show, built only from what the player actually said: one thing that worked (quoted), one thing to
    /// try differently (quoted), one phrase to use next time, and plain counts. No scores, no percentages, nothing measured
    /// that was not recorded (no voice, no eye contact, no emotion).
    /// </summary>
    public sealed class ShowFeedback
    {
        static readonly string[] Strong = { "zum beispiel", "danke für die frage", "gute frage", "erstens", "konkret", "ich verstehe", "für mich", "ich habe gelernt" };

        public Line DoneWell;
        public string DoneWellQuote;
        public Line TryDifferently;
        public string TryQuote;
        public Line Phrase;
        public Line Counts;
        public Line IncidentNote;

        public static ShowFeedback Build(PodcastShow show)
        {
            var feedback = new ShowFeedback();
            string[] answers = show.PlayerAnswers.ToArray();
            string strong = answers.FirstOrDefault(a => Strong.Any(s => a.ToLowerInvariant().Contains(s)));
            string longest = answers.OrderByDescending(Words).FirstOrDefault();
            feedback.DoneWellQuote = Short(strong ?? longest ?? "");
            feedback.DoneWell = strong != null
                ? new Line("Du hast deine Antwort klar eingeleitet oder mit einem Beispiel gestützt.", "Bạn đã mở đầu câu trả lời rõ ràng hoặc dùng ví dụ minh họa.")
                : new Line("Hier hast du am ausführlichsten erzählt.", "Ở đây bạn đã kể chi tiết nhất.");

            string shortest = answers.Where(a => !string.Equals(a, strong ?? longest, StringComparison.Ordinal)).OrderBy(Words).FirstOrDefault();
            if (shortest != null && Words(shortest) < 8)
            {
                feedback.TryQuote = Short(shortest);
                feedback.TryDifferently = new Line("Diese Antwort war sehr kurz. Ergänze beim nächsten Mal einen Grund oder ein Beispiel.", "Câu trả lời này rất ngắn. Lần sau hãy thêm lý do hoặc ví dụ.");
            }
            else
            {
                string noExample = answers.FirstOrDefault(a => !a.ToLowerInvariant().Contains("beispiel"));
                feedback.TryQuote = Short(noExample ?? "");
                feedback.TryDifferently = new Line("Hier könntest du mit „Zum Beispiel …“ ein konkretes Erlebnis anschließen.", "Ở đây bạn có thể nối thêm một trải nghiệm cụ thể bằng „Zum Beispiel …“.");
            }

            feedback.Phrase = new Line("„Danke für die Frage. Kurz gesagt: … Ein Beispiel dafür ist …“", "„Cảm ơn câu hỏi. Nói ngắn gọn: … Một ví dụ là …“");
            feedback.Counts = new Line(
                "Du hast " + answers.Length + " Mal geantwortet und " + show.Called.Count + " Personen aus dem Publikum eine Antwort gegeben.",
                "Bạn đã trả lời " + answers.Length + " lần và trả lời " + show.Called.Count + " người trong khán giả.");
            if (show.IncidentResult != null) feedback.IncidentNote = show.IncidentResult.Consequence;
            return feedback;
        }

        static int Words(string text)
        {
            return text.Split(new[] { ' ', '\t', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
        }

        static string Short(string text)
        {
            return text.Length <= 140 ? text : text.Substring(0, 137) + "...";
        }
    }
}
