#if MGSO4_READY
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// End of the clinical scenario: score donut and phase bars, results by step, the short "My progress"
    /// analysis, the key points to remember and the "Start again" / "Back to the menu" buttons.
    /// The session is saved by ScenarioRunner before this is shown.
    /// </summary>
    public class Debrief
    {
        readonly ARSimController sim;
        readonly ScenarioRunner run;
        readonly Ward ward;

        static bool Calm => ARSimController.Calm;

        public Debrief(ARSimController sim, ScenarioRunner run, Ward ward)
        {
            this.sim = sim;
            this.run = run;
            this.ward = ward;
        }

        public void Show(bool animate)
        {
            var sheetContent = sim.Hud.SheetContent;
            UIKit.Clear(sheetContent);
            sim.Sheet.Detach();
            ward.Highlight(null);
            var ci = CultureInfo.InvariantCulture;
            var steps = run.Steps;
            var records = run.Records;
            var mode = sim.Modes.Current;
            float total = run.TotalPoints, max = run.MaxPoints;
            float dur = run.SessionEnd - run.SessionStart;
            var phases = new[] { ScenarioData.Noticing, ScenarioData.Interpreting, ScenarioData.Responding, ScenarioData.Reflecting };

            UIKit.MakeText(sheetContent, "Debrief and results", 44, Theme.Text, FontStyle.Bold);
            float pct = max > 0 ? total / max : 0;
            var top = UIKit.Card(sheetContent, Theme.Surface, 30, 10);
            var tr = UIKit.Row(top, 300, 30);
            var trh = tr.GetComponent<HorizontalLayoutGroup>(); trh.childForceExpandWidth = false; trh.childAlignment = TextAnchor.MiddleLeft;
            Widgets.Donut(tr, pct, pct >= 0.75f ? Theme.Success : pct >= 0.5f ? Theme.Accent : Theme.Danger, 280, "Score");
            var bars = UIKit.NewRect("Phases", tr);
            UIKit.VStack(bars, 8, 0, TextAnchor.MiddleLeft);
            UIKit.LE(bars, -1, -1, -1, -1, 1);
            foreach (var p in phases)
            {
                run.PhaseScore(p, out float s, out float m);
                UIKit.MakeText(bars, $"{L10n.T(p)}  <color={Theme.Html(Theme.SubText)}>{s.ToString("0", ci)}/{m.ToString("0", ci)}</color>", 26, Theme.Text, FontStyle.Bold);
                ProgressBar.Make(bars, m > 0 ? s / m : 0, StepSheet.PhaseColor(p), 12);
            }
            var scoreText = UIKit.MakeText(top, "", 30, Theme.Text, FontStyle.Bold);
            string fmt = string.Format(L10n.T("{0} of {1} points"), "{0:0}", max.ToString("0", ci));
            if (animate && !Calm) CountUp.On(scoreText, total, fmt);
            else scoreText.text = string.Format(fmt, total);
            UIKit.MakeText(top, string.Format(L10n.T("Time: {0} min"), (dur / 60f).ToString("0.0", ci)) + "  |  "
                + (mode != null ? L10n.T(mode.Label) : "-") + "  |  " + Participant.Display + " (" + L10n.T(Participant.Group) + ")", 23, Theme.SubText);
            if (animate && pct >= 0.75f) Haptics.Success();

            UIKit.MakeText(sheetContent, "Results by step", 34, Theme.Text, FontStyle.Bold);
            foreach (var s in steps.Where(x => x.Points > 0))
            {
                var r = records.FirstOrDefault(x => x.StepId == s.Id);
                float p = r != null ? r.Points : 0, f = s.Points > 0 ? p / s.Points : 0;
                var row = UIKit.Card(sheetContent, Theme.Surface, 20, 4);
                var rr = UIKit.Row(row, 84, 18);
                var rrh = rr.GetComponent<HorizontalLayoutGroup>(); rrh.childForceExpandWidth = false; rrh.childAlignment = TextAnchor.MiddleLeft;
                var c = f >= 1 ? Theme.Success : f > 0 ? Theme.Accent : Theme.Danger;
                UIKit.IconBadge(rr, f >= 1 ? "check" : f > 0 ? "info" : "cross", c, 70);
                var colm = UIKit.NewRect("Col", rr);
                UIKit.VStack(colm, 6, 0);
                UIKit.LE(colm, -1, -1, -1, -1, 1);
                UIKit.MakeText(colm, s.Title, 28, Theme.Text, FontStyle.Bold);
                var pr = UIKit.Row(colm, 26, 12);
                var prh = pr.GetComponent<HorizontalLayoutGroup>(); prh.childForceExpandWidth = false; prh.childAlignment = TextAnchor.MiddleLeft;
                var bar = ProgressBar.Make(pr, f, c, 10);
                UIKit.LE(bar, 10, 10, -1, -1, 1);
                UIKit.MakeText(pr, p.ToString("0.#", ci) + "/" + s.Points.ToString("0", ci), 22, Theme.SubText, FontStyle.Normal, TextAnchor.MiddleRight);
            }
            // My progress: short analysis of this attempt when Settings > Show suggestions is on (Pages/ProgressViews.cs)
            if (run.DebriefSaved) ProgressViews.ShortFor(sheetContent, "AR Scenario", run.SessionId, ProgressViews.OpenTopicInMenu, true);
            UIKit.MakeText(sheetContent, "Remember: give MgSO4 for eclampsia. Prepare 4 g as a 20% solution (8 mL of 50% plus 12 mL of water). Every hour, check that RR is 16/min or more, the reflexes are present and urine is 30 mL/h or more. If she shows signs of toxicity, stop the infusion, call for help, give oxygen and give calcium gluconate 1 g slowly.", 28, Theme.SubText);
            UIKit.MakeText(sheetContent, "<i>" + L10n.T("Your results are saved on this phone for the study.") + "</i>", 26, Theme.SubText);
            UIKit.MakeButton(sheetContent, "Start the scenario again", Theme.Navy, () => { sim.StartScenario(); if (!Calm) PageSlide.In(sim.Hud.SheetContent, L10n.IsRTL ? -1 : 1); }, 34, 110);
            UIKit.MakeButton(sheetContent, "Back to the menu", Theme.Neutral, () => SceneManager.LoadScene("Menu"), 34, 110);
            sim.Hud.SheetScroll.verticalNormalizedPosition = 1f;
            if (animate && !Calm) AppearAnim.Stagger(sheetContent, 0.03f);
        }
    }
}
#endif
