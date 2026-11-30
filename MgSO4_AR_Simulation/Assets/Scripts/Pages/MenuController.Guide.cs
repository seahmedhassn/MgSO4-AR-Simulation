#if MGSO4_READY
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Study guide page: a question box, suggested questions and up to three passages from the app's own
    /// text, each with its source and a button to the Learn topic or How to use. Search: Core/StudyGuide.cs.
    /// The control group can search only the How to use entries. The page is off while a pre-test or
    /// post-test is open. Arabic: Resources/Localization/guide.json.
    /// </summary>
    public partial class MenuController
    {
        string guideQuery = "";
        int guideTopic = -1;

        const string GuideNoAnswer = "I don't have that in the app's material. Ask your instructor.";

        /// <summary>Suggested questions; the bool marks clinical ones (hidden for the control group).</summary>
        static readonly (string Q, bool Clinical)[] GuideSuggestions =
        {
            ("What are the signs of magnesium toxicity?", true),
            ("How do I prepare 4 g of 20% solution?", true),
            ("What do I do if reflexes are absent?", true),
            ("How do I use full screen?", false),
        };

        /// <summary>True while a pre-test or post-test is open (on screen or under the current page).</summary>
        bool KnowledgeTestOpen =>
            quizOrder != null && quizMode != ModePractice && !quizSaved &&
            (IsCurrent(QuizQuestion) || history.Contains(QuizQuestion));

        /// <summary>Entry button to the Study guide (Home and How to use).</summary>
        void GuideButton(Transform parent) =>
            Btn(parent, "Ask the Study guide", () => Go(GuidePage), Bk.Secondary, Theme.Neutral, 32, 100);

        void GuidePage()
        {
            SetTitle("Study guide");
            if (KnowledgeTestOpen)
            {
                var off = Card(body);
                UIKit.MakeText(off, "The Study guide is off during the pre-test and post-test.", 30, Ink, FontStyle.Bold);
                Btn(body, "Back", Back, Bk.Secondary, Theme.Neutral, 32, 100);
                return;
            }
            bool howToOnly = Participant.IsControl;
            UIKit.MakeText(body, howToOnly
                ? "Ask how to use the app. The guide shows the matching part of the app's help."
                : "Ask about MgSO4 or the app. The guide shows the matching passages from the lessons, the scenario feedback and the help, with their source.", 26, Sub);

            var c = Card(body);
            var input = UIKit.MakeInput(c, L10n.T("Type your question"), InputField.ContentType.Standard, 110, 32);
            input.characterLimit = 120;
            input.textComponent.color = Ink;
            if (L10n.IsRTL) input.textComponent.alignment = TextAnchor.MiddleRight;
            input.text = guideQuery;
            input.onEndEdit.AddListener(s => AskGuide(s));
            Btn(c, "Search", () => AskGuide(input.text), Bk.Primary, Theme.Primary, 32, 100);

            if (!string.IsNullOrEmpty(guideQuery)) GuideResults(guideQuery, howToOnly);
            GuideSuggestionList(howToOnly);
            UIKit.MakeText(body, "The guide only shows text from this app. It does not give medical advice. Follow your institution's protocols.", 22, Sub, FontStyle.Italic, TextAnchor.MiddleCenter);
        }

        /// <summary>Runs a question: the page is redrawn on the next frame with the results.</summary>
        void AskGuide(string q)
        {
            q = (q ?? "").Trim();
            if (q.Length == 0 || q == guideQuery) return;
            guideQuery = q;
            StartCoroutine(After(0f, () => { if (IsCurrent(GuidePage)) RefreshInPlace(); }));
        }

        void GuideResults(string q, bool howToOnly)
        {
            var hits = StudyGuide.Ask(q, howToOnly);
            UIKit.MakeText(body, string.Format(L10n.T("You asked: {0}"), q.Replace("<", "‹")), 26, Sub);
            if (hits.Count == 0)
            {
                var none = Card(body);
                UIKit.MakeText(none, GuideNoAnswer, 30, Ink, FontStyle.Bold);
                UIKit.MakeText(none, "Try other words, or one of the questions below.", 26, Sub);
                return;
            }
            foreach (var p in hits) GuideResultCard(body, p);
        }

        /// <summary>One result: where it comes from, title, the passage as written, source and a link.</summary>
        void GuideResultCard(Transform parent, StudyGuide.Passage p)
        {
            var c = Card(parent, 36, 12);
            UIKit.MakeText(c, StudyGuide.KindLabel(p.Kind), 24, Accent, FontStyle.Bold);
            string title = p.Kind == StudyGuide.Kind.Scenario
                ? string.Format(L10n.T("Scenario step: {0}"), L10n.T(p.Title)) : L10n.T(p.Title);
            UIKit.MakeText(c, "<b>" + title + "</b>", C ? 32 : 30, Ink);
            UIKit.MakeText(c, p.Text, 28, Ink);
            if (!string.IsNullOrEmpty(p.Source)) UIKit.MakeText(c, ClinicalContent.SourceLine(p.Source), 24, Sub);
            if (p.Kind == StudyGuide.Kind.HowTo)
                Btn(c, "Open How to use", () => Go(HowToPage), Bk.Secondary, Theme.Neutral, 28, 92);
            else if (p.Topic >= 0 && !Participant.IsControl)
            {
                int topic = p.Topic;
                Btn(c, "Open the Learn topic", () => { guideTopic = topic; Go(GuideTopicPage); }, Bk.Secondary, Theme.Neutral, 28, 92);
            }
        }

        void GuideSuggestionList(bool howToOnly)
        {
            if (C) UIKit.MakeText(body, "<b>" + L10n.T("Try asking") + "</b>", 30, Ink);
            else MenuUI.GroupTitle(body, "Try asking");
            Transform list = C ? (Transform)body : MenuUI.Sheet(body, 0, 0, 0);
            bool first = true;
            foreach (var s in GuideSuggestions)
            {
                if (howToOnly && s.Clinical) continue;
                if (!C && !first) MenuUI.Hair(list, MenuUI.Inset);
                first = false;
                string q = L10n.T(s.Q);
                GuideRow(list, q, () => AskGuide(q));
            }
        }

        /// <summary>Tappable text row: a neutral button in Classic, a list row with a chevron in Bedside.</summary>
        Button GuideRow(Transform parent, string label, Action onClick)
        {
            if (C) return UIKit.MakeButton(parent, label, Theme.Neutral, onClick, 28, -1, Theme.Text, TextAnchor.MiddleLeft);
            var row = MenuUI.HRow(parent, 20, MenuUI.Inset, 26, MenuUI.Inset, 26);
            var t = UIKit.MakeText(row.transform, label, 28, Pal.Ink);
            UIKit.LE(t, -1, -1, -1, -1, 1);
            var chev = UIKit.MakeIcon(row.transform, "chevron", Pal.BoxOpen, 30);
            if (L10n.IsRTL) chev.rectTransform.localScale = new Vector3(-1, 1, 1);
            return MenuUI.Tappable(row.gameObject, onClick);
        }

        /// <summary>One Learn topic opened from the Study guide (the same text as the Learn page).</summary>
        void GuideTopicPage()
        {
            if (LockedForControl("Learn")) return;
            var cards = ClinicalContent.Cards;
            if (guideTopic < 0 || guideTopic >= cards.Length) { LearnPage(); return; }
            var cc = cards[guideTopic];
            SetTitle("Learn");
            var c = Card(body);
            UIKit.MakeText(c, "<b>" + L10n.T(cc.Title) + "</b>", C ? 34 : 30, Ink);
            UIKit.MakeText(c, L10n.T(cc.Body), 30, Ink);
            UIKit.MakeText(c, ClinicalContent.SourceLine(cc.Source), 24, Sub);
            if (!buildingPreview) StudyProgress.MarkRead(guideTopic, cards.Length);
            Btn(body, "All Learn topics", () => Go(LearnPage), Bk.Secondary, Theme.Neutral, 32, 100);
        }
    }
}
#endif
