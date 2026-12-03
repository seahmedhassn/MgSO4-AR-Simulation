#if MGSO4_READY
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>How an answer to a scenario step came out.</summary>
    public enum AnswerResult
    {
        /// <summary>Wrong, and the student may try again.</summary>
        Retry,
        /// <summary>Correct; the step is done.</summary>
        Correct,
        /// <summary>Wrong too many times; the step is done with 0 points.</summary>
        Failed,
    }

    /// <summary>
    /// State and rules of the clinical scenario, with no UI: step order and the current step, answer checking,
    /// attempts, scoring, timing, the hints opened, the per-step StepRecords and saving the session
    /// (ResultsStore). StepSheet, WardDirector and Debrief read this state and show it.
    /// </summary>
    public class ScenarioRunner
    {
        readonly ScenarioStep[] steps;
        int stepIndex;
        float stepStart, sessionStart, sessionEnd;
        int attempts;
        bool stepDone;
        readonly List<StepRecord> records = new List<StepRecord>();
        readonly HashSet<string> tapped = new HashSet<string>();
        readonly HashSet<int> multiSel = new HashSet<int>();
        readonly HashSet<int> wrongSingle = new HashSet<int>();
        int singleFinal = -1;
        string sessionId;
        bool debriefSaved;

        // ---- Study guide hint for the current step: the principle behind it, never the answer
        // (Core/StepHints.cs). Shown only before the step is answered and when Settings > Hints in the
        // scenario is on. Every step whose hint was opened is saved: ";hint=1" after the title in the
        // steps file and "hints_on=..; hints=N; hint_steps=.." in the session details (no new columns).
        readonly HashSet<string> hintSteps = new HashSet<string>();

        public ScenarioRunner(ScenarioStep[] steps)
        {
            this.steps = steps;
        }

        public ScenarioStep[] Steps => steps;
        public int Count => steps.Length;
        public int StepIndex => stepIndex;
        /// <summary>The step being shown, or null on the debrief.</summary>
        public ScenarioStep Current => stepIndex < steps.Length ? steps[stepIndex] : null;
        public bool StepDone => stepDone;
        public int Attempts => attempts;
        public IReadOnlyList<StepRecord> Records => records;
        /// <summary>Items already tapped in the current Tap step.</summary>
        public HashSet<string> Tapped => tapped;
        /// <summary>Options selected in the current Multi step (original option indices).</summary>
        public HashSet<int> MultiSel => multiSel;
        /// <summary>Options already tried and wrong in the current Single step (original option indices).</summary>
        public HashSet<int> WrongSingle => wrongSingle;
        /// <summary>The final choice of an answered Single step, or -1.</summary>
        public int SingleFinal => singleFinal;
        public HashSet<string> HintSteps => hintSteps;
        public string SessionId => sessionId;
        public float SessionStart => sessionStart;
        public float SessionEnd => sessionEnd;
        public bool DebriefSaved => debriefSaved;
        public float TotalPoints => records.Sum(r => r.Points);
        public float MaxPoints => steps.Sum(s => s.Points);

        public void StartSession()
        {
            stepIndex = 0;
            debriefSaved = false;
            records.Clear();
            hintSteps.Clear();
            sessionStart = Time.time;
            sessionId = ResultsStore.NewSessionId();
        }

        /// <summary>Makes step i the current one with fresh answer state.</summary>
        public void EnterStep(int i)
        {
            stepIndex = i;
            stepStart = Time.time;
            attempts = 0;
            stepDone = false;
            tapped.Clear();
            multiSel.Clear();
            wrongSingle.Clear();
            singleFinal = -1;
        }

        /// <summary>QA hook (Debrief): the last step becomes the current one, without entering it.</summary>
        public void JumpToLastStep() => stepIndex = steps.Length - 1;

        public bool IsCurrent(ScenarioStep step) => stepIndex < steps.Length && steps[stepIndex] == step;

        /// <summary>A wrong tap in a Tap step (wrong item or out of order).</summary>
        public void CountMiss() => attempts++;

        public void MarkStepDone() => stepDone = true;

        static float TriedPoints(ScenarioStep step, int attempts) => attempts == 1 ? step.Points : attempts == 2 ? step.Points * 0.5f : 0f;

        public AnswerResult AnswerSingle(ScenarioStep step, int idx, out float pts)
        {
            attempts++;
            pts = 0f;
            if (idx == step.Correct[0])
            {
                stepDone = true;
                singleFinal = idx;
                pts = TriedPoints(step, attempts);
                Record(step, pts, attempts == 1);
                return AnswerResult.Correct;
            }
            if (attempts >= 2)
            {
                stepDone = true;
                singleFinal = idx;
                Record(step, 0, false);
                return AnswerResult.Failed;
            }
            wrongSingle.Add(idx);
            return AnswerResult.Retry;
        }

        /// <summary>Scores the selected options of a Multi step (MultiSel must not be empty). The step is done after one try.</summary>
        public float AnswerMulti(ScenarioStep step, out int hits, out int wrong, out int needed)
        {
            attempts++;
            stepDone = true;
            var correct = new HashSet<int>(step.Correct);
            hits = multiSel.Count(i => correct.Contains(i));
            wrong = multiSel.Count(i => !correct.Contains(i));
            needed = correct.Count;
            float pts = Mathf.Clamp(step.Points * (hits - wrong) / correct.Count, 0f, step.Points);
            Record(step, pts, hits == correct.Count && wrong == 0);
            return pts;
        }

        public AnswerResult AnswerNumeric(ScenarioStep step, float val, out float pts)
        {
            attempts++;
            pts = 0f;
            bool ok = Mathf.Abs(val - step.Answer) <= Mathf.Max(step.Tolerance, step.Answer * 0.01f);
            if (ok)
            {
                stepDone = true;
                pts = TriedPoints(step, attempts);
                Record(step, pts, attempts == 1);
                return AnswerResult.Correct;
            }
            if (attempts >= 2)
            {
                stepDone = true;
                Record(step, 0, false);
                return AnswerResult.Failed;
            }
            return AnswerResult.Retry;
        }

        /// <summary>"START" on the pump with the given rate: three tries, then the step closes with 0 points.</summary>
        public AnswerResult AnswerPump(ScenarioStep step, float rate, out float pts)
        {
            attempts++;
            pts = 0f;
            bool ok = Mathf.Abs(rate - step.Answer) <= 0.01f;
            if (ok)
            {
                stepDone = true;
                pts = TriedPoints(step, attempts);
                Record(step, pts, attempts == 1);
                return AnswerResult.Correct;
            }
            if (attempts >= 3)
            {
                stepDone = true;
                Record(step, 0, false);
                return AnswerResult.Failed;
            }
            return AnswerResult.Retry;
        }

        /// <summary>Scores a completed Tap step: 2 points off per wrong tap.</summary>
        public float ScoreTapStep(ScenarioStep step)
        {
            float pts = Mathf.Max(0f, step.Points - Mathf.Max(0, attempts) * 2f);
            Record(step, pts, attempts == 0);
            return pts;
        }

        /// <summary>"Next step" on an information step records it once (0 points).</summary>
        public void RecordInfoStep(ScenarioStep step)
        {
            if (step.Kind == StepKind.Info && !records.Any(r => r.StepId == step.Id)) Record(step, 0, true);
        }

        void Record(ScenarioStep step, float pts, bool firstTry)
        {
            records.RemoveAll(r => r.StepId == step.Id);
            records.Add(new StepRecord
            {
                StepId = step.Id, Phase = step.Phase, Title = step.Title, Points = pts, MaxPoints = step.Points,
                Attempts = Mathf.Max(1, attempts), FirstTryCorrect = firstTry, Seconds = Time.time - stepStart,
                Hint = hintSteps.Contains(step.Id)
            });
        }

        /// <summary>Hint part of the session details, e.g. "; hints_on=1; hints=2; hint_steps=S05|S12".</summary>
        string HintDetails()
        {
            var ids = steps.Where(s => hintSteps.Contains(s.Id)).Select(s => s.Id).ToList();
            string d = "; hints_on=" + (AppSettings.ScenarioHints ? "1" : "0") + "; hints=" + ids.Count.ToString(CultureInfo.InvariantCulture);
            return ids.Count > 0 ? d + "; hint_steps=" + string.Join("|", ids) : d;
        }

        /// <summary>Points and maximum of one phase.</summary>
        public void PhaseScore(string phase, out float points, out float max)
        {
            points = records.Where(r => r.Phase == phase).Sum(r => r.Points);
            max = steps.Where(x => x.Phase == phase).Sum(x => x.Points);
        }

        /// <summary>End of the scenario: saves the session once (later calls do nothing).</summary>
        public void Finish(TrackingMode mode)
        {
            if (debriefSaved) return;
            debriefSaved = true;
            SaveSession(mode);
        }

        void SaveSession(TrackingMode mode)
        {
            float total = records.Sum(r => r.Points), max = steps.Sum(s => s.Points);
            float dur = Time.time - sessionStart;
            var phases = new[] { ScenarioData.Noticing, ScenarioData.Interpreting, ScenarioData.Responding, ScenarioData.Reflecting };
            var details = string.Join("; ", phases.Select(p =>
            {
                float s = records.Where(r => r.Phase == p).Sum(r => r.Points), m = steps.Where(x => x.Phase == p).Sum(x => x.Points);
                return $"{p} {s:0}/{m:0}";
            })) + HintDetails();
            ResultsStore.Save(new SessionRecord
            {
                SessionId = sessionId, Activity = "AR Scenario", Mode = mode != null ? mode.Short : "",
                Score = total, MaxScore = max, DurationSec = dur, Details = details
            }, records);
            sessionEnd = Time.time;
        }
    }
}
#endif
