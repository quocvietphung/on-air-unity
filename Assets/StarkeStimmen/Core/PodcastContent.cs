using System;
using System.Linq;

namespace StarkeStimmen.Core
{
    /// <summary>A line in German (what is spoken) and a Vietnamese help translation shown under it.</summary>
    public sealed class Line
    {
        public readonly string De;
        public readonly string Vi;

        public Line(string de, string vi)
        {
            De = de;
            Vi = vi;
        }
    }

    /// <summary>A person in the live audience. Id matches the character file in Assets/Art/Characters/MPFB.</summary>
    public sealed class Guest
    {
        public readonly string Id;
        public readonly string Name;
        public readonly Line Role;

        public Guest(string id, string name, Line role)
        {
            Id = id;
            Name = name;
            Role = role;
        }
    }

    /// <summary>The podcast topic: the host's intro (spoken by the MC) and the first interview question.</summary>
    public sealed class Topic
    {
        public readonly string Id;
        public readonly Line Title;
        public readonly Line HostIntro;
        public readonly Line FirstQuestion;

        public Topic(string id, Line title, Line hostIntro, Line firstQuestion)
        {
            Id = id;
            Title = title;
            HostIntro = hostIntro;
            FirstQuestion = firstQuestion;
        }
    }

    public sealed class AudienceQuestion
    {
        public readonly string Id;
        public readonly Line Text;

        public AudienceQuestion(string id, Line text)
        {
            Id = id;
            Text = text;
        }
    }

    /// <summary>A follow-up the asker picks when the host's answer contains one of the keywords (lower case, German stems).</summary>
    public sealed class FollowUp
    {
        public readonly string[] Keywords;
        public readonly Line Text;

        public FollowUp(string[] keywords, Line text)
        {
            Keywords = keywords;
            Text = text;
        }
    }

    public sealed class IncidentChoice
    {
        public readonly string Id;
        public readonly Line Label;
        public readonly bool Good;
        public readonly Line Reaction;
        public readonly Line Consequence;

        public IncidentChoice(string id, Line label, bool good, Line reaction, Line consequence)
        {
            Id = id;
            Label = label;
            Good = good;
            Reaction = reaction;
            Consequence = consequence;
        }
    }

    /// <summary>Something that happens during the show: someone cuts in, or asks a private question.</summary>
    public sealed class Incident
    {
        public readonly string Id;
        public readonly string SpeakerId;
        public readonly Line Text;
        public readonly Line Prompt;
        public readonly IncidentChoice[] Choices;

        public Incident(string id, string speakerId, Line text, Line prompt, IncidentChoice[] choices)
        {
            Id = id;
            SpeakerId = speakerId;
            Text = text;
            Prompt = prompt;
            Choices = choices;
        }
    }

    /// <summary>
    /// Everything the live podcast needs: topics, the audience, their questions in German, follow-ups and incidents.
    /// Original content written for this game; no third-party question list is used.
    /// </summary>
    public sealed class PodcastContent
    {
        public Topic[] Topics;
        /// <summary>The MC who interviews the player (an MPFB character on stage).</summary>
        public Guest Host;
        /// <summary>The player's own body on stage, the guest of the show.</summary>
        public string PlayerCharacterId;
        /// <summary>Interview questions after the topic's first one, asked by the MC one at a time.</summary>
        public Line[] HostQuestions;
        public Line HostToAudience;
        public Line HostClosingQuestion;
        public Line HostGoodbye;
        public Guest[] Audience;
        public AudienceQuestion[] Questions;
        public FollowUp[] FollowUps;
        public Line DefaultFollowUp;
        public Line ShortFollowUp;
        public Line[] Thanks;
        public Incident[] Incidents;

        /// <summary>A smaller audience: the people of the incidents always stay, the rest fill up in seat order.</summary>
        public PodcastContent WithAudience(int count)
        {
            if (count >= Audience.Length) return this;
            var keep = Audience.Where(g => Incidents.Any(i => i.SpeakerId == g.Id)).ToList();
            keep.AddRange(Audience.Where(g => !keep.Contains(g)).Take(Math.Max(0, count - keep.Count)));
            var copy = (PodcastContent)MemberwiseClone();
            copy.Audience = Audience.Where(keep.Contains).ToArray();
            return copy;
        }

