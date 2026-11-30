#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MgSO4AR
{
    /// <summary>
    /// My progress: every rule that turns one saved attempt into feedback, computed on the phone.
    /// Change the rules here. Facts (Good, Gap, Note) are always shown; Next items are the
    /// "next time" suggestions, shown only when Settings > Show suggestions is on. A suggestion
    /// points to a Learn topic (index into ClinicalContent.Cards) and uses only the app's own
    /// content: topic titles, step titles, quiz categories and scores.
    /// </summary>
    public static class ProgressAnalysis
    {
        /// <summary>Pass mark used by My Results and My progress.</summary>
        public const float PassPercent = 75f;
        /// <summary>At most this many "next time" suggestions per attempt.</summary>
        public const int MaxSuggestions = 4;
        /// <summary>"Faster than last time" needs at least this share of the previous time saved.</summary>
        const float FasterShare = 0.1f;
        /// <summary>Practice quiz: list at most this many missed questions.</summary>
        const int MaxMissedQuestions = 5;

        // ---- Learn topics (ClinicalContent.Cards index):
        // 0 What is eclampsia, 1 Why MgSO4, 2 Indications, 3 Dosing regimens, 4 Preparing 4 g of 20%,
        // 5 Hourly monitoring, 6 Toxicity levels, 7 Managing toxicity, 8 Safety practices, 9 Delivery and BP

        /// <summary>Knowledge test category (MCQ.Topic) to the Learn topic that covers it.</summary>
        static readonly Dictionary<string, int> QuizTopicLearn = new Dictionary<string, int>
        {
            { "Basics", 1 }, { "Indications", 2 }, { "Dose", 3 }, { "Calculation", 4 }, { "Monitoring", 5 },
            { "Toxicity", 6 }, { "Antidote", 7 }, { "Safety", 8 }, { "Duration", 3 },
        };

        /// <summary>Dose practice question types (MenuController.GenDose; 6 = grams in a volume of 50%).</summary>
        public static readonly string[] DoseTypeNames =
        {
            "Volume from 50% vials", "Diluting to 20%", "Pump rate from a premixed bag", "Loading dose pump rate",
            "Gravity drip rate", "Calcium gluconate volume", "Grams in a volume of 50%",
        };
        static readonly int[] DoseTypeLearn = { 4, 4, 3, 3, 3, 7, 4 };

        /// <summary>Scenario step (ScenarioStep.Id) to the Learn topic that covers it (-1 = none).</summary>
        static readonly Dictionary<string, int> StepLearn = new Dictionary<string, int>
        {
            { "S01", 0 }, { "S02", 1 }, { "S03", 2 }, { "S04", 5 }, { "S04a", 3 }, { "S04b", 4 }, { "S05", 4 }, { "S06", 4 },
            { "S07", 4 }, { "S08", 3 }, { "S09", 3 }, { "S10", 3 }, { "S10a", 3 }, { "S10b", -1 }, { "S11", 3 }, { "S12", 8 },
            { "S12a", 3 }, { "S13", 9 }, { "S13a", 5 }, { "S13b", 5 }, { "S13c", 5 }, { "S14", 5 }, { "S15", 6 }, { "S16", 7 },
            { "S17", 7 }, { "S18", 7 }, { "S18a", 7 }, { "S19", 6 }, { "S20", 5 }, { "S21", 8 },
        };

        /// <summary>Monitoring and toxicity steps: lost points here come first in the suggestions.</summary>
        static readonly HashSet<string> SafetySteps = new HashSet<string>
        { "S04", "S13a", "S13b", "S13c", "S14", "S15", "S16", "S17", "S18", "S18a", "S19", "S20" };

        static readonly string[] Phases = { ScenarioData.Noticing, ScenarioData.Interpreting, ScenarioData.Responding, ScenarioData.Reflecting };

        // ------------------------------------------------------------------ result model
        public enum Kind { Good, Gap, Note, Next }

        public class Item
        {
            public Kind Kind; public string Text; public int Topic = -1;
            public Item(Kind kind, string text, int topic = -1) { Kind = kind; Text = text; Topic = topic; }
        }

        /// <summary>Score of one part of an attempt (Tanner phase, quiz category or dose question type), English name.</summary>
        public class Part
        {
            public string Name; public float Score, Max; public float? PrevPercent;
            public float Percent => Max > 0 ? 100f * Score / Max : 0f;
        }

        public class Result
        {
            public SessionRecord Attempt, Previous;
            /// <summary>Change in percent points since the previous attempt (null for the first attempt).</summary>
            public float? Change;
            public string PartsTitle;
            public readonly List<Part> Parts = new List<Part>();
            public readonly List<Item> Items = new List<Item>();
            public IEnumerable<Item> Of(Kind k) => Items.Where(i => i.Kind == k);
        }

        public static string TopicTitle(int i) =>
            i >= 0 && i < ClinicalContent.Cards.Length ? L10n.T(ClinicalContent.Cards[i].Title) : "";

        static string Pct(float v) => v.ToString("0", CultureInfo.InvariantCulture);
        static string Min(float sec) => (sec / 60f).ToString("0.0", CultureInfo.InvariantCulture);
        static string Join(IEnumerable<string> englishNames) => string.Join(L10n.T(", "), englishNames.Select(L10n.T));
        static string Fmt(string en, params object[] args) => string.Format(L10n.T(en), args);

        // ------------------------------------------------------------------ analysis
        /// <summary>Analysis of one attempt. mine = this participant's sessions (oldest first);
        /// steps = ResultsStore.LoadSteps() for scenario attempts (loaded here when null).</summary>
        public static Result Analyze(SessionRecord r, List<SessionRecord> mine, Dictionary<string, List<StepRecord>> steps = null)
        {
            var a = new Result { Attempt = r, Previous = ProgressHistory.Previous(mine, r) };
            var prev = a.Previous;
            if (prev != null) a.Change = r.Percent - prev.Percent;

            if (r.Percent >= PassPercent) a.Items.Add(new Item(Kind.Good, Fmt("At or above the pass mark ({0}%).", Pct(PassPercent))));
            else a.Items.Add(new Item(Kind.Gap, Fmt("Below the pass mark ({0}%).", Pct(PassPercent))));
            if (prev != null && r.DurationSec > 0 && prev.DurationSec > 0 && r.Percent >= prev.Percent &&
                r.DurationSec <= prev.DurationSec * (1f - FasterShare))
                a.Items.Add(new Item(Kind.Good, Fmt("Faster than last time: {0} min, {1} min less.", Min(r.DurationSec), Min(prev.DurationSec - r.DurationSec))));

            if (ProgressHistory.IsQuiz(r.Activity)) Quiz(a);
            else if (r.Activity == ProgressHistory.Dose) Dose(a);
            else if (r.Activity == ProgressHistory.Scenario)
            {
                if (steps == null) steps = ResultsStore.LoadSteps();
                Scenario(a, steps);
            }
            CapSuggestions(a);
            return a;
        }

        /// <summary>Analysis of the latest saved attempt of an activity (or of one session id), null when none.</summary>
        public static Result ForLatest(string activity, string sessionId = null)
        {
            var mine = ProgressHistory.Mine();
            var r = sessionId != null ? mine.LastOrDefault(x => x.SessionId == sessionId) : ProgressHistory.Latest(mine, activity);
            return r != null ? Analyze(r, mine) : null;
        }

        static void CapSuggestions(Result a)
        {
            var seen = new HashSet<int>();
            int n = 0;
            a.Items.RemoveAll(i =>
            {
                if (i.Kind != Kind.Next) return false;
                if (i.Topic >= 0 && !seen.Add(i.Topic)) return true;     // one suggestion per Learn topic
                return ++n > MaxSuggestions;
            });
        }

        // ---- knowledge test
        static List<Part> QuizParts(SessionRecord r, out int[] answers)
        {
            answers = ProgressHistory.QuizAnswers(r.Details);
            var parts = new List<Part>();
            var quiz = ClinicalContent.Quiz;
            if (answers != null)
            {
                for (int i = 0; i < quiz.Length; i++)
                {
                    var p = parts.FirstOrDefault(x => x.Name == quiz[i].Topic);
                    if (p == null) parts.Add(p = new Part { Name = quiz[i].Topic });
                    p.Max++;
                    if (i < answers.Length && answers[i] == quiz[i].Correct) p.Score++;
                }
                return parts;
            }
            foreach (var (name, s, m) in ProgressHistory.Scores(r.Details)) parts.Add(new Part { Name = name, Score = s, Max = m });
            return parts;
        }

        static void Quiz(Result a)
        {
            a.PartsTitle = "By topic";
            var parts = QuizParts(a.Attempt, out var answers);
            int[] prevAnswers = null;
            if (a.Previous != null)
            {
                var prevParts = QuizParts(a.Previous, out prevAnswers);
                foreach (var p in parts)
                {
                    var q = prevParts.FirstOrDefault(x => x.Name == p.Name);
                    if (q != null && q.Max > 0) p.PrevPercent = q.Percent;
                }
            }
            a.Parts.AddRange(parts);

            var full = parts.Where(p => p.Max > 0 && p.Score >= p.Max).Select(p => p.Name).ToList();
            if (full.Count > 0) a.Items.Add(new Item(Kind.Good, Fmt("All right in: {0}.", Join(full))));
            var better = parts.Where(p => p.PrevPercent.HasValue && p.Percent > p.PrevPercent.Value + 0.5f).Select(p => p.Name).ToList();
            if (better.Count > 0) a.Items.Add(new Item(Kind.Good, Fmt("Better than last time in: {0}.", Join(better))));
            var weak = parts.Where(p => p.Max > 0 && p.Score < p.Max).OrderBy(p => p.Percent).ToList();
            foreach (var p in weak)
                a.Items.Add(new Item(Kind.Gap, Fmt("{0}: {1} of {2} right.", L10n.T(p.Name), Pct(p.Score), Pct(p.Max))));

            // the pre-test and post-test never show which questions were wrong (study rule), practice does
            bool practice = a.Attempt.Activity == ProgressHistory.Practice;
            var quiz = ClinicalContent.Quiz;
            var repeated = new List<Item>();     // suggestions for questions missed twice in a row come first
            if (practice && answers != null)
            {
                int listed = 0;
                for (int i = 0; i < quiz.Length && listed < MaxMissedQuestions; i++)
                {
                    if (i < answers.Length && answers[i] == quiz[i].Correct) continue;
                    bool again = prevAnswers != null && (i >= prevAnswers.Length || prevAnswers[i] != quiz[i].Correct);
                    a.Items.Add(new Item(Kind.Gap, Fmt(again ? "Missed: {0} (also last time)" : "Missed: {0}", L10n.T(quiz[i].Question))));
                    if (again)
                        repeated.Add(new Item(Kind.Next, Fmt("You missed \"{0}\" last time too. Read its explanation when it comes up again.", L10n.T(quiz[i].Question)), LearnFor(quiz[i].Topic)));
                    listed++;
                }
            }
            a.Items.AddRange(repeated);
            foreach (var p in weak.Take(2))
                a.Items.Add(new Item(Kind.Next, Fmt("Review \"{0}\". You got {1} of {2} {3} questions right.", TopicTitle(LearnFor(p.Name)), Pct(p.Score), Pct(p.Max), L10n.T(p.Name)), LearnFor(p.Name)));
            if (parts.Count > 0 && weak.Count == 0)
                a.Items.Add(new Item(Kind.Next, L10n.T("Everything was right. Try the AR simulation next and use what you know at the bedside.")));
        }

        static int LearnFor(string quizTopic) => QuizTopicLearn.TryGetValue(quizTopic ?? "", out var i) ? i : -1;

        // ---- dose practice
        static List<Part> DoseParts(SessionRecord r)
        {
            var items = ProgressHistory.DoseItems(r.Details);
            if (items == null) return null;
            var parts = new List<Part>();
            foreach (var (type, res) in items)
            {
                if (type < 0 || type >= DoseTypeNames.Length) continue;
                var p = parts.FirstOrDefault(x => x.Name == DoseTypeNames[type]);
                if (p == null) parts.Add(p = new Part { Name = DoseTypeNames[type] });
                p.Max++;
                if (res == 1) p.Score++;
            }
            return parts;
        }

        static void Dose(Result a)
        {
            a.PartsTitle = "By question type";
            var items = ProgressHistory.DoseItems(a.Attempt.Details);
            var parts = DoseParts(a.Attempt);
            if (items == null || parts == null)
            {
                a.Items.Add(new Item(Kind.Note, L10n.T("This attempt was saved before the app kept results per question, so only the score is shown.")));
                return;
            }
            var prevParts = a.Previous != null ? DoseParts(a.Previous) : null;
            if (prevParts != null)
                foreach (var p in parts)
                {
                    var q = prevParts.FirstOrDefault(x => x.Name == p.Name);
                    if (q != null && q.Max > 0) p.PrevPercent = q.Percent;
                }
            a.Parts.AddRange(parts);

            string Names(Func<int, bool> match) => Join(items.Where(x => x.Type >= 0 && x.Type < DoseTypeNames.Length && match(x.Result))
                .Select(x => DoseTypeNames[x.Type]).Distinct());
            var full = parts.Where(p => p.Score >= p.Max).Select(p => p.Name).ToList();
            if (full.Count > 0) a.Items.Add(new Item(Kind.Good, Fmt("Right on the first try every time: {0}.", Join(full))));
            var better = parts.Where(p => p.PrevPercent.HasValue && p.Percent > p.PrevPercent.Value + 0.5f).Select(p => p.Name).ToList();
            if (better.Count > 0) a.Items.Add(new Item(Kind.Good, Fmt("Better than last time in: {0}.", Join(better))));
            if (items.Any(x => x.Result == 2)) a.Items.Add(new Item(Kind.Gap, Fmt("Right on the second try: {0}.", Names(res => res == 2))));
            if (items.Any(x => x.Result == 0)) a.Items.Add(new Item(Kind.Gap, Fmt("Not solved: {0}.", Names(res => res == 0))));

            foreach (var p in parts.Where(x => x.Score < x.Max).OrderBy(x => x.Percent).Take(2))
            {
                int type = Array.IndexOf(DoseTypeNames, p.Name);
                int topic = type >= 0 ? DoseTypeLearn[type] : -1;
                a.Items.Add(new Item(Kind.Next, Fmt("Practise this type again: {0}. Review \"{1}\" first.", L10n.T(p.Name), TopicTitle(topic)), topic));
            }
        }

        // ---- AR scenario
        static List<Part> PhaseParts(SessionRecord r, List<StepRecord> steps)
        {
            var saved = ProgressHistory.Scores(r.Details);
            var parts = new List<Part>();
            foreach (var ph in Phases)
            {
                var s = saved.FirstOrDefault(x => x.Name == ph);
                if (s.Name != null) { parts.Add(new Part { Name = ph, Score = s.Score, Max = s.Max }); continue; }
                if (steps == null) continue;
                var mine = steps.Where(x => x.Phase == ph).ToList();
                if (mine.Count > 0) parts.Add(new Part { Name = ph, Score = mine.Sum(x => x.Points), Max = mine.Sum(x => x.MaxPoints) });
            }
            return parts;
        }

        static string StepTitle(StepRecord s) => string.IsNullOrEmpty(s.Title) ? s.StepId : s.Title;
        static int LearnForStep(string id) => StepLearn.TryGetValue(id ?? "", out var i) ? i : -1;

        static void Scenario(Result a, Dictionary<string, List<StepRecord>> allSteps)
        {
            a.PartsTitle = "By Tanner phase";
            List<StepRecord> steps = null;
            if (allSteps != null && !string.IsNullOrEmpty(a.Attempt.SessionId)) allSteps.TryGetValue(a.Attempt.SessionId, out steps);
            List<StepRecord> prevSteps = null;
            if (a.Previous != null && allSteps != null && !string.IsNullOrEmpty(a.Previous.SessionId)) allSteps.TryGetValue(a.Previous.SessionId, out prevSteps);

            var parts = PhaseParts(a.Attempt, steps);
            if (a.Previous != null)
            {
                var pp = PhaseParts(a.Previous, prevSteps);
                foreach (var p in parts)
                {
                    var q = pp.FirstOrDefault(x => x.Name == p.Name);
                    if (q != null && q.Max > 0) p.PrevPercent = q.Percent;
                }
            }
            a.Parts.AddRange(parts);

            var full = parts.Where(p => p.Max > 0 && p.Score >= p.Max).Select(p => p.Name).ToList();
            if (full.Count > 0) a.Items.Add(new Item(Kind.Good, Fmt("Full points in: {0}.", Join(full))));
            var better = parts.Where(p => p.PrevPercent.HasValue && p.Percent > p.PrevPercent.Value + 0.5f).Select(p => p.Name).ToList();
            if (better.Count > 0) a.Items.Add(new Item(Kind.Good, Fmt("Better than last time in: {0}.", Join(better))));

            if (steps == null || steps.Count == 0)
            {
                a.Items.Add(new Item(Kind.Note, L10n.T("The step results of this attempt are not on this phone, so only the phase scores are shown.")));
                WeakestPhase(a, parts, null);
                return;
            }
            var scored = steps.Where(s => s.MaxPoints > 0).ToList();
            int firstTry = scored.Count(s => s.FirstTryCorrect);
            if (scored.Count > 0) a.Items.Add(new Item(firstTry * 2 >= scored.Count ? Kind.Good : Kind.Gap,
                Fmt("{0} of {1} steps right on the first try.", firstTry, scored.Count)));
            var lost = scored.Where(s => s.Points < s.MaxPoints - 0.01f).ToList();
            var safety = lost.Where(s => SafetySteps.Contains(s.StepId)).ToList();
            var tries = scored.Where(s => s.Attempts >= 2).OrderByDescending(s => s.Attempts).ToList();
            if (safety.Count > 0) a.Items.Add(new Item(Kind.Gap, Fmt("Monitoring and toxicity steps with lost points: {0}.", Join(safety.Select(StepTitle)))));
            var otherLost = lost.Where(s => !SafetySteps.Contains(s.StepId)).ToList();
            if (otherLost.Count > 0) a.Items.Add(new Item(Kind.Gap, Fmt("Other steps with lost points: {0}.", Join(otherLost.Select(StepTitle)))));
            if (tries.Count > 0) a.Items.Add(new Item(Kind.Gap, Fmt("Needed more than one try: {0}.", Join(tries.Select(StepTitle)))));

            // suggestions: missed monitoring and toxicity steps first, then the weakest phase, then steps with several tries
            foreach (var s in safety)
            {
                int t = LearnForStep(s.StepId);
                a.Items.Add(new Item(Kind.Next, Fmt("Review \"{0}\" before your next attempt. It covers \"{1}\", where you lost points.", TopicTitle(t), L10n.T(StepTitle(s))), t));
            }
            WeakestPhase(a, parts, lost);
            foreach (var s in tries)
            {
                int t = LearnForStep(s.StepId);
                string text = t >= 0
                    ? Fmt("\"{0}\" took you {1} tries. Read its feedback again and review \"{2}\".", L10n.T(StepTitle(s)), s.Attempts, TopicTitle(t))
                    : Fmt("\"{0}\" took you {1} tries. Read its feedback again in the scenario.", L10n.T(StepTitle(s)), s.Attempts);
                a.Items.Add(new Item(Kind.Next, text, t));
            }
        }

        static void WeakestPhase(Result a, List<Part> parts, List<StepRecord> lost)
        {
            var weakest = parts.Where(p => p.Max > 0 && p.Score < p.Max).OrderBy(p => p.Percent).FirstOrDefault();
            if (weakest == null) return;
            var step = lost?.Where(s => s.Phase == weakest.Name).OrderByDescending(s => s.MaxPoints - s.Points).FirstOrDefault();
            if (step == null)
            {
                a.Items.Add(new Item(Kind.Next, Fmt("{0} was your weakest phase ({1}%). Read the feedback for its steps again next time.", L10n.T(weakest.Name), Pct(weakest.Percent))));
                return;
            }
            int t = LearnForStep(step.StepId);
            a.Items.Add(new Item(Kind.Next, Fmt("{0} was your weakest phase ({1}%). Start with the step \"{2}\".", L10n.T(weakest.Name), Pct(weakest.Percent), L10n.T(StepTitle(step))), t));
        }
    }
}
#endif
