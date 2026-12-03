#if MGSO4_READY
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// The bottom sheet of a scenario step: header, narrative, the answer widgets (options shuffled once per
    /// session, keypad, pump keys, tap checklist), Submit, feedback and retry cards, the Study guide hint and
    /// the Replay step / Next step buttons. Answers are checked and scored by ScenarioRunner; this class only
    /// shows them. The feedback of the current step is kept here so it survives a rebuild.
    /// </summary>
    public class StepSheet
    {
        readonly ARSimController sim;
        readonly ScenarioRunner run;

        readonly OptionShuffle optionOrder = new OptionShuffle();     // per-session display order of choice options
        RectTransform feedbackSlot, navRow;
        Text tapChecklist;

        // feedback of the current step, kept so it survives a rebuild (language / theme change)
        bool fbShown, fbGood;
        float fbPts;
        System.Func<string> fbExtra, retryText;

        static bool Calm => ARSimController.Calm;
        RectTransform Content => sim.Hud.SheetContent;
        WardDirector Director => sim.Director;

        public StepSheet(ARSimController sim, ScenarioRunner run)
        {
            this.sim = sim;
            this.run = run;
        }

        /// <summary>A new session reshuffles the options.</summary>
        public void ClearOptionOrder() => optionOrder.Reset();

        /// <summary>Empties the sheet before a step or the debrief is drawn.</summary>
        public void Clear()
        {
            UIKit.Clear(Content);
            tapChecklist = null;
        }

        /// <summary>A new step starts without feedback or retry message.</summary>
        public void ResetFeedback()
        {
            fbShown = false; fbExtra = null; retryText = null;
        }

        /// <summary>The sheet now shows something else (debrief, explorer): forget the step's slots.</summary>
        public void Detach()
        {
            navRow = feedbackSlot = null;
            tapChecklist = null;
        }

        /// <summary>Draws step i (the sheet is already cleared). enter: the step was just entered.</summary>
        public void Render(ScenarioStep step, int i, bool enter)
        {
            var content = Content;
            bool stepDone = run.StepDone;

            // header: "Step 5 of 31", "Phase: Noticing" + score chip
            var head = UIKit.NewRect("Header", content);
            var hh = UIKit.HStack(head, 12);
            hh.childForceExpandWidth = false; hh.childAlignment = TextAnchor.MiddleLeft;
            var col = UIKit.NewRect("Col", head);
            UIKit.VStack(col, 2, 0);
            UIKit.LE(col, -1, -1, -1, -1, 1);
            UIKit.MakeText(col, string.Format(L10n.T("Step {0} of {1}"), i + 1, run.Count), 38, Theme.Text, FontStyle.Bold);
            UIKit.MakeText(col, string.Format(L10n.T("Phase: {0}"), $"<color={Theme.Html(PhaseColor(step.Phase))}><b>{L10n.T(step.Phase)}</b></color>"), 25, Theme.SubText);
            UIKit.Chip(head, string.Format(L10n.T("Score: {0}"), run.TotalPoints.ToString("0", CultureInfo.InvariantCulture)), Theme.CardLight, 25);
            ProgressBar.Make(content, (i + 1f) / run.Count, PhaseColor(step.Phase), 8);

            UIKit.MakeText(content, step.Title, 40, Theme.Text, FontStyle.Bold);
            UIKit.MakeText(content, step.Narrative, 31, Theme.Text);

            switch (step.Kind)
            {
                case StepKind.Info:
                    break;
                case StepKind.Single:
                {
                    var opts = NewOptionList(step.Options.Length);   // indexed by original option index
                    int chosen = -1;
                    foreach (int k in optionOrder.For(step))
                    {
                        int idx = k;
                        opts[idx] = Widgets.MakeOption(content, step.Options[k], false, () =>
                        {
                            if (run.StepDone) return;
                            chosen = idx;
                            for (int q = 0; q < opts.Count; q++) if (opts[q].Button.interactable) opts[q].SetSelected(q == idx);
                        });
                    }
                    foreach (var w in run.WrongSingle) if (w >= 0 && w < opts.Count) { opts[w].SetResult(-1, true); opts[w].Button.interactable = false; }
                    if (stepDone && run.SingleFinal >= 0) ShowSingleResult(step, run.SingleFinal, opts);
                    if (!stepDone)
                        UIKit.MakeButton(content, "Submit", Theme.Navy, () =>
                        {
                            if (run.StepDone) return;
                            // a wrong option is disabled after the first try; a second tap on Submit must not count it again
                            if (chosen < 0 || run.WrongSingle.Contains(chosen)) { sim.Toast("Choose an answer first.", 1.5f); return; }
                            AnswerSingle(step, chosen, opts);
                        }, 34, 104);
                    break;
                }
                case StepKind.Multi:
                {
                    var opts = NewOptionList(step.Options.Length);   // indexed by original option index
                    var multiSel = run.MultiSel;
                    foreach (int k in optionOrder.For(step))
                    {
                        int idx = k;
                        opts[idx] = Widgets.MakeOption(content, step.Options[k], true, () =>
                        {
                            if (run.StepDone) return;
                            if (!multiSel.Add(idx)) multiSel.Remove(idx);
                            opts[idx].SetSelected(multiSel.Contains(idx));
                        });
                    }
                    if (stepDone) ShowMultiResult(step, opts);
                    else
                    {
                        foreach (var s in multiSel) if (s >= 0 && s < opts.Count) opts[s].SetSelected(true);
                        UIKit.MakeButton(content, "Submit", Theme.Navy, () => AnswerMulti(step, opts), 34, 104);
                    }
                    break;
                }
                case StepKind.Numeric:
                    if (!stepDone) Widgets.MakeKeypad(content, step.Unit, v => AnswerNumeric(step, v));
                    break;
                case StepKind.Tap:
                    tapChecklist = UIKit.MakeText(content, "", 32, Theme.AccentText, FontStyle.Bold);
                    UpdateTapChecklist(step);
                    UIKit.MakeText(content, "<i>" + L10n.T("Tap the objects that glow yellow. Hide the panel or use full screen to see more of the scene.") + "</i>", 26, Theme.SubText);
                    break;
                case StepKind.Pump:
                    BuildPumpUI(step);
                    break;
            }

            HintSlot(step);      // Study guide hint (below)
            feedbackSlot = UIKit.NewRect("Feedback", content);
            UIKit.VStack(feedbackSlot, 18, 0);
            navRow = UIKit.Row(content, 112, 16);
            BuildNav();

            if (stepDone && fbShown) ShowFeedback(fbGood, step, fbPts, fbExtra, true);
            else if (!stepDone && retryText != null) ShowRetry(retryText, true);

            sim.Hud.SheetScroll.verticalNormalizedPosition = 1f;
            if (enter && !Calm) AppearAnim.Stagger(content, 0.035f);
        }

        /// <summary>"Replay step" and, once the step is answered (or for information steps), "Next step".</summary>
        void BuildNav()
        {
            int stepIndex = run.StepIndex;
            if (navRow == null || stepIndex >= run.Count) return;
            UIKit.Clear(navRow);
            var step = run.Steps[stepIndex];
            UIKit.MakeButton(navRow, "Replay step", Theme.Neutral, sim.ReplayStep, 32, 112);
            if (step.Kind == StepKind.Info || run.StepDone)
            {
                string label = stepIndex == 0 ? "Start the scenario" : stepIndex == run.Count - 1 ? "Finish and see results" : "Next step";
                UIKit.MakeButton(navRow, label, Theme.Primary, NextStep, 34, 112);
            }
        }

        void NextStep()
        {
            run.RecordInfoStep(run.Steps[run.StepIndex]);
            sim.ShowStep(run.StepIndex + 1, true);
            if (!Calm) PageSlide.In(Content, L10n.IsRTL ? -1 : 1);
        }

        // Study guide hint: see the note on ScenarioRunner.HintSteps (which steps had their hint opened).
        void HintSlot(ScenarioStep step)
        {
            if (run.StepDone || !AppSettings.ScenarioHints) return;
            var hint = StepHints.For(step.Id);
            if (hint == null) return;
            var slot = UIKit.NewRect("HintSlot", Content);
            UIKit.VStack(slot, 0, 0);
            if (run.HintSteps.Contains(step.Id)) { HintCard(slot, hint); return; }
            UIKit.MakeButton(slot, "Show a hint", Theme.Neutral, () =>
            {
                if (run.StepDone) return;
                run.HintSteps.Add(step.Id);
                Haptics.Tap();
                UIKit.Clear(slot);
                HintCard(slot, hint);
                if (!Calm) AppearAnim.Apply(slot, 0f, 0.92f);
            }, 30, 96);
        }

        static void HintCard(RectTransform parent, StepHints.Hint hint)
        {
            var card = UIKit.Card(parent, Theme.CardLight, 30, 10);
            UIKit.MakeText(card, "<b>" + L10n.T("Hint") + "</b>", 30, Theme.AccentText);
            UIKit.MakeText(card, hint.Text, 28, Theme.Text);
            var cards = ClinicalContent.Cards;
            if (hint.Topic >= 0 && hint.Topic < cards.Length)
                UIKit.MakeText(card, string.Format(L10n.T("Learn topic: {0}"), L10n.T(cards[hint.Topic].Title)), 24, Theme.SubText);
            UIKit.MakeText(card, "Hints you open are saved with your results.", 22, Theme.SubText);
        }

        public void UpdateTapChecklist(ScenarioStep step)
        {
            if (tapChecklist == null) return;
            string done = Theme.Html(Theme.Success);
            var tapped = run.Tapped;
            var director = Director;
            var lines = step.Targets.Select(t => tapped.Contains(t)
                ? $"<color={done}>{L10n.T("Done")}</color>   {director.ItemName(t)}"
                : "•   " + director.ItemName(t));
            tapChecklist.text = string.Join("\n", lines);
        }

        void BuildPumpUI(ScenarioStep step)
        {
            var content = Content;
            var director = Director;
            var disp = UIKit.Card(content, Theme.MonitorBg);
            var rateText = UIKit.MakeText(disp, "", 54, new Color(0.4f, 1f, 0.75f), FontStyle.Bold, TextAnchor.MiddleCenter);
            System.Action refresh = () =>
            {
                rateText.text = director.PumpRate.ToString("0.0", CultureInfo.InvariantCulture) + " mL/h";
                director.ShowPump();
            };
            refresh();
            if (run.StepDone) return;
            var row = UIKit.Row(content, 100, 12);
            foreach (var d in new[] { -10f, -1f, -0.5f, 0.5f, 1f, 10f })
            {
                float delta = d;
                UIKit.MakeButton(row, (d > 0 ? "+" : "") + d.ToString("0.#", CultureInfo.InvariantCulture), Theme.Neutral, () =>
                {
                    if (run.StepDone) return;
                    director.PumpRate = Mathf.Clamp(director.PumpRate + delta, 0f, 999f);
                    refresh();
                }, 32, 100);
            }
            // "START" is the pump's own key label (device text, stays in English like the step text says)
            UIKit.MakeButton(content, "START", Theme.Success, () =>
            {
                if (run.StepDone) return;
                var result = run.AnswerPump(step, director.PumpRate, out var pts);
                if (result == AnswerResult.Correct)
                {
                    director.PumpRunning = true; refresh();
                    ShowFeedback(true, step, pts);
                }
                else if (result == AnswerResult.Failed)
                {
                    director.PumpRate = step.Answer; director.PumpRunning = true; refresh();
                    ShowFeedback(false, step, 0, () => L10n.T("The correct rate is 25 mL/h. Your colleague corrected the pump during the double-check."));
                }
                else
                {
                    float gph = director.PumpRate * 0.04f;
                    ShowRetry(() => string.Format(L10n.T("At this rate the pump would give {0} g/h. Recalculate: divide the dose in g/h by the bag concentration in g/mL."),
                        gph.ToString("0.##", CultureInfo.InvariantCulture)));
                }
            }, 36, 110);
        }

        static List<Widgets.Option> NewOptionList(int n)
        {
            var list = new List<Widgets.Option>(n);
            for (int k = 0; k < n; k++) list.Add(null);
            return list;
        }

        static void ShowSingleResult(ScenarioStep step, int idx, List<Widgets.Option> opts)
        {
            int c = step.Correct[0];
            if (idx == c) opts[idx].SetResult(1, true);
            else for (int q = 0; q < opts.Count; q++) opts[q].SetResult(q == c ? 1 : q == idx ? -1 : 0, q == idx);
            foreach (var o in opts) o.Button.interactable = false;
        }

        void ShowMultiResult(ScenarioStep step, List<Widgets.Option> buttons)
        {
            var correct = new HashSet<int>(step.Correct);
            var multiSel = run.MultiSel;
            for (int i = 0; i < buttons.Count; i++)
            {
                bool c = correct.Contains(i), s = multiSel.Contains(i);
                buttons[i].SetResult(c ? 1 : s ? -1 : 0, s);
                buttons[i].Button.interactable = false;
            }
        }

        void AnswerSingle(ScenarioStep step, int idx, List<Widgets.Option> opts)
        {
            if (run.StepDone) return;
            var result = run.AnswerSingle(step, idx, out var pts);
            if (result == AnswerResult.Correct)
            {
                ShowSingleResult(step, idx, opts);
                ShowFeedback(true, step, pts);
            }
            else if (result == AnswerResult.Failed)
            {
                ShowSingleResult(step, idx, opts);
                var answer = step.Options[step.Correct[0]];
                ShowFeedback(false, step, 0, () => string.Format(L10n.T("Correct answer: {0}"), L10n.T(answer)));
            }
            else
            {
                opts[idx].SetResult(-1, true);
                opts[idx].Button.interactable = false;
                ShowRetry(() => L10n.T("Not quite. Think again and choose another answer."));
            }
        }

        void AnswerMulti(ScenarioStep step, List<Widgets.Option> buttons)
        {
            if (run.StepDone) return;
            if (run.MultiSel.Count == 0) { sim.Toast("Choose an answer first.", 1.5f); return; }   // an accidental tap must not score the step 0
            float pts = run.AnswerMulti(step, out int hits, out int wrong, out int n);
            ShowMultiResult(step, buttons);
            ShowFeedback(hits == n && wrong == 0, step, pts, () => wrong > 0
                ? string.Format(L10n.T("You chose {0} of {1} correct actions and {2} incorrect ones."), hits, n, wrong)
                : string.Format(L10n.T("You chose {0} of {1} correct actions."), hits, n));
        }

        void AnswerNumeric(ScenarioStep step, string text)
        {
            if (run.StepDone) return;
            if (!float.TryParse((text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            { ShowRetry(() => L10n.T("Enter a number.")); return; }
            var result = run.AnswerNumeric(step, val, out var pts);
            var ci = CultureInfo.InvariantCulture;
            if (result == AnswerResult.Correct)
                ShowFeedback(true, step, pts);
            else if (result == AnswerResult.Failed)
            {
                ShowFeedback(false, step, 0, () => string.Format(L10n.T("Correct answer: {0}"), step.Answer.ToString("0.##", ci) + " " + step.Unit));
                sim.ShowStep(run.StepIndex, false);     // the keypad goes away once the step is answered
            }
            else ShowRetry(() => string.Format(L10n.T("{0} is not correct. Try again."), val.ToString("0.##", ci) + " " + step.Unit));
        }

        void ShowRetry(System.Func<string> msg, bool quiet = false)
        {
            retryText = msg;
            if (!quiet) Haptics.Error();
            if (feedbackSlot == null) return;
            UIKit.Clear(feedbackSlot);
            var card = UIKit.Card(feedbackSlot, Theme.WarnBg);
            UIKit.MakeText(card, msg(), 30, Theme.AccentText, FontStyle.Bold);
            if (!quiet && !Calm) AppearAnim.Apply(card.parent, 0f, 0.92f);
            if (!quiet && sim.Hud.FullScreen) sim.Toast(msg(), 3.5f);
        }

        /// <summary>Feedback card; it stays until the student taps Next step.</summary>
        public void ShowFeedback(bool good, ScenarioStep step, float pts, System.Func<string> extra = null, bool quiet = false)
        {
            fbShown = true; fbGood = good; fbPts = pts; fbExtra = extra; retryText = null;
            if (!quiet) { if (good) Haptics.Success(); else Haptics.Error(); }
            if (feedbackSlot == null) return;
            UIKit.Clear(feedbackSlot);
            var ci = CultureInfo.InvariantCulture;
            var card = UIKit.Card(feedbackSlot, good ? Theme.SuccessBg : Theme.DangerBg);
            var hdr = UIKit.Row(card, 64, 14);
            var hh = hdr.GetComponent<HorizontalLayoutGroup>(); hh.childForceExpandWidth = false; hh.childAlignment = TextAnchor.MiddleLeft;
            UIKit.IconBadge(hdr, good ? "check" : "info", good ? Theme.Success : Theme.Danger, 60);
            string ptsText = pts.ToString("0.#", ci);
            UIKit.MakeText(hdr, string.Format(L10n.T(good ? "Correct, +{0} points" : "Review this step, +{0} points"), ptsText), 36,
                good ? Theme.Success : Theme.Danger, FontStyle.Bold, TextAnchor.MiddleLeft);
            if (extra != null) UIKit.MakeText(card, extra(), 30, Theme.Text, FontStyle.Bold);
            UIKit.MakeText(card, step.Rationale, 30, Theme.Text);
            if (!string.IsNullOrEmpty(step.Source)) UIKit.MakeText(card, ClinicalContent.SourceLine(step.Source), 24, Theme.SubText);
            if (!quiet && !Calm) AppearAnim.Apply(card.parent, 0f, 0.92f);
            BuildNav();
            if (!quiet)
            {
                sim.StartCoroutine(ScrollToBottom());
                if (sim.Hud.FullScreen)
                    sim.Toast(string.Format(L10n.T(good ? "Correct, +{0} points." : "Not quite, +{0} points."), ptsText) + " " + L10n.T("Exit full screen to read the feedback."), 4f);
            }
        }

        IEnumerator ScrollToBottom()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            var scroll = sim.Hud.SheetScroll;
            if (scroll != null) scroll.verticalNormalizedPosition = 0f;
        }

        internal static Color PhaseColor(string p)
        {
            switch (p)
            {
                case ScenarioData.Noticing: return Theme.Info;
                case ScenarioData.Interpreting: return Theme.Purple;
                case ScenarioData.Responding: return Theme.Orange;
                case ScenarioData.Reflecting: return Theme.Success;
                default: return Theme.SubText;
            }
        }
    }
}
#endif
