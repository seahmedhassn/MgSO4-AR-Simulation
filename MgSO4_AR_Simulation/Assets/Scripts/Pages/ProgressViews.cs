#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Pieces of My progress used on several screens: the score trend bars, an attempt row and the
    /// analysis block (full on the attempt page, short on the test result, dose result and AR debrief).
    /// Both designs: pass classic = true for the Classic look (and in the AR scene, which uses Theme colours).
    /// The rules behind the text are in Core/ProgressAnalysis.cs.
    /// </summary>
    public static class ProgressViews
    {
        static Color Ink(bool c) => c ? Theme.Text : Pal.Ink;
        static Color Sub(bool c) => c ? Theme.SubText : Pal.Sub;
        static Color Ok(bool c) => c ? Theme.Success : Pal.Green;
        static Color Bad(bool c) => c ? Theme.Danger : Pal.Red;
        static Color Mid(bool c) => c ? Theme.Accent : Pal.Amber;
        static Color Accent(bool c) => c ? Theme.Primary : Pal.Teal;

        /// <summary>Colour of a percent score: pass mark or more, at least half, below half.</summary>
        public static Color ScoreColor(float percent, bool c) =>
            percent >= ProgressAnalysis.PassPercent ? Ok(c) : percent >= 50f ? Mid(c) : Bad(c);

        static string Pct(float v) => v.ToString("0", CultureInfo.InvariantCulture);

        /// <summary>Content card of either design (same as MenuController.Card).</summary>
        public static RectTransform Card(Transform parent, bool c, float spacing = 12) =>
            c ? UIKit.Card(parent, Theme.Surface, 30, spacing) : MenuUI.Sheet(parent, MenuUI.Inset, 28, spacing);

        static Text Heading(Transform parent, string title, bool c) =>
            UIKit.MakeText(parent, "<b>" + L10n.T(title) + "</b>", 30, Ink(c));

        // ------------------------------------------------------------------ trend
        /// <summary>One bar per attempt (oldest first; right to left in Arabic), height = percent, with a pass mark line.</summary>
        public static RectTransform Trend(Transform parent, IList<float> percents, bool c, float height = 150)
        {
            var box = UIKit.NewRect("Trend", parent);
            UIKit.LE(box, height, height);
            var line = UIKit.MakeImage(box, new Color(Sub(c).r, Sub(c).g, Sub(c).b, 0.45f), false, "PassMark");
            line.raycastTarget = false;
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            float y = ProgressAnalysis.PassPercent / 100f;
            UIKit.Anchor(line.rectTransform, new Vector2(0, y), new Vector2(1, y), new Vector2(0, -1), new Vector2(0, 1));
            var h = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12;
            h.childAlignment = TextAnchor.LowerLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            MenuUI.Mirror(h);
            for (int i = 0; i < percents.Count; i++)
            {
                var col = UIKit.NewRect("Bar", box);
                UIKit.LE(col, -1, -1, -1, 44, -1, 44);
                var col0 = ScoreColor(percents[i], c);
                if (i < percents.Count - 1) col0.a = 0.55f;     // the latest attempt stands out
                var bar = MenuUI.Rounded(col, col0, 8, "Fill");
                bar.raycastTarget = false;
                UIKit.Anchor(bar.rectTransform, Vector2.zero, new Vector2(1, Mathf.Clamp(percents[i] / 100f, 0.04f, 1f)), Vector2.zero, Vector2.zero);
            }
            return box;
        }

        // ------------------------------------------------------------------ attempt row
        /// <summary>Date, time taken and percent of one attempt; the whole row is tappable.</summary>
        public static Button AttemptRow(Transform parent, SessionRecord r, Action onTap, bool c)
        {
            var row = MenuUI.HRow(parent, 16, 0, 12, 0, 12);
            var col = MenuUI.Column(row.transform, 2);
            UIKit.MakeText(col, ProgressHistory.WhenText(r), 28, Ink(c), FontStyle.Bold);
            UIKit.MakeText(col, string.Format(L10n.T("{0} min"), (r.DurationSec / 60f).ToString("0.0", CultureInfo.InvariantCulture)), 22, Sub(c));
            var score = UIKit.MakeText(row.transform, Pct(r.Percent) + "%", 30, ScoreColor(r.Percent, c), FontStyle.Bold, TextAnchor.MiddleRight);
            UIKit.LE(score, -1, -1, -1, 110, -1, 110);
            var chev = UIKit.MakeIcon(row.transform, "chevron", Sub(c), 28);
            if (L10n.IsRTL) chev.rectTransform.localScale = new Vector3(-1, 1, 1);
            return MenuUI.Tappable(row.gameObject, onTap);
        }

        // ------------------------------------------------------------------ analysis
        /// <summary>
        /// The analysis of one attempt. suggestions = show the "next time" items; openTopic opens a
        /// Learn topic (null = no links). compact = the short version for result screens.
        /// </summary>
        public static void Analysis(Transform parent, ProgressAnalysis.Result a, bool suggestions, Action<int> openTopic, bool c, bool compact)
        {
            var head = Card(parent, c);
            Heading(head, compact ? "How it went" : "Compared with last time", c);
            CompareLine(head, a, c);
            if (!compact && a.Parts.Count > 0)
            {
                UIKit.MakeText(head, "<b>" + L10n.T(a.PartsTitle) + "</b>", 26, Sub(c));
                foreach (var p in a.Parts) PartBar(head, p, c);
            }

            int limit = compact ? 2 : 50;
            var into = compact ? head : null;
            Section(parent, into, "What went well", a.Of(ProgressAnalysis.Kind.Good), limit, Ok(c), c);
            Section(parent, into, "What to work on", a.Of(ProgressAnalysis.Kind.Gap).Concat(a.Of(ProgressAnalysis.Kind.Note)), limit + (compact ? 1 : 0), Bad(c), c);
            if (!suggestions) return;
            var next = a.Of(ProgressAnalysis.Kind.Next).Take(compact ? 2 : ProgressAnalysis.MaxSuggestions).ToList();
            if (next.Count == 0) return;
            var box = into ?? Card(parent, c);
            Heading(box, "Next time", c);
            foreach (var it in next)
            {
                UIKit.MakeText(box, "•  " + it.Text, 26, Ink(c));
                if (it.Topic >= 0 && openTopic != null)
                {
                    int t = it.Topic;
                    LinkButton(box, string.Format(L10n.T("Open in Learn: {0}"), ProgressAnalysis.TopicTitle(t)), () => openTopic(t), c);
                }
            }
        }

        static void CompareLine(Transform parent, ProgressAnalysis.Result a, bool c)
        {
            if (a.Previous == null || !a.Change.HasValue)
            {
                UIKit.MakeText(parent, "This is your first attempt.", 26, Sub(c));
                return;
            }
            float d = a.Change.Value;
            string prev = string.Format(L10n.T("Previous attempt: {0}%."), Pct(a.Previous.Percent));
            string change = d >= 0.5f ? string.Format(L10n.T("Up {0} points."), Pct(d))
                : d <= -0.5f ? string.Format(L10n.T("Down {0} points."), Pct(-d)) : L10n.T("Same score.");
            var col = d >= 0.5f ? Ok(c) : d <= -0.5f ? Bad(c) : Sub(c);
            UIKit.MakeText(parent, prev + "  <color=" + Theme.Html(col) + "><b>" + change + "</b></color>", 26, Ink(c));
        }

        static void PartBar(Transform parent, ProgressAnalysis.Part p, bool c)
        {
            var ci = CultureInfo.InvariantCulture;
            string line = L10n.T(p.Name) + "  <color=" + Theme.Html(Sub(c)) + ">" + p.Score.ToString("0.#", ci) + "/" + p.Max.ToString("0.#", ci);
            if (p.PrevPercent.HasValue) line += "  " + string.Format(L10n.T("(last time {0}%)"), Pct(p.PrevPercent.Value));
            UIKit.MakeText(parent, line + "</color>", 24, Ink(c));
            ProgressBar.Make(parent, p.Percent / 100f, ScoreColor(p.Percent, c), 10);
        }

        static void Section(Transform parent, Transform into, string title, IEnumerable<ProgressAnalysis.Item> items, int limit, Color mark, bool c)
        {
            var list = items.ToList();
            if (list.Count == 0) return;
            var box = into ?? Card(parent, c);
            Heading(box, title, c);
            string html = Theme.Html(mark);
            foreach (var it in list.Take(limit))
            {
                bool note = it.Kind == ProgressAnalysis.Kind.Note;
                UIKit.MakeText(box, (note ? "" : "<color=" + html + ">•</color>  ") + it.Text, note ? 24 : 26, note ? Sub(c) : Ink(c));
            }
            if (list.Count > limit) UIKit.MakeText(box, string.Format(L10n.T("{0} more in My progress"), list.Count - limit), 22, Sub(c));
        }

        /// <summary>Secondary button that opens a Learn topic (both designs).</summary>
        public static Button LinkButton(Transform parent, string label, Action onClick, bool c) =>
            c ? UIKit.MakeButton(parent, label, Theme.Neutral, onClick, 26, 88)
              : MenuUI.Outlined(parent, label, Accent(c), onClick, 88);

        // ------------------------------------------------------------------ result screens
        /// <summary>
        /// Short analysis under a result (knowledge test, dose practice, AR debrief) when Settings >
        /// Show suggestions is on. sessionId picks one attempt (AR), else the latest of the activity.
        /// No suggestions or Learn links for the control group (Learn is closed for them).
        /// </summary>
        public static void ShortFor(Transform parent, string activity, string sessionId, Action<int> openTopic, bool c)
        {
            if (!AppSettings.ShowSuggestions) return;
            var a = ProgressAnalysis.ForLatest(activity, sessionId);
            if (a == null) return;
            bool control = Participant.IsControl;
            Analysis(parent, a, !control, control ? null : openTopic, c, true);
        }

        /// <summary>From the AR scene: go back to the menu and open a Learn topic there.</summary>
        public static void OpenTopicInMenu(int topic)
        {
            MenuController.OpenTopicOnStart = topic;
            SceneManager.LoadScene("Menu");
        }
    }
}
#endif