        public static PodcastContent Default()
        {
            return new PodcastContent
            {
                Topics = new[]
                {
                    new Topic("arrive", new Line("Neu in der Stadt: Was hilft beim Ankommen?", "Mới đến thành phố: điều gì giúp mình hòa nhập?"),
                        new Line("Herzlich willkommen bei " + Brand.Show + "! Heute geht es ums Ankommen in einer neuen Stadt, und ich habe einen besonderen Gast hier.", "Chào mừng đến " + Brand.Show + "! Hôm nay nói về việc hòa nhập ở thành phố mới, và tôi có một khách mời đặc biệt."),
                        new Line("Stellen Sie sich doch kurz vor: Wie war Ihr erster Tag in der neuen Stadt?", "Bạn giới thiệu ngắn về mình nhé: ngày đầu tiên ở thành phố mới của bạn thế nào?")),
                    new Topic("training", new Line("Ausbildung oder Studium: Wie entscheide ich mich?", "Học nghề hay đại học: mình chọn thế nào?"),
                        new Line("Hallo und willkommen! Unser Thema heute: Ausbildung oder Studium. Mein Gast hat sich diese Frage selbst gestellt.", "Xin chào! Chủ đề hôm nay: học nghề hay đại học. Khách mời của tôi cũng từng tự hỏi điều này."),
                        new Line("Erzählen Sie uns zuerst: Vor welcher Entscheidung standen Sie?", "Trước hết bạn kể cho chúng tôi: bạn đã đứng trước quyết định nào?")),
                    new Topic("volunteer", new Line("Ehrenamt: Wie finde ich meinen Platz?", "Tình nguyện: mình tìm chỗ đứng thế nào?"),
                        new Line("Schön, dass Sie zuhören! Heute sprechen wir über das Ehrenamt, mit einem Gast, der es ausprobiert hat.", "Rất vui vì bạn lắng nghe! Hôm nay nói về tình nguyện cùng một khách mời đã thử làm."),
                        new Line("Wie sind Sie zum Ehrenamt gekommen?", "Bạn đã đến với công việc tình nguyện như thế nào?")),
                },
                Host = new Guest("Mira_Falk", "Mira", new Line("Moderatorin", "người dẫn chương trình")),
                PlayerCharacterId = "Kaelen_Voss",
                HostQuestions = new[]
                {
                    new Line("Was war dabei am schwierigsten für Sie?", "Điều gì khó nhất với bạn trong chuyện này?"),
                    new Line("Wer oder was hat Ihnen am meisten geholfen?", "Ai hoặc điều gì đã giúp bạn nhiều nhất?"),
                },
                HostToAudience = new Line("Vielen Dank für das Gespräch! Und jetzt sind Sie dran, liebes Publikum: Wer hat eine Frage an unseren Gast?", "Cảm ơn cuộc trò chuyện! Giờ đến lượt khán giả: ai có câu hỏi cho khách mời?"),
                HostClosingQuestion = new Line("Zum Schluss: Was möchten Sie unseren Zuhörerinnen und Zuhörern mitgeben?", "Cuối cùng: bạn muốn gửi gắm gì đến thính giả?"),
                HostGoodbye = new Line("Danke an unseren Gast und an Sie alle. Das war " + Brand.Show + "!", "Cảm ơn khách mời và tất cả các bạn. Đó là " + Brand.Show + "!"),
                Audience = new[]
                {
                    new Guest("Orrin_Vale", "Orrin", new Line("Student", "sinh viên")),
                    new Guest("Isolde_Brandt", "Isolde", new Line("Lehrerin", "giáo viên")),
                    new Guest("Tilda_Rowe", "Tilda", new Line("neu in der Stadt", "mới đến thành phố")),
                    new Guest("Gerrit_Halvard", "Gerrit", new Line("Nachbar aus dem Viertel", "hàng xóm trong khu")),
                    new Guest("Villager_Bertil", "Bertil", new Line("Rentner", "người về hưu")),
                    new Guest("Villager_Hanne", "Hanne", new Line("Mutter von zwei Kindern", "mẹ của hai con")),
                    new Guest("Villager_Hob", "Hob", new Line("Koch", "đầu bếp")),
                    new Guest("Villager_Ilse", "Ilse", new Line("Sozialarbeiterin", "nhân viên xã hội")),
                    new Guest("Villager_Jorn", "Jorn", new Line("Schüler", "học sinh")),
                    new Guest("Villager_Liesl", "Liesl", new Line("Pflegekraft", "điều dưỡng")),
                    new Guest("Villager_Pim", "Pim", new Line("Musiker", "nhạc sĩ")),
                    new Guest("Villager_Roswitha", "Roswitha", new Line("Ladenbesitzerin", "chủ cửa hàng")),
                },
                Questions = new[]
                {
                    new AudienceQuestion("start", new Line("Wie haben Sie selbst angefangen?", "Bạn đã bắt đầu như thế nào?")),
                    new AudienceQuestion("hardest", new Line("Was war am Anfang am schwierigsten für Sie?", "Lúc đầu điều gì khó nhất với bạn?")),
                    new AudienceQuestion("example", new Line("Können Sie uns ein konkretes Beispiel erzählen?", "Bạn có thể kể một ví dụ cụ thể không?")),
                    new AudienceQuestion("fear", new Line("Was raten Sie jemandem, der Angst hat, Fragen zu stellen?", "Bạn khuyên gì cho người sợ đặt câu hỏi?")),
                    new AudienceQuestion("language", new Line("Wo bekommt man Hilfe, wenn die Sprache noch schwer ist?", "Khi tiếng còn khó, tìm sự giúp đỡ ở đâu?")),
                    new AudienceQuestion("again", new Line("Was würden Sie heute anders machen?", "Hôm nay bạn sẽ làm khác điều gì?")),
                    new AudienceQuestion("rejection", new Line("Wie gehen Sie mit Absagen um?", "Bạn đối diện với lời từ chối thế nào?")),
                    new AudienceQuestion("family", new Line("Welche Rolle spielt die Familie dabei?", "Gia đình đóng vai trò gì trong chuyện này?")),
                    new AudienceQuestion("first-step", new Line("Was ist ein kleiner erster Schritt, den ich morgen machen kann?", "Một bước nhỏ đầu tiên mình có thể làm ngày mai là gì?")),
                    new AudienceQuestion("people", new Line("Wie findet man Menschen, die einen unterstützen?", "Làm sao tìm được người ủng hộ mình?")),
                },
                FollowUps = new[]
                {
                    new FollowUp(new[] { "angst", "unsicher", "nervös", "mut" }, new Line("Und was hilft Ihnen ganz konkret, wenn die Angst kommt?", "Khi nỗi sợ đến, điều gì giúp bạn một cách cụ thể?")),
                    new FollowUp(new[] { "sprache", "deutsch", "kurs", "wort" }, new Line("Wie haben Sie Ihr Deutsch im Alltag geübt?", "Bạn đã luyện tiếng Đức hằng ngày thế nào?")),
                    new FollowUp(new[] { "familie", "mama", "mutter", "eltern", "vater", "kinder" }, new Line("Wie hat Ihre Familie darauf reagiert?", "Gia đình bạn đã phản ứng thế nào?")),
                    new FollowUp(new[] { "arbeit", "job", "ausbildung", "stelle", "bewerb" }, new Line("Wie haben Sie die Stelle gefunden?", "Bạn đã tìm được chỗ làm như thế nào?")),
                    new FollowUp(new[] { "freund", "nachbar", "verein", "gruppe", "leute" }, new Line("Wo haben Sie diese Menschen kennengelernt?", "Bạn đã quen những người đó ở đâu?")),
                    new FollowUp(new[] { "fehler", "absage", "schwer", "problem" }, new Line("Was haben Sie aus dieser schwierigen Zeit gelernt?", "Bạn đã học được gì từ giai đoạn khó khăn đó?")),
                },
                DefaultFollowUp = new Line("Können Sie das an einem Beispiel zeigen?", "Bạn có thể minh họa bằng một ví dụ không?"),
                ShortFollowUp = new Line("Können Sie das bitte etwas genauer erklären?", "Bạn có thể giải thích kỹ hơn một chút không?"),
                Thanks = new[]
                {
                    new Line("Danke, das hilft mir weiter!", "Cảm ơn, điều này giúp tôi nhiều!"),
                    new Line("Vielen Dank für die ehrliche Antwort.", "Cảm ơn câu trả lời chân thành."),
                    new Line("Danke, das nehme ich mit.", "Cảm ơn, tôi sẽ ghi nhớ."),
                },
                Incidents = new[]
                {
                    new Incident("disagree", "Villager_Hob",
                        new Line("Moment mal, das sehe ich ganz anders! So einfach ist das doch nicht.", "Khoan đã, tôi thấy hoàn toàn khác! Chuyện đâu có đơn giản vậy."),
                        new Line("Ein Zuschauer widerspricht dir vor allen. Wie antwortest du?", "Một khán giả phản bác bạn trước mọi người. Bạn trả lời thế nào?"),
                        new[]
                        {
                            new IncidentChoice("ask", new Line("Danke, dass Sie das sagen. Was sehen Sie anders? Das interessiert mich wirklich.", "Cảm ơn anh đã nói. Anh thấy khác ở điểm nào? Tôi thật sự quan tâm."), true,
                                new Line("Na ja, bei mir hat es viel länger gedauert.", "À, với tôi nó mất nhiều thời gian hơn."), new Line("Du nimmst die Kritik auf und fragst nach. So wird aus Widerspruch ein Gespräch.", "Bạn đón nhận phản biện và hỏi lại. Bất đồng trở thành cuộc trò chuyện.")),
                            new IncidentChoice("own", new Line("Sie haben recht, es ist nicht für alle gleich. Ich kann nur von meinem Weg erzählen.", "Anh nói đúng, không phải ai cũng giống nhau. Tôi chỉ có thể kể con đường của mình."), true,
                                new Line("Das ist fair. Danke.", "Công bằng. Cảm ơn."), new Line("Du gibst zu, dass Wege verschieden sind, und bleibst bei deiner Erfahrung.", "Bạn thừa nhận mỗi người mỗi khác và giữ trải nghiệm của mình.")),
                            new IncidentChoice("dismiss", new Line("Doch, so ist es. Nächste Frage.", "Không, đúng là vậy. Câu hỏi tiếp theo."), false,
                                new Line("Hm. Dann eben nicht.", "Hừm. Thôi vậy."), new Line("Das Gespräch endet, und der Zuschauer fühlt sich nicht gehört. Eine Rückfrage wirkt offener.", "Cuộc trò chuyện dừng lại và khán giả thấy không được lắng nghe. Một câu hỏi lại sẽ cởi mở hơn.")),
                        }),
                    new Incident("private", "Villager_Roswitha",
                        new Line("Mal ehrlich: Wie viel verdienen Sie eigentlich mit diesem Podcast?", "Nói thật đi: bạn kiếm được bao nhiêu từ podcast này?"),
                        new Line("Eine private Frage. Wie antwortest du?", "Một câu hỏi riêng tư. Bạn trả lời thế nào?"),
                        new[]
                        {
                            new IncidentChoice("boundary", new Line("Das bleibt privat. Aber ich erzähle gern, wie der Podcast entstanden ist.", "Chuyện đó là riêng tư. Nhưng tôi sẵn lòng kể podcast ra đời thế nào."), true,
                                new Line("Okay, das interessiert mich auch.", "Được, tôi cũng quan tâm chuyện đó."), new Line("Du setzt eine klare Grenze und bietest trotzdem etwas an.", "Bạn đặt ranh giới rõ ràng nhưng vẫn đưa ra điều khác.")),
                            new IncidentChoice("general", new Line("Gute Frage. Über Geld spreche ich nur allgemein: Der Podcast ist ein Ehrenamt.", "Câu hỏi hay. Về tiền tôi chỉ nói chung: podcast là việc tình nguyện."), true,
                                new Line("Ah, das wusste ich nicht. Danke.", "À, tôi không biết. Cảm ơn."), new Line("Du antwortest ruhig und allgemein, ohne Privates preiszugeben.", "Bạn trả lời bình tĩnh và chung chung, không tiết lộ chuyện riêng.")),
                            new IncidentChoice("detail", new Line("Ich verdiene genau so und so viel im Monat ...", "Tôi kiếm được chính xác bấy nhiêu mỗi tháng ..."), false,
                                new Line("Oh, so genau wollte ich es gar nicht wissen.", "Ồ, tôi không cần biết chính xác như vậy."), new Line("Du musst private Zahlen nicht nennen. Eine freundliche Grenze ist hier besser.", "Bạn không cần nói số liệu riêng tư. Một ranh giới thân thiện sẽ tốt hơn.")),
                        }),
                },
            };
        }
    }
}
