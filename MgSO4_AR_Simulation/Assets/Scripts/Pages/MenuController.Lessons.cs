#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>Learn topics, dose calculation practice and the knowledge test.</summary>
    public partial class MenuController
    {
        // ================================================================== learn
        void LearnPage()
        {
            if (LockedForControl("Learn")) return;
            SetTitle("Learn");
            UIKit.MakeText(body, "Tap a topic to open it.", 28, Sub);
            var cards = ClinicalContent.Cards;
            for (int i = 0; i < cards.Length; i++)
            {
                var cc = cards[i];
                int idx = i;
                var container = Card(body, 0, 0);
                RectTransform content = null;
                Action toggle = () =>
                {
                    if (content == null)
                    {
                        content = UIKit.NewRect("Body", container);
                        UIKit.VStack(content, 14, C ? 34 : MenuUI.Inset);
                        UIKit.MakeText(content, L10n.T(cc.Body), 30, Ink);
                        UIKit.MakeText(content, ClinicalContent.SourceLine(cc.Source), 24, Sub);
                        StudyProgress.MarkRead(idx, cards.Length);
                        if (!C && Moving) MenuMotion.FadeIn(content, 0f, 0.2f);
                    }
                    else content.gameObject.SetActive(!content.gameObject.activeSelf);
                };
                if (C)
                {
                    var b = UIKit.MakeButton(container, L10n.T(cc.Title), Theme.Surface, null, 34, -1, Theme.Text, TextAnchor.MiddleLeft);
                    b.Label().fontStyle = FontStyle.Bold;
                    b.onClick.AddListener(() => toggle());
                }
                else
                {
                    var row = MenuUI.HRow(container, 20, MenuUI.Inset, 30, MenuUI.Inset, 30);
                    var t = UIKit.MakeText(row.transform, L10n.T(cc.Title), 30, Pal.Ink, FontStyle.Bold);
                    UIKit.LE(t, -1, -1, -1, -1, 1);
                    var read = StudyProgress.ReadCount(cards.Length) > 0 && IsRead(idx);
                    if (read) UIKit.MakeIcon(row.transform, "check", Pal.Green, 32);
                    var chev = UIKit.MakeIcon(row.transform, "chevron", Pal.BoxOpen, 30);
                    if (L10n.IsRTL) chev.rectTransform.localScale = new Vector3(-1, 1, 1);
                    var b = MenuUI.Tappable(row.gameObject, null);
                    b.onClick.AddListener(() => toggle());
                }
            }
        }

        /// <summary>True when topic i was opened before (read through the public read count of a one-topic range).</summary>
        static bool IsRead(int i) => StudyProgress.ReadCount(i + 1) - StudyProgress.ReadCount(i) > 0;

        // ================================================================== dose practice
        const int DoseCount = 10;

        /// <summary>One calculation. Text is kept as templates and filled when drawn, so it follows the language.</summary>
        class DoseQ
        {
            public string OrderTpl, AskTpl, SolTpl, Unit;
            public object[] OrderArgs = new object[0], AskArgs = new object[0], SolArgs = new object[0];
            public float Answer;
            public int Type = -1;       // question type for My progress (ProgressAnalysis.DoseTypeNames)
            public int Result = -1;     // 1 = right on the first try, 2 = on the second try, 0 = not solved, -1 = not reached
            public string Order => string.IsNullOrEmpty(OrderTpl) ? "" : string.Format(L10n.T(OrderTpl), OrderArgs);
            public string Ask => string.Format(L10n.T(AskTpl), AskArgs);
            public string Solution => string.Format(L10n.T(SolTpl), SolArgs);
        }

        List<DoseQ> doseQs;
        int doseIndex, doseScore, doseAttempts;
        float doseStart;
        bool doseSaved;

        void NewDoseSet(System.Random rnd, bool shuffle)
        {
            var qs = Enumerable.Range(0, DoseCount).Select(i => { var q = GenDose(rnd, i % 6); if (q.Type < 0) q.Type = i % 6; return q; });
            doseQs = (shuffle ? qs.OrderBy(_ => rnd.Next()) : qs).ToList();
            doseIndex = 0; doseScore = 0; doseStart = Time.time; doseSaved = false;
        }

        void DosePage()
        {
            if (LockedForControl("Dose calculations")) return;
            SetTitle("Dose calculations");
            var c = Card(body);
            UIKit.MakeText(c, string.Format(L10n.T("{0} practice calculations"), DoseCount), 36, Ink, FontStyle.Bold);
            UIKit.MakeText(c, "Covers MgSO4 50% vials (1 g / 2 mL), dilution to 20%, infusion pump rates, gravity drip rates and calcium gluconate. You get two tries at each question, then the worked answer.", 28, Ink);
            Btn(body, "Start practice", () =>
            {
                NewDoseSet(new System.Random(), true);
                Go(DoseQuestion);
            }, Bk.Primary, Theme.Primary, 38, 130);
        }

        static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string F3(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static DoseQ GenDose(System.Random r, int type)
        {
            switch (type)
            {
                case 0:
                {
                    float g = new[] { 2f, 4f, 5f, 6f, 10f }[r.Next(5)];
                    float ans = g * 2f;
                    return new DoseQ
                    {
                        OrderTpl = "Order: MgSO4 {0} g.\nAvailable: MgSO4 50% vials (1 g / 2 mL).", OrderArgs = new object[] { F(g) },
                        AskTpl = "How many mL do you draw up?", Unit = "mL", Answer = ans,
                        SolTpl = "50% = 0.5 g/mL, so {0} g / 0.5 g/mL = {1} mL", SolArgs = new object[] { F(g), F(ans) }
                    };
                }
                case 1:
                {
                    float g = new[] { 2f, 4f }[r.Next(2)];
                    float total = g / 0.2f, drug = g * 2f, ans = total - drug;
                    return new DoseQ
                    {
                        OrderTpl = "You need MgSO4 {0} g as a 20% solution.\nAvailable: MgSO4 50% vials (1 g / 2 mL).", OrderArgs = new object[] { F(g) },
                        AskTpl = "How many mL of sterile water do you add to the {0} mL of MgSO4 50%?", AskArgs = new object[] { F(drug) },
                        Unit = "mL", Answer = ans,
                        SolTpl = "20% = 0.2 g/mL, so {0} g needs {1} mL in total. {1} - {2} = {3} mL of water", SolArgs = new object[] { F(g), F(total), F(drug), F(ans) }
                    };
                }
                case 2:
                {
                    var bags = new[] { (20f, 500f), (40f, 1000f), (4f, 100f), (20f, 250f) };
                    var bag = bags[r.Next(bags.Length)];
                    float rate = new[] { 1f, 1.5f, 2f }[r.Next(3)];
                    float conc = bag.Item1 / bag.Item2, ans = rate / conc;
                    return new DoseQ
                    {
                        OrderTpl = "Premixed bag: MgSO4 {0} g in {1} mL.\nOrder: {2} g per hour.", OrderArgs = new object[] { F(bag.Item1), F(bag.Item2), F(rate) },
                        AskTpl = "What rate do you set on the pump?", Unit = "mL/h", Answer = ans,
                        SolTpl = "Concentration = {0} / {1} = {2} g/mL, so {3} / {2} = {4} mL/h", SolArgs = new object[] { F(bag.Item1), F(bag.Item2), F3(conc), F(rate), F(ans) }
                    };
                }
                case 3:
                {
                    float g = new[] { 4f, 6f }[r.Next(2)];
                    float min = new[] { 20f, 30f }[r.Next(2)];
                    float ans = 100f / (min / 60f);
                    return new DoseQ
                    {
                        OrderTpl = "Loading dose: MgSO4 {0} g in 100 mL over {1} minutes by infusion pump.", OrderArgs = new object[] { F(g), F(min) },
                        AskTpl = "What rate do you set on the pump?", Unit = "mL/h", Answer = ans,
                        SolTpl = "100 mL / ({0} / 60 h) = {1} mL/h", SolArgs = new object[] { F(min), F(ans) }
                    };
                }
                case 4:
                {
                    float df = new[] { 15f, 20f }[r.Next(2)];
                    float ans = 100f * df / 20f;
                    return new DoseQ
                    {
                        OrderTpl = "MgSO4 4 g in 100 mL over 20 minutes by gravity giving set (drop factor {0} drops/mL).", OrderArgs = new object[] { F(df) },
                        AskTpl = "How many drops per minute?", Unit = "drops/min", Answer = ans,
                        SolTpl = "100 mL x {0} drops/mL / 20 min = {1} drops/min (MaMoni chart: 60-75 drops/min with a 15-drop set)", SolArgs = new object[] { F(df), F(ans) }
                    };
                }
                default:
                {
                    if (r.Next(2) == 0)
                        return new DoseQ
                        {
                            OrderTpl = "Antidote: calcium gluconate 10% (100 mg/mL). Dose 1 g.",
                            AskTpl = "How many mL?", Unit = "mL", Answer = 10,
                            SolTpl = "10% = 100 mg/mL, so 1000 mg / 100 mg/mL = 10 mL, given IV slowly over at least 3 minutes"
                        };
                    float ml = new[] { 5f, 10f, 12f }[r.Next(3)];
                    return new DoseQ
                    {
                        AskTpl = "How many grams of MgSO4 are in {0} mL of MgSO4 50%?", AskArgs = new object[] { F(ml) }, Type = 6,
                        Unit = "g", Answer = ml * 0.5f,
                        SolTpl = "{0} mL x 0.5 g/mL = {1} g", SolArgs = new object[] { F(ml), F(ml * 0.5f) }
                    };
                }
            }
        }

        void DoseQuestion()
        {
            if (doseQs == null) NewDoseSet(new System.Random(), true);
            if (doseIndex >= doseQs.Count) { DoseResult(); return; }
            var q = doseQs[doseIndex];
            doseAttempts = 0;
            SetTitle(string.Format(L10n.T("Calculation {0} of {1}"), doseIndex + 1, doseQs.Count));
            if (C)
            {
                var c = UIKit.Card(body);
                UIKit.MakeText(c, string.IsNullOrEmpty(q.Order) ? q.Ask : q.Order + "\n" + q.Ask, 34, Theme.Text);
            }
            else PrescriptionSheet(body, q);
            var fb = UIKit.NewRect("Feedback", body);
            UIKit.VStack(fb, 16, 0);
            bool done = false;
            Widgets.Keypad kp = null;
            Transform padParent = body;
            if (!C)
            {
                MenuUI.GroupTitle(body, "Your calculation");
                padParent = MenuUI.Sheet(body, MenuUI.Inset, 28, 0);
            }
            kp = Widgets.MakeKeypad(padParent, L10n.T(q.Unit), val =>
            {
                if (done) return;
                if (!float.TryParse((val ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { Toast("Type a number first"); return; }
                doseAttempts++;
                bool ok = Mathf.Abs(v - q.Answer) <= Mathf.Max(0.05f, q.Answer * 0.01f);
                UIKit.Clear(fb);
                if (ok || doseAttempts >= 2)
                {
                    done = true;
                    q.Result = ok ? doseAttempts : 0;
                    if (ok && doseAttempts == 1) doseScore++;
                    if (ok) Haptics.Success(); else Haptics.Error();
                    var card = Card(fb, 36, 18, ok ? Theme.SuccessBg : Theme.DangerBg, ok ? Pal.GreenSoft : Pal.RedSoft);
                    UIKit.MakeText(card, ok ? L10n.T("Correct") : string.Format(L10n.T("Answer: {0} {1}"), F(q.Answer), L10n.T(q.Unit)), 36, ok ? Ok : Bad, FontStyle.Bold);
                    UIKit.MakeText(card, "<b>" + L10n.T("Worked answer") + "</b>\n" + q.Solution, 30, Ink);
                    Btn(fb, doseIndex == doseQs.Count - 1 ? "See your result" : "Next question", () => { doseIndex++; Refresh(); }, Bk.Primary, Theme.Navy, 34, 104);
                    if (C || Moving) AppearAnim.Stagger(fb, 0.05f);
                    StartCoroutine(ScrollDown());
                }
                else
                {
                    Haptics.Error();
                    kp.Clear();
                    var card = Card(fb, 36, 18, Theme.WarnBg, Pal.AmberSoft);
                    UIKit.MakeText(card, "Not correct. You have one more try.", 32, Warn, FontStyle.Bold);
                    if (C || Moving) AppearAnim.Stagger(fb, 0.05f);
                }
            }, L10n.T("Check answer"));
            fb.SetAsLastSibling();
        }

        /// <summary>Bedside: the question as a prescription (order on top, the question underneath).</summary>
        void PrescriptionSheet(Transform parent, DoseQ q)
        {
            var sheet = MenuUI.Sheet(parent, 0, 0, 0);
            var head = MenuUI.HRow(sheet, 18, MenuUI.Inset, 24, MenuUI.Inset, 18);
            var rx = UIKit.MakeText(head.transform, "Rx", 40, Pal.Teal, FontStyle.Bold, TextAnchor.MiddleLeft);
            rx.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ht = UIKit.MakeText(head.transform, "Prescription", 26, Pal.Sub, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(ht, -1, -1, -1, -1, 1);
            var no = UIKit.MakeText(head.transform, string.Format(L10n.T("{0} of {1}"), doseIndex + 1, doseQs.Count), 24, Pal.Sub, FontStyle.Normal, TextAnchor.MiddleRight);
            no.horizontalOverflow = HorizontalWrapMode.Overflow;
            MenuUI.Hair(sheet, MenuUI.Inset);
            var bodyCol = UIKit.NewRect("Order", sheet);
            var v = UIKit.VStack(bodyCol, 16, 0);
            v.padding = new RectOffset(MenuUI.Inset, MenuUI.Inset, 22, 28);
            if (!string.IsNullOrEmpty(q.Order)) UIKit.MakeText(bodyCol, q.Order, 32, Pal.Ink);
            if (!string.IsNullOrEmpty(q.Order)) MenuUI.Hair(bodyCol, 0);
            UIKit.MakeText(bodyCol, q.Ask, 32, Pal.Ink, FontStyle.Bold);
        }

        void DoseResult()
        {
            SetTitle("Dose practice result");
            if (doseQs == null) NewDoseSet(new System.Random(), true);
            float dur = Time.time - doseStart;
            if (!doseSaved)
            {
                doseSaved = true;
                // per-question results for My progress (ProgressHistory.DoseItems), in English
                string items = "items=" + string.Join(",", doseQs.Select(q => q.Type.ToString(CultureInfo.InvariantCulture) + ":" + (q.Result < 0 ? "-" : q.Result.ToString(CultureInfo.InvariantCulture))));
                ResultsStore.Save(new SessionRecord { Activity = "Dose Practice", Mode = "-", Score = doseScore, MaxScore = doseQs.Count, DurationSec = dur, Details = items });
            }
            var c = Card(body, 30, 10);
            var dr = UIKit.Row(c, 300, 30);
            var drh = dr.GetComponent<HorizontalLayoutGroup>(); drh.childForceExpandWidth = false; drh.childAlignment = TextAnchor.MiddleLeft;
            MenuUI.Mirror(drh);
            float frac = (float)doseScore / Mathf.Max(1, doseQs.Count);
            Widgets.Donut(dr, frac, frac >= 0.75f ? Ok : frac >= 0.5f ? (C ? Theme.Accent : Pal.Amber) : Bad, 280, L10n.T("First try"));
            var big = UIKit.MakeText(dr, "", 40, Ink, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(big, -1, -1, -1, -1, 1);
            string fmt = string.Format(L10n.T("{0} of {1} correct on the first try"), "{0:0}", doseQs.Count);
            if (C || Moving) CountUp.On(big, doseScore, fmt); else big.text = string.Format(fmt, doseScore);
            UIKit.MakeText(c, string.Format(L10n.T("Time: {0} min"), (dur / 60f).ToString("0.0", CultureInfo.InvariantCulture)), 28, Sub);
            ShortAnalysis("Dose Practice");       // MenuController.Progress.cs
            Btn(body, "Practise again", () => { history.Clear(); forward.Clear(); current = null; Go(DosePage); }, Bk.Primary, Theme.Primary, 36, 120);
            Btn(body, "Back to home", GoHome, Bk.Secondary, Theme.Neutral, 36, 120);
        }

        // ================================================================== quiz
        const string ModePre = "Knowledge Pre-test", ModePost = "Knowledge Post-test", ModePractice = "Knowledge Practice";
        string quizMode = ModePractice;
        List<int> quizOrder;
        int quizIndex, quizScore;
        int[] quizAnswers;
        float quizStart;
        bool quizSaved;

        static string ModeName(string mode) => mode == ModePre ? "Pre-test" : mode == ModePost ? "Post-test" : "Practice";

        void QuizMenu()
        {
            SetTitle("Knowledge test");
            var c = Card(body);
            UIKit.MakeText(c, string.Format(L10n.T("{0} questions on MgSO4: when to give it, dosage, how to give it, monitoring, side effects and toxicity."), ClinicalContent.Quiz.Length), 30, Ink);
            UIKit.MakeText(c, "<b>" + L10n.T("Pre-test and post-test:") + "</b> " + L10n.T("the questions come in a fixed order and you see your score only at the end. These count for the study.") +
                "\n<b>" + L10n.T("Practice:") + "</b> " + L10n.T("the questions are shuffled and you see the answer after each one."), 28, Sub);
            QuizButton("Pre-test", ModePre, StudyProgress.PreTest, Theme.Blue);
            QuizButton("Post-test", ModePost, StudyProgress.Quiz, Theme.Orange);
            if (!Participant.IsControl) QuizButton("Practice with feedback", ModePractice, StudyProgress.Practice, Theme.Primary);
        }

        void QuizButton(string label, string mode, string key, Color classicColor)
        {
            var b = Btn(body, label, () => StartQuiz(mode), mode == ModePractice ? Bk.Secondary : Bk.Primary, classicColor, 36, 120);
            var done = StudyProgress.DoneAt(key);
            if (done.HasValue && mode != ModePractice)
                UIKit.MakeText(body, string.Format(L10n.T("{0} done {1}"), L10n.T(label), StudyProgress.TimeLabel(done.Value)), 24, Ok, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        void StartQuiz(string m)
        {
            if (m == ModePractice && Participant.IsControl) { Toast("Not available for the control group"); return; }
            quizMode = m;
            int n = ClinicalContent.Quiz.Length;
            quizOrder = Enumerable.Range(0, n).ToList();
            if (m == ModePractice) { var rnd = new System.Random(); quizOrder = quizOrder.OrderBy(_ => rnd.Next()).ToList(); }
            quizIndex = 0; quizScore = 0; quizAnswers = Enumerable.Repeat(-1, n).ToArray();
            quizStart = Time.time; quizSaved = false;
            Go(QuizQuestion);
        }

        void QuizQuestion()
        {
            if (quizOrder == null) { quizMode = ModePractice; quizOrder = Enumerable.Range(0, ClinicalContent.Quiz.Length).ToList(); quizAnswers = Enumerable.Repeat(-1, quizOrder.Count).ToArray(); }
            if (quizIndex >= quizOrder.Count) { QuizResult(); return; }
            bool practice = quizMode == ModePractice;
            var q = ClinicalContent.Quiz[quizOrder[quizIndex]];
            SetTitle(string.Format(L10n.T("{0} {1} of {2}"), L10n.T(ModeName(quizMode)), quizIndex + 1, quizOrder.Count));
            ProgressBar.Make(body, (quizIndex + 1f) / quizOrder.Count, C ? Theme.Orange : Pal.Teal, 12);
            var c = Card(body);
            var topicColor = C ? Theme.Orange : Pal.Teal;
            UIKit.MakeText(c, $"<size=24><color={Theme.Html(topicColor)}>{L10n.T(q.Topic)}</color></size>\n{L10n.T(q.Question)}", 36, Ink, FontStyle.Bold);
            var buttons = new List<Widgets.Option>();
            var fb = UIKit.NewRect("fb", body);
            int qNo = quizOrder[quizIndex];
            // a rebuild (settings, language) redraws an answered question: it must not count twice
            bool answered = quizAnswers[qNo] >= 0;
            // practice: mark right/wrong and show the rationale and the Next button
            Action<int, bool> showFeedback = (pick, animate) =>
            {
                for (int k = 0; k < buttons.Count; k++)
                    buttons[k].SetResult(k == q.Correct ? 1 : k == pick ? -1 : 0, k == pick);
                UIKit.VStack(fb, 16, 0);
                bool right = pick == q.Correct;
                var card = Card(fb, 36, 18, right ? Theme.SuccessBg : Theme.DangerBg, right ? Pal.GreenSoft : Pal.RedSoft);
                UIKit.MakeText(card, right ? "Correct" : "Not correct", 34, right ? Ok : Bad, FontStyle.Bold);
                UIKit.MakeText(card, L10n.T(q.Rationale), 30, Ink);
                Btn(fb, "Next question", () => { quizIndex++; Refresh(); }, Bk.Primary, Theme.Navy, 34, 104);
                fb.SetAsLastSibling();
                if (animate && (C || Moving)) AppearAnim.Stagger(fb, 0.05f);
            };
            for (int i = 0; i < q.Options.Length; i++)
            {
                int idx = i;
                buttons.Add(Widgets.MakeOption(body, L10n.T(q.Options[i]), false, () =>
                {
                    if (answered || quizAnswers[qNo] >= 0) return;
                    answered = true;
                    quizAnswers[qNo] = idx;
                    if (idx == q.Correct) quizScore++;
                    if (practice)
                    {
                        if (idx == q.Correct) Haptics.Success(); else Haptics.Error();
                        showFeedback(idx, true);
                        StartCoroutine(ScrollDown());
                    }
                    else
                    {
                        buttons[idx].SetSelected(true);
                        quizIndex++;
                        Invoke(nameof(Refresh), 0.3f);
                    }
                }));
            }
            fb.SetAsLastSibling();
            if (answered)
            {   // show the stored answer; taps are ignored
                if (practice) showFeedback(quizAnswers[qNo], false);
                else if (quizAnswers[qNo] < buttons.Count) buttons[quizAnswers[qNo]].SetSelected(true);
            }
        }

        void QuizResult()
        {
            SetTitle("Test result");
            float dur = Time.time - quizStart;
            int n = quizOrder.Count;
            var quiz = ClinicalContent.Quiz;
            var byTopic = quiz.Select((q, i) => new { q.Topic, ok = quizAnswers[i] == q.Correct }).GroupBy(x => x.Topic).ToList();
            if (!quizSaved)
            {
                quizSaved = true;
                // details stay in English for the study data files
                var topics = byTopic.Select(g => $"{g.Key} {g.Count(x => x.ok)}/{g.Count()}");
                ResultsStore.Save(new SessionRecord
                {
                    Activity = quizMode, Mode = "-", Score = quizScore, MaxScore = n, DurationSec = dur,
                    Details = "answers=" + string.Join("", quizAnswers.Select(a => a < 0 ? "-" : ((char)('A' + a)).ToString())) + "; " + string.Join("; ", topics)
                });
            }
            var c = Card(body, 30, 10);
            var dr = UIKit.Row(c, 300, 30);
            var drh = dr.GetComponent<HorizontalLayoutGroup>(); drh.childForceExpandWidth = false; drh.childAlignment = TextAnchor.MiddleLeft;
            MenuUI.Mirror(drh);
            float frac = n > 0 ? (float)quizScore / n : 0;
            Widgets.Donut(dr, frac, frac >= 0.75f ? Ok : frac >= 0.5f ? (C ? Theme.Accent : Pal.Amber) : Bad, 280, L10n.T("Score"));
            var big = UIKit.MakeText(dr, "", 40, Ink, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(big, -1, -1, -1, -1, 1);
            string fmt = string.Format(L10n.T("{0} of {1} correct"), "{0:0}", n);
            if (C || Moving) CountUp.On(big, quizScore, fmt); else big.text = string.Format(fmt, quizScore);
            if (frac >= 0.75f) Haptics.Success();
            UIKit.MakeText(c, string.Format(L10n.T("{0}, {1} min"), L10n.T(ModeName(quizMode)), (dur / 60f).ToString("0.0", CultureInfo.InvariantCulture)), 28, Sub);

            var tc = Card(body);
            UIKit.MakeText(tc, "<b>" + L10n.T("By topic") + "</b>", 32, Ink);
            foreach (var g in byTopic)
                UIKit.MakeText(tc, string.Format(L10n.T("{0}: {1} of {2}"), L10n.T(g.Key), g.Count(x => x.ok), g.Count()), 28, Ink);
            ShortAnalysis(quizMode);      // MenuController.Progress.cs

            if (quizMode == ModePractice)
            {
                var r = Card(body);
                UIKit.MakeText(r, "<b>" + L10n.T("Review") + "</b>", 32, Ink);
                string okHtml = Theme.Html(Ok), badHtml = Theme.Html(Bad), subHtml = Theme.Html(Sub);
                for (int i = 0; i < n; i++)
                {
                    var q = quiz[i];
                    bool ok = quizAnswers[i] == q.Correct;
                    string mark = ok ? $"<color={okHtml}>{L10n.T("OK")}</color>  " : $"<color={badHtml}>{L10n.T("X")}</color>  ";
                    string line = mark + L10n.T(q.Question);
                    if (!ok) line += $"\n     <color={subHtml}>{string.Format(L10n.T("Answer: {0}"), L10n.T(q.Options[q.Correct]))}</color>";
                    UIKit.MakeText(r, line, 28, Ink);
                }
            }
            else UIKit.MakeText(body, "Your answers are saved for the study. The pre-test and post-test do not show the correct answers.", 28, Sub);
            Btn(body, "Back to home", GoHome, Bk.Secondary, Theme.Neutral, 36, 120);
        }
    }
}
#endif
