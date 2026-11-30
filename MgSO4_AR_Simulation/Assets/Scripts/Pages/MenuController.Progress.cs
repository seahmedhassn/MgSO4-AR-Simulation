#if MGSO4_READY
using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// My progress (opened from My Results): per activity the score trend, best and latest score and
    /// every attempt; tapping an attempt opens its analysis. Also the single Learn topic page that the
    /// suggestions link to. Shared widgets: ProgressViews.cs; rules: Core/ProgressAnalysis.cs.
    /// </summary>
    public partial class MenuController
    {
        /// <summary>Set by the AR scene (debrief suggestion): the Learn topic to open when the menu starts.</summary>
        public static int OpenTopicOnStart = -1;
        const int TrendBars = 12;

        /// <summary>Called once from Start: opens the Learn topic asked for by the AR debrief.</summary>
        void OpenPendingTopic()
        {
            int t = OpenTopicOnStart;
            OpenTopicOnStart = -1;
            if (t >= 0) OpenLearnTopic(t);
        }

        /// <summary>My Results: button to My progress.</summary>
        void ProgressButton(Transform parent)
        {
            Btn(parent, "My progress", () => Go(ProgressPage), Bk.Secondary, Theme.Neutral, 32, 100);
        }

        void ProgressPage()
        {
            SetTitle("My progress");
            var mine = ProgressHistory.Mine();
            UIKit.MakeText(body, string.Format(L10n.T("{0}, group: {1}"), Participant.Display, L10n.T(Participant.Group)), 26, Sub);
            if (mine.Count == 0)
            {
                var e = Card(body);
                UIKit.MakeText(e, "No results yet. Finish the knowledge test or the AR simulation and your scores will appear here.", 30, Sub);
                return;
            }
            UIKit.MakeText(body, "Each bar is one attempt, the newest last. The line marks the pass mark. Tap an attempt to see what went well and what to work on.", 24, Sub);
            var notDone = new System.Collections.Generic.List<string>();
            foreach (var (label, activity) in ProgressHistory.Activities)
            {
                var list = ProgressHistory.Attempts(mine, activity);
                if (list.Count == 0) { notDone.Add(label); continue; }
                var card = Card(body, 30, 12);
                UIKit.MakeText(card, label, 32, Ink, FontStyle.Bold);
                var latest = list[list.Count - 1];
                float best = list.Max(r => r.Percent);
                UIKit.MakeText(card, string.Format(L10n.T("Best {0}%  |  Latest {1}%  |  {2} attempts"),
                    best.ToString("0", CultureInfo.InvariantCulture), latest.Percent.ToString("0", CultureInfo.InvariantCulture), list.Count), 26, Sub);
                ProgressViews.Trend(card, list.Skip(Math.Max(0, list.Count - TrendBars)).Select(r => r.Percent).ToList(), C);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (!C) MenuUI.Hair(card, 0);
                    var r = list[i];
                    ProgressViews.AttemptRow(card, r, () => Go(() => AttemptPage(r)), C);
                }
            }
            if (notDone.Count > 0)
                UIKit.MakeText(body, L10n.T("Not done yet") + ": " + string.Join(L10n.T(", "), notDone.Select(L10n.T)), 24, Sub);
        }

        void AttemptPage(SessionRecord r)
        {
            SetTitle(ProgressHistory.LabelOf(r.Activity));
            var mine = ProgressHistory.Mine();
            var a = ProgressAnalysis.Analyze(r, mine);
            var c = Card(body, 30, 10);
            UIKit.MakeText(c, ResultText(r), 40, ProgressViews.ScoreColor(r.Percent, C), FontStyle.Bold);
            UIKit.MakeText(c, WhenText(r) + "  |  " + string.Format(L10n.T("{0} min"), (r.DurationSec / 60f).ToString("0.0", CultureInfo.InvariantCulture)), 26, Sub);
            bool suggestions = AppSettings.ShowSuggestions && !Participant.IsControl;
            ProgressViews.Analysis(body, a, suggestions, Participant.IsControl ? (Action<int>)null : OpenLearnTopic, C, false);
            if (!AppSettings.ShowSuggestions)
                UIKit.MakeText(body, "Suggestions for next time are off. Turn on Show suggestions in Settings to see them.", 24, Sub);
        }

        /// <summary>For AutoShot: the analysis of the newest saved attempt (null when there is none).</summary>
        Action LatestAttemptPage()
        {
            var r = ProgressHistory.Mine().LastOrDefault();
            if (r == null) return null;
            return () => AttemptPage(r);
        }

        /// <summary>Short analysis under a result screen of this menu (test, dose practice).</summary>
        void ShortAnalysis(string activity) => ProgressViews.ShortFor(body, activity, null, OpenLearnTopic, C);

        void OpenLearnTopic(int i)
        {
            if (i < 0 || i >= ClinicalContent.Cards.Length) return;
            Go(() => LearnTopicPage(i));
        }

        /// <summary>One Learn topic on its own page (opened from a suggestion); counts as read like in Learn.</summary>
        void LearnTopicPage(int i)
        {
            if (LockedForControl("Learn")) return;
            var cc = ClinicalContent.Cards[i];
            SetTitle("Learn");
            var c = Card(body);
            UIKit.MakeText(c, L10n.T(cc.Title), 34, Ink, FontStyle.Bold);
            UIKit.MakeText(c, L10n.T(cc.Body), 30, Ink);
            UIKit.MakeText(c, ClinicalContent.SourceLine(cc.Source), 24, Sub);
            if (!buildingPreview) StudyProgress.MarkRead(i, ClinicalContent.Cards.Length);
            Btn(body, "All topics", () => Go(LearnPage), Bk.Secondary, Theme.Neutral, 32, 100);
        }
    }
}
#endif
