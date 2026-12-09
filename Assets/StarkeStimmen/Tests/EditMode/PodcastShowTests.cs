using System.Linq;
using NUnit.Framework;
using StarkeStimmen.Core;

namespace StarkeStimmen.Tests
{
    public sealed class PodcastShowTests
    {
        static PodcastShow NewShow(int seed = 7)
        {
            var show = new PodcastShow(PodcastContent.Default(), seed);
            show.ChooseTopic(0);
            return show;
        }

        /// <summary>Answers until the show waits for something else, using the script for every follow-up.</summary>
        static void AnswerAll(PodcastShow show, string text)
        {
            while (show.Phase == ShowPhase.Answer || show.Phase == ShowPhase.WaitingReply)
            {
                if (show.Phase == ShowPhase.WaitingReply) break;
                VoiceRequest request = show.Answer(text);
                if (request != null) show.ReceiveReply(ScriptedVoice.Reply(show.Content, request), "script");
                if (show.Stage == ShowStage.Done) return;
            }
        }

        [Test]
        public void TheHostInterviewsTheGuestFirst()
        {
            PodcastShow show = NewShow();
            Assert.AreEqual(ShowStage.Interview, show.Stage);
            Assert.AreEqual(ShowPhase.Answer, show.Phase);
            Assert.IsTrue(show.CurrentAskerIsHost);
            Assert.AreEqual(show.Content.Topics[0].FirstQuestion.De, show.CurrentQuestion.De);
            Assert.IsEmpty(show.RaisedHands, "nobody in the audience raises a hand during the podcast part");
        }

        [Test]
        public void EveryAnswerGetsAtMostOneFollowUp()
        {
            PodcastShow show = NewShow();
            VoiceRequest request = show.Answer("Am ersten Tag hatte ich Angst, aber meine Nachbarin hat mir den Weg gezeigt.");
            Assert.IsNotNull(request);
            Assert.IsTrue(request.FromHost);
            Assert.AreEqual(ShowPhase.WaitingReply, show.Phase);
            show.ReceiveReply(ScriptedVoice.Reply(show.Content, request), "script");
            Assert.AreEqual(ShowPhase.Answer, show.Phase);
            Assert.IsNull(show.Answer("Ich habe tief durchgeatmet und einfach gefragt."), "the answer to a follow-up moves the show on");
        }

        [Test]
        public void TheAudienceAsksOnlyAfterThePodcastPart()
        {
            PodcastShow show = NewShow();
            for (int i = 0; i < 1 + show.Content.HostQuestions.Length; i++)
            {
                Assert.AreEqual(ShowStage.Interview, show.Stage);
                VoiceRequest request = show.Answer("Für mich war wichtig, dass ich zum Beispiel jeden Tag kleine Schritte gemacht habe.");
                show.ReceiveReply(ScriptedVoice.Reply(show.Content, request), "script");
                show.Answer("Meine Familie hat mich dabei sehr unterstützt.");
            }

            Assert.AreEqual(ShowStage.AudienceQna, show.Stage);
            Assert.IsFalse(show.CurrentAskerIsHost);
            Assert.AreEqual(PodcastShow.HandsRaised, show.RaisedHands.Count);
            Assert.AreEqual(show.RaisedHands[0].Id, show.CurrentAsker.Id, "the host gives the word to the first raised hand");
            Assert.IsTrue(show.Transcript.Any(t => t.Text.De == show.Content.HostToAudience.De));
        }

        [Test]
        public void AFullShowHasAnIncidentAClosingAndQuotedFeedback()
        {
            PodcastShow show = NewShow();
            int guard = 0;
            while (show.Stage != ShowStage.Done && guard++ < 50)
            {
                if (show.Phase == ShowPhase.Incident)
                {
                    Assert.GreaterOrEqual(show.CurrentIncident.Choices.Count(c => c.Good), 2, "every incident has at least two good resolutions");
                    show.ResolveIncident(show.CurrentIncident.Choices.First(c => c.Good).Id);
                    continue;
                }

                VoiceRequest request = show.Answer(guard % 3 == 0 ? "Ja." : "Danke für die Frage. Zum Beispiel habe ich mich in einem Verein angemeldet.");
                if (request != null) show.ReceiveReply(ScriptedVoice.Reply(show.Content, request), "script");
            }

            Assert.AreEqual(ShowStage.Done, show.Stage);
            Assert.AreEqual(ShowPhase.Feedback, show.Phase);
            Assert.AreEqual(show.AudienceQuestionCount, show.AudienceQuestionsDone);
            Assert.IsNotNull(show.IncidentResult);
            Assert.AreEqual(show.AudienceQuestionCount, show.Called.Distinct().Count(), "each audience question comes from a different person");
            Assert.IsTrue(show.PlayerAnswers.Contains(show.Feedback.DoneWellQuote), "the feedback quotes the player's own words");
            Assert.AreEqual("Ja.", show.Feedback.TryQuote, "the very short answer is the one to improve");
            string all = show.Feedback.DoneWell.De + show.Feedback.TryDifferently.De + show.Feedback.Counts.De;
            StringAssert.DoesNotContain("%", all);
        }

