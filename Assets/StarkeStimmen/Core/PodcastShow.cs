using System;
using System.Collections.Generic;
using System.Linq;

namespace StarkeStimmen.Core
{
    /// <summary>Which part of the show is running: the podcast interview, the audience questions afterwards, the last word.</summary>
    public enum ShowStage { Briefing, Interview, AudienceQna, Closing, Done }

    /// <summary>What the show waits for: a topic, the player's answer, a reply (AI or script), an incident choice, or nothing (feedback).</summary>
    public enum ShowPhase { ChooseTopic, Answer, WaitingReply, Incident, Feedback }

    public enum Speaker { Host, Audience, Player }

    /// <summary>Like the rank in Arcane Courtyard: easy has two audience questions and no incident, hard has four and a sharper AI.</summary>
    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>What the player picks on the mode screen before the show.</summary>
    public sealed class ShowOptions
    {
        public Difficulty Difficulty = Difficulty.Normal;
        public int AudienceSize = 12;
    }

    public sealed class ShowTurn
    {
        public readonly Speaker Speaker;
        public readonly string SpeakerId;
        public readonly string SpeakerName;
        public readonly Line Text;
        /// <summary>"script", "ai" or "player": shown so an AI line is never passed off as scripted, or the other way round.</summary>
        public readonly string Source;

        public ShowTurn(Speaker speaker, string speakerId, string speakerName, Line text, string source)
        {
            Speaker = speaker;
            SpeakerId = speakerId;
            SpeakerName = speakerName;
            Text = text;
            Source = source;
        }
    }

    /// <summary>What a follow-up needs: who asks, what was asked and what the player answered.</summary>
    public sealed class VoiceRequest
    {
        public string TopicDe;
        public bool FromHost;
        public string AskerName;
        public string AskerRoleDe;
        public string QuestionDe;
        public string AnswerDe;
        public string[] RecentDe;
        /// <summary>Hard difficulty: the AI asks a sharper (still polite) follow-up.</summary>
        public bool Challenging;
    }

    /// <summary>
    /// A live podcast with the player as the guest. The MC interviews the guest about a topic, one question at a time, and may
    /// follow up once on each answer. When the podcast part is over, the audience raises their hands and asks; each asker may
    /// follow up once. One incident happens during the audience questions. The guest has the last word, then feedback quotes
    /// what the guest actually said. Pure C#: no Unity types, so the rules are tested in EditMode.
    /// </summary>
    public sealed class PodcastShow
    {
        public const int HandsRaised = 3;
        public const int IncidentAfter = 2;

        readonly PodcastContent content;
        readonly Random random;
        readonly HashSet<string> usedQuestions = new HashSet<string>();
        int hostQuestionIndex = -1;

        public ShowStage Stage { get; private set; } = ShowStage.Briefing;
        public ShowPhase Phase { get; private set; } = ShowPhase.ChooseTopic;
        public Topic Topic { get; private set; }
        public readonly List<ShowTurn> Transcript = new List<ShowTurn>();
        /// <summary>The player's own sentences, in order (quoted by the feedback).</summary>
        public readonly List<string> PlayerAnswers = new List<string>();
        /// <summary>Audience members who got the word.</summary>
        public readonly List<string> Called = new List<string>();
        public readonly List<Guest> RaisedHands = new List<Guest>();
        public Guest CurrentAsker { get; private set; }
        public Line CurrentQuestion { get; private set; }
        public bool FollowUpAsked { get; private set; }
        public int AudienceQuestionsDone { get; private set; }
        public Incident CurrentIncident { get; private set; }
        public IncidentChoice IncidentResult { get; private set; }
        public ShowFeedback Feedback { get; private set; }
        public PodcastContent Content => content;
        public ShowOptions Options { get; }
        public int AudienceQuestionCount { get; }
        public bool HasIncident { get; }

        public PodcastShow(PodcastContent content, int seed, ShowOptions options = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            Options = options ?? new ShowOptions();
            this.content = content.WithAudience(Options.AudienceSize);
            random = new Random(seed);
            AudienceQuestionCount = Options.Difficulty == Difficulty.Easy ? 2 : Options.Difficulty == Difficulty.Normal ? 3 : 4;
            HasIncident = Options.Difficulty != Difficulty.Easy;
        }

        public bool CurrentAskerIsHost => CurrentAsker != null && CurrentAsker.Id == content.Host.Id;

        public void ChooseTopic(int index)
        {
            Require(ShowPhase.ChooseTopic);
            Topic = content.Topics[index];
            Stage = ShowStage.Interview;
            Say(content.Host, Speaker.Host, Topic.HostIntro);
            Ask(content.Host, Topic.FirstQuestion, followUpAllowed: true);
        }

