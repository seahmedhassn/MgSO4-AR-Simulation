#if MGSO4_READY
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MgSO4AR.Tests
{
    using Kind = ProgressAnalysis.Kind;

    /// <summary>My progress: the rules that turn one saved attempt into feedback and suggestions.</summary>
    public class ProgressAnalysisTests
    {
        LanguageScope lang;
        static readonly Dictionary<string, List<StepRecord>> NoSteps = new Dictionary<string, List<StepRecord>>();

        [SetUp] public void SetUp() => lang = new LanguageScope("en");
        [TearDown] public void TearDown() => lang.Dispose();

        static SessionRecord Attempt(string activity, string sid, string time, float score, float max, string details, float duration = 0) =>
            new SessionRecord { Activity = activity, SessionId = sid, Timestamp = time, Score = score, MaxScore = max, Details = details, DurationSec = duration, ParticipantId = "UT-P1" };

        static StepRecord Step(string id, string phase, string title, float points, float max = 10, int attempts = 1) =>
            new StepRecord { StepId = id, Phase = phase, Title = title, Points = points, MaxPoints = max, Attempts = attempts, FirstTryCorrect = points >= max && attempts == 1 };

        /// <summary>Knowledge test answers string: correct letter for every question except those whose index is in wrong.</summary>
        static string Answers(System.Func<int, bool> wrong)
        {
            var quiz = ClinicalContent.Quiz;
            var chars = new char[quiz.Length];
            for (int i = 0; i < quiz.Length; i++)
            {
                int pick = wrong(i) ? (quiz[i].Correct + 1) % quiz[i].Options.Length : quiz[i].Correct;
                chars[i] = (char)('A' + pick);
            }
            return "answers=" + new string(chars);
        }

        static List<ProgressAnalysis.Item> Of(ProgressAnalysis.Result r, Kind k) => r.Of(k).ToList();

        // ---------------------------------------------------------------- weakest part first

        [Test]
        public void Quiz_SuggestsTheWeakestCategoryFirst()
        {
            var quiz = ClinicalContent.Quiz;
            int monitoringMiss = Enumerable.Range(0, quiz.Length).First(i => quiz[i].Topic == "Monitoring");
            var r = Attempt(ProgressHistory.PreTest, "q1", "2026-11-01 09:00:00", 16, 20,
                Answers(i => quiz[i].Topic == "Toxicity" || i == monitoringMiss));

            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, NoSteps);

            var next = Of(a, Kind.Next);
            Assert.That(next.Count, Is.EqualTo(2));
            Assert.That(next[0].Topic, Is.EqualTo(6), "Toxicity -> Learn topic 7. Toxicity: levels and signs");
            Assert.That(next[0].Text, Does.Contain("Toxicity").And.Contain("0 of 3"));
            Assert.That(next[1].Topic, Is.EqualTo(5), "Monitoring -> Learn topic 6. Hourly monitoring");
            Assert.That(a.Parts.Single(p => p.Name == "Toxicity").Percent, Is.EqualTo(0f));
            Assert.That(Of(a, Kind.Gap).Select(g => g.Text), Has.Some.EqualTo("Toxicity: 0 of 3 right."));
        }

        [Test]
        public void PreTest_NeverListsTheMissedQuestions()
        {
            var r = Attempt(ProgressHistory.PreTest, "q1", "2026-11-01 09:00:00", 10, 20, Answers(i => i % 2 == 0));
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, NoSteps);
            Assert.That(a.Items.Select(i => i.Text), Has.None.StartsWith("Missed:"));
        }

        [Test]
        public void Practice_ListsAtMostFiveMissedQuestions()
        {
            var r = Attempt(ProgressHistory.Practice, "q1", "2026-11-01 09:00:00", 10, 20, Answers(i => i < 8));
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, NoSteps);
            Assert.That(a.Items.Count(i => i.Text.StartsWith("Missed:")), Is.EqualTo(5));
        }

        [Test]
        public void Practice_QuestionMissedTwiceInARow_IsMarkedAndSuggestedFirst()
        {
            var prev = Attempt(ProgressHistory.Practice, "q1", "2026-11-01 09:00:00", 19, 20, Answers(i => i == 13));
            var cur = Attempt(ProgressHistory.Practice, "q2", "2026-11-02 09:00:00", 19, 20, Answers(i => i == 13));
            var a = ProgressAnalysis.Analyze(cur, new List<SessionRecord> { prev, cur }, NoSteps);

            Assert.That(Of(a, Kind.Gap).Select(g => g.Text), Has.Some.EndsWith("(also last time)"));
            var next = Of(a, Kind.Next);
            Assert.That(next[0].Text, Does.StartWith("You missed"));
            Assert.That(next[0].Topic, Is.EqualTo(6));
        }

        [Test]
        public void Scenario_WithoutStepRows_NamesTheWeakestPhase()
        {
            var r = Attempt(ProgressHistory.Scenario, "s1", "2026-11-01 09:00:00", 90, 120,
                "Noticing 40/40; Interpreting 10/30; Responding 50/60; Reflecting 20/20");
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, NoSteps);

            Assert.That(a.Parts.Select(p => p.Name), Is.EqualTo(new[] { "Noticing", "Interpreting", "Responding", "Reflecting" }));
            Assert.That(Of(a, Kind.Note).Single().Text, Does.Contain("step results of this attempt are not on this phone"));
            Assert.That(Of(a, Kind.Next).Single().Text, Is.EqualTo("Interpreting was your weakest phase (33%). Read the feedback for its steps again next time."));
            Assert.That(Of(a, Kind.Good).Select(g => g.Text), Has.Some.EqualTo("Full points in: Noticing, Reflecting."));
        }

        [Test]
        public void Scenario_WithStepRows_PointsToTheStepThatLostMostInTheWeakestPhase()
        {
            var r = Attempt(ProgressHistory.Scenario, "s1", "2026-11-01 09:00:00", 49, 60,
                "Noticing 20/20; Interpreting 9/20; Responding 20/20");
            var steps = new Dictionary<string, List<StepRecord>>
            {
                ["s1"] = new List<StepRecord>
                {
                    Step("S01", ScenarioData.Interpreting, "Eclamptic seizure", 7),
                    Step("S02", ScenarioData.Interpreting, "Drug of choice", 2),
                    Step("S03", ScenarioData.Noticing, "Safety checks before MgSO4", 10),
                },
            };
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, steps);

            var weakest = Of(a, Kind.Next).Single(i => i.Text.Contains("weakest phase"));
            Assert.That(weakest.Text, Is.EqualTo("Interpreting was your weakest phase (45%). Start with the step \"Drug of choice\"."));
            Assert.That(weakest.Topic, Is.EqualTo(1), "S02 -> Learn topic 2. Why magnesium sulfate?");
            Assert.That(Of(a, Kind.Note), Is.Empty);
        }

        // ---------------------------------------------------------------- suggestions capped

        [Test]
        public void Scenario_SuggestionsAreCappedAndOnePerLearnTopic_SafetyStepsFirst()
        {
            var r = Attempt(ProgressHistory.Scenario, "s1", "2026-11-01 09:00:00", 40, 100,
                "Noticing 10/40; Interpreting 10/20; Responding 15/30; Reflecting 5/10");
            var steps = new Dictionary<string, List<StepRecord>>
            {
                ["s1"] = new List<StepRecord>
                {
                    Step("S15", ScenarioData.Interpreting, "Interpret the findings", 0),
                    Step("S16", ScenarioData.Responding, "Immediate nursing actions", 0),
                    Step("S04", ScenarioData.Noticing, "Baseline assessment", 0),
                    Step("S02", ScenarioData.Interpreting, "Drug of choice", 10, attempts: 3),
                    Step("S10b", ScenarioData.Responding, "Decontaminate and dispose", 10, attempts: 2),
                    Step("S21", ScenarioData.Reflecting, "Communicate with SBAR", 10, attempts: 4),
                },
            };
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, steps);

            var next = Of(a, Kind.Next);
            Assert.That(next.Count, Is.EqualTo(ProgressAnalysis.MaxSuggestions));
            var topics = next.Where(i => i.Topic >= 0).Select(i => i.Topic).ToList();
            Assert.That(topics, Is.Unique, "one suggestion per Learn topic");
            Assert.That(next.Take(3).Select(i => i.Topic), Is.EqualTo(new[] { 6, 7, 5 }), "missed monitoring and toxicity steps come first");
            Assert.That(next.Take(3).Select(i => i.Text), Has.All.StartWith("Review \""));
            Assert.That(next[3].Text, Does.Contain("Communicate with SBAR").And.Contain("4 tries"));
        }

        // ---------------------------------------------------------------- previous attempt

        [Test]
        public void SecondAttempt_IsComparedWithThePreviousOne()
        {
            var prev = Attempt(ProgressHistory.Scenario, "s1", "2026-11-01 09:00:00", 50, 100, "Noticing 20/40; Interpreting 30/60", 600);
            var other = Attempt(ProgressHistory.Dose, "d1", "2026-11-01 10:00:00", 1, 10, "", 60);
            var cur = Attempt(ProgressHistory.Scenario, "s2", "2026-11-02 09:00:00", 80, 100, "Noticing 40/40; Interpreting 40/60", 300);
            var mine = new List<SessionRecord> { prev, other, cur };

            var a = ProgressAnalysis.Analyze(cur, mine, NoSteps);

            Assert.That(a.Previous, Is.SameAs(prev), "previous attempt of the same activity, not the dose practice in between");
            Assert.That(a.Change, Is.EqualTo(30f).Within(0.001f));
            Assert.That(a.Parts.Single(p => p.Name == "Noticing").PrevPercent, Is.EqualTo(50f).Within(0.001f));
            var good = Of(a, Kind.Good).Select(i => i.Text).ToList();
            Assert.That(good, Has.Some.EqualTo("Faster than last time: 5.0 min, 5.0 min less."));
            Assert.That(good, Has.Some.EqualTo("Better than last time in: Noticing, Interpreting."));
        }

        // ---------------------------------------------------------------- old rows

        [Test]
        public void OldDoseRowWithoutItems_ShowsOnlyTheScoreNote()
        {
            var r = Attempt(ProgressHistory.Dose, "d1", "2026-11-01 09:00:00", 7, 10, "");
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, NoSteps);

            Assert.That(a.Parts, Is.Empty);
            Assert.That(Of(a, Kind.Note).Single().Text, Does.StartWith("This attempt was saved before the app kept results per question"));
            Assert.That(Of(a, Kind.Next), Is.Empty);
        }

        [TestCase(ProgressHistory.Scenario, "")]
        [TestCase(ProgressHistory.Scenario, null)]
        [TestCase(ProgressHistory.PreTest, "")]
        [TestCase(ProgressHistory.Practice, null)]
        [TestCase(ProgressHistory.Dose, "hints_on=1")]
        public void RowsWithEmptyOrUnknownDetails_AreAnalysedWithoutError(string activity, string details)
        {
            var r = Attempt(activity, "x1", "2026-11-01 09:00:00", 5, 10, details);
            var a = ProgressAnalysis.Analyze(r, new List<SessionRecord> { r }, NoSteps);
            Assert.That(a.Parts, Is.Empty);
            Assert.That(a.Items[0].Kind, Is.EqualTo(Kind.Gap), "50% is below the pass mark");
        }

        // ---------------------------------------------------------------- details parsing (ProgressHistory)

        [Test]
        public void QuizAnswers_ReadsLettersAndDashes()
        {
            Assert.That(ProgressHistory.QuizAnswers("answers=AC-B; Basics 1/3"), Is.EqualTo(new[] { 0, 2, -1, 1 }));
            Assert.That(ProgressHistory.QuizAnswers("Basics 1/3"), Is.Null);
            Assert.That(ProgressHistory.QuizAnswers(null), Is.Null);
        }

        [Test]
        public void DoseItems_SkipsNotReachedAndMalformedEntries()
        {
            var items = ProgressHistory.DoseItems("items=0:1,3:2,5:0,6:-,x:1,7");
            Assert.That(items, Is.EqualTo(new List<(int, int)> { (0, 1), (3, 2), (5, 0) }));
            Assert.That(ProgressHistory.DoseItems("items="), Is.Null);
            Assert.That(ProgressHistory.DoseItems(""), Is.Null);
        }

        [Test]
        public void Scores_ReadsNameFractionFields_AndIgnoresKeyValues()
        {
            var s = ProgressHistory.Scores("Noticing 30/40; Interpreting 20.5/30; hints=2; hint_steps=S01|S02; junk; Bad x/y");
            Assert.That(s.Select(x => x.Name), Is.EqualTo(new[] { "Noticing", "Interpreting" }));
            Assert.That(s[1].Score, Is.EqualTo(20.5f));
            Assert.That(s[1].Max, Is.EqualTo(30f));
        }

    }
}
#endif