        static void PlayToTheEnd(PodcastShow show)
        {
            for (int guard = 0; guard < 80 && show.Stage != ShowStage.Done; guard++)
            {
                if (show.Phase == ShowPhase.Incident) { show.ResolveIncident(show.CurrentIncident.Choices.First(c => c.Good).Id); continue; }
                VoiceRequest request = show.Answer("Danke für die Frage. Zum Beispiel habe ich jeden Tag geübt.");
                if (request != null) show.ReceiveReply(ScriptedVoice.Reply(show.Content, request), "script");
            }
        }

        [Test]
        public void DifficultyChangesTheAudienceRoundLikeArcanesRanks()
        {
            var easy = new PodcastShow(PodcastContent.Default(), 3, new ShowOptions { Difficulty = Difficulty.Easy });
            easy.ChooseTopic(1);
            PlayToTheEnd(easy);
            Assert.AreEqual(2, easy.AudienceQuestionsDone);
            Assert.IsNull(easy.CurrentIncident, "easy has no incident");

            var hard = new PodcastShow(PodcastContent.Default(), 3, new ShowOptions { Difficulty = Difficulty.Hard });
            hard.ChooseTopic(2);
            Assert.IsTrue(hard.Answer("Ich habe mich einfach gemeldet.").Challenging);
            hard.ReceiveReply(new Line("Warum?", ""), "script");
            PlayToTheEnd(hard);
            Assert.AreEqual(4, hard.AudienceQuestionsDone);
            Assert.IsNotNull(hard.CurrentIncident);
            StringAssert.Contains("kritischer", VoicePrompt.System(new VoiceRequest { AskerName = "Mira", TopicDe = "x", FromHost = true, Challenging = true }));
        }

        [Test]
        public void ASmallAudienceKeepsThePeopleOfTheIncidents()
        {
            var show = new PodcastShow(PodcastContent.Default(), 5, new ShowOptions { AudienceSize = 6, Difficulty = Difficulty.Hard });
            Assert.AreEqual(6, show.Content.Audience.Length);
            foreach (Incident incident in show.Content.Incidents) Assert.IsTrue(show.Content.Audience.Any(g => g.Id == incident.SpeakerId), incident.Id);
            show.ChooseTopic(0);
            PlayToTheEnd(show);
            Assert.AreEqual(ShowStage.Done, show.Stage);
            Assert.IsTrue(show.Called.All(id => show.Content.Audience.Any(g => g.Id == id)), "only people in the hall ask");
        }

        [Test]
        public void TheScriptFollowsUpOnWhatThePlayerSaid()
        {
            PodcastContent content = PodcastContent.Default();
            var request = new VoiceRequest { AnswerDe = "Ich hatte große Angst vor dem ersten Gespräch." };
            Assert.AreEqual(content.FollowUps.First(f => f.Keywords.Contains("angst")).Text.De, ScriptedVoice.Reply(content, request).De);
            request.AnswerDe = "Ja, gut.";
            Assert.AreEqual(content.ShortFollowUp.De, ScriptedVoice.Reply(content, request).De);
            request.AnswerDe = "Ich bin oft in den Park gegangen und habe dort gelesen.";
            Assert.AreEqual(content.DefaultFollowUp.De, ScriptedVoice.Reply(content, request).De);
        }

        [Test]
        public void TheAiPromptAsksForOneGermanFollowUpWithoutRatings()
        {
            PodcastShow show = NewShow();
            VoiceRequest request = show.Answer("Ich habe am Anfang niemanden gekannt.");
            string system = VoicePrompt.System(request);
            StringAssert.Contains("nur auf Deutsch", system);
            StringAssert.Contains("genau eine Nachfrage", system);
            StringAssert.Contains("keine Prozentwerte", system);
            StringAssert.Contains("Ich habe am Anfang niemanden gekannt.", VoicePrompt.User(request));
        }

        [Test]
        public void EveryAudienceMemberAndTheHostHaveACharacterFileName()
        {
            PodcastContent content = PodcastContent.Default();
            Assert.IsFalse(content.Audience.Any(g => g.Id == content.PlayerCharacterId || g.Id == content.Host.Id));
            Assert.GreaterOrEqual(content.Audience.Length, 10);
            Assert.AreEqual(content.Audience.Length, content.Audience.Select(g => g.Id).Distinct().Count());
        }
    }
}