        /// <summary>
        /// The player answers the current question. Returns the request for a follow-up when one is due (the caller gets the
        /// reply from the AI or the script and passes it to <see cref="ReceiveReply"/>), or null when the show moved on.
        /// </summary>
        public VoiceRequest Answer(string text)
        {
            Require(ShowPhase.Answer);
            string answer = (text ?? "").Trim();
            if (answer.Length == 0) throw new ArgumentException("An answer needs at least one word.", nameof(text));
            PlayerAnswers.Add(answer);
            Transcript.Add(new ShowTurn(Speaker.Player, "player", "Du", new Line(answer, ""), "player"));

            if (Stage == ShowStage.Closing)
            {
                Say(content.Host, Speaker.Host, content.HostGoodbye);
                Stage = ShowStage.Done;
                Phase = ShowPhase.Feedback;
                Feedback = ShowFeedback.Build(this);
                return null;
            }

            if (!FollowUpAsked)
            {
                Phase = ShowPhase.WaitingReply;
                return new VoiceRequest
                {
                    TopicDe = Topic.Title.De,
                    FromHost = CurrentAskerIsHost,
                    AskerName = CurrentAsker.Name,
                    AskerRoleDe = CurrentAsker.Role.De,
                    QuestionDe = CurrentQuestion.De,
                    AnswerDe = answer,
                    RecentDe = Transcript.Skip(Math.Max(0, Transcript.Count - 6)).Select(t => t.SpeakerName + ": " + t.Text.De).ToArray(),
                    Challenging = Options.Difficulty == Difficulty.Hard,
                };
            }

            Advance();
            return null;
        }

        /// <summary>The asker's follow-up (from the AI or the script). The player answers it, then the show moves on.</summary>
        public void ReceiveReply(Line reply, string source)
        {
            Require(ShowPhase.WaitingReply);
            Transcript.Add(new ShowTurn(CurrentAskerIsHost ? Speaker.Host : Speaker.Audience, CurrentAsker.Id, CurrentAsker.Name, reply, source));
            CurrentQuestion = reply;
            FollowUpAsked = true;
            Phase = ShowPhase.Answer;
        }

        public void ResolveIncident(string choiceId)
        {
            Require(ShowPhase.Incident);
            IncidentChoice choice = CurrentIncident.Choices.First(c => c.Id == choiceId);
            IncidentResult = choice;
            PlayerAnswers.Add(choice.Label.De);
            Transcript.Add(new ShowTurn(Speaker.Player, "player", "Du", choice.Label, "player"));
            Guest speaker = GuestById(CurrentIncident.SpeakerId);
            Say(speaker, Speaker.Audience, choice.Reaction);
            NextAudienceQuestionOrClosing();
        }

        void Advance()
        {
            if (Stage == ShowStage.Interview)
            {
                hostQuestionIndex++;
                if (hostQuestionIndex < content.HostQuestions.Length)
                {
                    Ask(content.Host, content.HostQuestions[hostQuestionIndex], followUpAllowed: true);
                    return;
                }

                Stage = ShowStage.AudienceQna;
                Say(content.Host, Speaker.Host, content.HostToAudience);
                NextAudienceQuestionOrClosing();
                return;
            }

            if (Stage == ShowStage.AudienceQna)
            {
                Say(CurrentAsker, Speaker.Audience, content.Thanks[random.Next(content.Thanks.Length)]);
                AudienceQuestionsDone++;
                if (HasIncident && AudienceQuestionsDone == IncidentAfter && CurrentIncident == null)
                {
                    CurrentIncident = content.Incidents[random.Next(content.Incidents.Length)];
                    Guest speaker = GuestById(CurrentIncident.SpeakerId);
                    CurrentAsker = speaker;
                    RaisedHands.Clear();
                    Say(speaker, Speaker.Audience, CurrentIncident.Text);
                    Phase = ShowPhase.Incident;
                    return;
                }

                NextAudienceQuestionOrClosing();
            }
        }

        void NextAudienceQuestionOrClosing()
        {
            RaiseHands();
            if (AudienceQuestionsDone >= AudienceQuestionCount || RaisedHands.Count == 0)
            {
                Stage = ShowStage.Closing;
                RaisedHands.Clear();
                Ask(content.Host, content.HostClosingQuestion, followUpAllowed: false);
                return;
            }

            // The MC gives the word to whoever has waited longest: someone who has not asked yet, in the order the hands went up.
            Guest asker = RaisedHands[0];
            Called.Add(asker.Id);
            Say(content.Host, Speaker.Host, new Line("Bitte, " + asker.Name + "!", "Mời " + asker.Name + "!"));
            AudienceQuestion question = content.Questions.Where(q => !usedQuestions.Contains(q.Id)).OrderBy(_ => random.Next()).First();
            usedQuestions.Add(question.Id);
            Ask(asker, question.Text, followUpAllowed: true);
        }

        void RaiseHands()
        {
            RaisedHands.Clear();
            string incidentSpeaker = CurrentIncident?.SpeakerId;
            IEnumerable<Guest> waiting = content.Audience.Where(g => !Called.Contains(g.Id) && g.Id != incidentSpeaker).OrderBy(_ => random.Next());
            RaisedHands.AddRange(waiting.Take(HandsRaised));
        }

        void Ask(Guest asker, Line question, bool followUpAllowed)
        {
            CurrentAsker = asker;
            CurrentQuestion = question;
            FollowUpAsked = !followUpAllowed;
            Say(asker, asker.Id == content.Host.Id ? Speaker.Host : Speaker.Audience, question);
            Phase = ShowPhase.Answer;
        }

        void Say(Guest who, Speaker speaker, Line text)
        {
            Transcript.Add(new ShowTurn(speaker, who.Id, who.Name, text, "script"));
        }

        Guest GuestById(string id)
        {
            return content.Audience.FirstOrDefault(g => g.Id == id) ?? content.Host;
        }

        void Require(ShowPhase phase)
        {
            if (Phase != phase) throw new InvalidOperationException("The show is at " + Phase + ", not " + phase + ".");
        }
    }
}
