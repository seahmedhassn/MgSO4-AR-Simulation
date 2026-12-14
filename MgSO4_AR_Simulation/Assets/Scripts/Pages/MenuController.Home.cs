#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>Home (Classic grid or Bedside study checklist), case briefing and participant pages.</summary>
    public partial class MenuController
    {
        void Home()
        {
            SetTitle("MgSO4 AR Sim");
            if (C) HomeClassic(); else HomeBedside();
        }

        void OpenSimulation()
        {
            if (Participant.IsControl) { Go(ControlLockedPage); return; }     // control group: no AR (MenuController.Research.cs)
            SceneManager.LoadScene("ARSim");
        }

        static int ScenarioStepCount()
        {
            try { return ScenarioData.Build().Length; }
            catch (Exception) { return 0; }
        }

        // ================================================================== Classic home
        /// <summary>Square grid tile: icon in a rounded tinted frame, label below. The selection
        /// (tint, coloured border, check badge) moves to the tile you tap, then the page opens.</summary>
        class TileRefs { public Image bg, border, badge; public Color accent; public Pulse pulse; }
        readonly List<TileRefs> tiles = new List<TileRefs>();
        static int selectedTile;

        void SelectTile(int idx, bool animate)
        {
            selectedTile = idx;
            for (int i = 0; i < tiles.Count; i++)
            {
                var r = tiles[i]; bool on = i == idx;
                r.bg.color = on ? Theme.Tint(r.accent, 0.10f) : Theme.Surface;
                r.border.color = on ? r.accent : Theme.Border;
                r.badge.color = r.accent;
                r.badge.gameObject.SetActive(on);
                r.pulse.enabled = on;
                if (!on) r.pulse.transform.localScale = Vector3.one;
                if (on && animate) AppearAnim.Apply(r.badge, 0f, 0.3f);
            }
        }

        Button GridTile(Transform parent, string label, string icon, Color accent, Action onClick)
        {
            var img = UIKit.MakeImage(parent, Theme.Surface, true, "GridTile");
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            img.gameObject.AddComponent<PressFx>();
            var border = Widgets.Border(img.transform, Theme.Border);
            var frame = UIKit.MakeImage(img.transform, Theme.Tint(accent, 0.12f), true, "Frame");
            frame.raycastTarget = false;
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0.5f, 0.64f);
            frame.rectTransform.sizeDelta = new Vector2(120, 120);
            Widgets.Border(frame.transform, Theme.Tint(accent, 0.45f));
            var ic = UIKit.MakeIcon(frame.transform, icon, accent, 66);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            var t = UIKit.MakeText(img.transform, label, 31, Theme.Text, FontStyle.Bold, TextAnchor.UpperCenter);
            UIKit.Anchor(t.rectTransform, new Vector2(0, 0), new Vector2(1, 0.34f), new Vector2(16, 10), new Vector2(-16, 0));
            var badge = UIKit.MakeImage(img.transform, accent, true, "Check");
            badge.raycastTarget = false;
            badge.sprite = UIKit.Circle; badge.type = Image.Type.Simple;
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1, 1);
            badge.rectTransform.sizeDelta = new Vector2(44, 44); badge.rectTransform.anchoredPosition = new Vector2(-34, -34);
            var ck = UIKit.MakeIcon(badge.transform, "check", Color.white, 28);
            ck.rectTransform.anchorMin = ck.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            var pulse = Pulse.On(frame, 0.04f, 1.4f, true);
            tiles.Add(new TileRefs { bg = img, border = border, badge = badge, accent = accent, pulse = pulse });
            b.onClick.AddListener(() =>
            {
                StartCoroutine(After(0.22f, onClick));      // let the press animation be seen
            });
            return b;
        }

        void HomeClassic()
        {
            // gradient hero with live ECG
            var heroImg = UIKit.MakeImage(body, Color.white, true, "Hero");
            UIGradient.On(heroImg, Theme.Primary, Theme.Blue, true);
            var hero = heroImg.rectTransform;
            UIKit.VStack(hero, 10, 40);
            var ecgRect = UIKit.NewRect("ECG", hero);
            UIKit.LE(ecgRect, 90, 90);
            var ecg = ecgRect.gameObject.AddComponent<EcgGraphic>();
            ecg.color = new Color(1, 1, 1, 0.85f); ecg.Thickness = 5; ecg.Bpm = 78; ecg.raycastTarget = false; ecg.MotionReactive = true;
            if (AppSettings.ReduceMotion) ecg.Speed = 0f;
            UIKit.MakeText(hero, "Magnesium Sulfate for Eclampsia", 52, Color.white, FontStyle.Bold);
            UIKit.MakeText(hero, "An AR simulation that helps nursing students build knowledge, self-efficacy and clinical reasoning in giving MgSO4.", 29, new Color(1, 1, 1, 0.92f));
            var chips = UIKit.NewRect("Chips", hero);
            var ch = chips.gameObject.AddComponent<HorizontalLayoutGroup>();
            ch.spacing = 12; ch.childControlWidth = true; ch.childControlHeight = true; ch.childForceExpandWidth = false; ch.childForceExpandHeight = false;
            MenuUI.Mirror(ch);
            int steps = ScenarioStepCount();
            if (steps > 0) UIKit.Chip(chips, string.Format(L10n.T("{0}-step scenario"), steps), new Color(1, 1, 1, 0.22f), 24);
            UIKit.Chip(chips, "Markerless AR", new Color(1, 1, 1, 0.22f), 24);
            UIKit.Chip(chips, "Study data", new Color(1, 1, 1, 0.22f), 24);
            foreach (var t in chips.GetComponentsInChildren<Text>()) t.color = Color.white;
            UIKit.MakeText(hero, "Faculty of Nursing, Mansoura University", 24, new Color(1, 1, 1, 0.78f));
            UIKit.WithShadow(hero, 0.14f, 26, 12);

            var p = UIKit.Card(body, Theme.Surface, 26, 12);
            var row = UIKit.Row(p, 96, 20);
            var hr = row.GetComponent<HorizontalLayoutGroup>(); hr.childForceExpandWidth = false; hr.childAlignment = TextAnchor.MiddleLeft;
            MenuUI.Mirror(hr);
            UIKit.IconBadge(row, "user", Theme.Blue, 84);
            var who = UIKit.MakeText(row, $"<b>{Participant.Display}</b>\n<size=25><color={Theme.Html(Theme.SubText)}>{string.Format(L10n.T("Group: {0}"), L10n.T(Participant.Group))}</color></size>", 31, Theme.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            UIKit.LE(who, 90, 90, -1, -1, 1);
            var edit = UIKit.MakeButton(row, "Edit", Theme.Neutral, () => Go(ParticipantPage), 28, 80);
            UIKit.LE(edit, 80, 80, -1, 150);

            var grid = UIKit.NewRect("Grid", body);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(492, 270); g.spacing = new Vector2(24, 24);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            g.childAlignment = TextAnchor.UpperCenter;
            if (L10n.IsRTL) g.startCorner = GridLayoutGroup.Corner.UpperRight;
            tiles.Clear();
            GridTile(grid, "Learn", "book", Theme.Blue, () => Go(LearnPage));
            GridTile(grid, "Dose Calculations", "calc", Theme.Purple, () => Go(DosePage));
            if (ShowKnowledgeTest) GridTile(grid, "Knowledge Test", "clipboard", Theme.Orange, () => Go(QuizMenu));
            GridTile(grid, "AR Clinical Simulation", "heart", Theme.Primary, OpenSimulation);
            GridTile(grid, "My Results", "chart", Theme.Success, () => Go(ResultsPage));
            GridTile(grid, "How to use", "info", Theme.SubText, () => Go(HowToPage));
            Badges.OnTile(GridTile(grid, "Study questionnaires", "clipboard", Theme.Purple, () => Go(QuestionnairesPage)), true);
            Badges.OnTile(GridTile(grid, "What's new", "info", Theme.Blue, () => Go(WhatsNewPage)), false);
            SelectTile(-1, false);          // no permanent selection; touch feedback is the ripple
            GuideButton(body);              // MenuController.Guide.cs
            UIKit.MakeText(body, "<i>" + L10n.T("Educational simulation only. Always follow your institution's protocols and national guidelines.") + "</i>", 23, Theme.SubText, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        /// <summary>The Knowledge test entry on Home: hidden in the new-design app, shown in the Classic app.</summary>
#if UI_CLASSIC
        const bool ShowKnowledgeTest = true;
#else
        const bool ShowKnowledgeTest = false;
#endif

        // ================================================================== Bedside home
        static bool homeSeenThisLaunch;
        static HashSet<string> seenDone;       // tasks already shown as done (for the tick pop)

        void HomeBedside()
        {
            bool firstOpen = !homeSeenThisLaunch;
            homeSeenThisLaunch = true;
            MonitorCard(body, true);
            ParticipantLine(body);
            Checklist(body, firstOpen && Moving);
            GuideButton(body);              // MenuController.Guide.cs
            WhatsNewButton(body);
            UIKit.MakeText(body, "Educational simulation only. Always follow your institution's protocols and national guidelines.", 22, Pal.Sub, FontStyle.Italic, TextAnchor.MiddleCenter);
        }

        /// <summary>The bedside monitor: a dark panel in both themes with Mrs. Amal's details,
        /// an ECG that draws once, and her readings. On Home it opens the case briefing.</summary>
        void MonitorCard(Transform parent, bool onHome)
        {
            var card = MenuUI.Rounded(parent, Pal.MonitorBg, MenuUI.RadiusCard, "Monitor");
            var v = UIKit.VStack(card.rectTransform, 12, 0);
            v.padding = new RectOffset(MenuUI.Inset, MenuUI.Inset, 30, 28);
            card.raycastTarget = onHome;

            var top = MenuUI.HRow(card.transform, 16, 0, 0, 0, 0, TextAnchor.UpperLeft);
            var col = MenuUI.Column(top.transform, 4);
            UIKit.MakeText(col, "Mrs. Amal, 24 years", 36, Pal.MonitorText, FontStyle.Bold);
            UIKit.MakeText(col, "G2 P1, 34 weeks, labour ward bed 4", 26, Pal.MonitorSub);
            UIKit.MakeText(col, "Severe pre-eclampsia", 26, Pal.MonitorAmber, FontStyle.Bold);
            if (onHome)
            {
                var chev = UIKit.MakeIcon(top.transform, "chevron", Pal.MonitorSub, 40);
                if (L10n.IsRTL) chev.rectTransform.localScale = new Vector3(-1, 1, 1);
            }

            var tr = MenuUI.HRow(card.transform, 24);
            var traceRt = UIKit.NewRect("Trace", tr.transform);
            UIKit.LE(traceRt, 150, 150, -1, -1, 1);
            var trace = traceRt.gameObject.AddComponent<MonitorTrace>();
            trace.color = Pal.MonitorGreen;
            trace.GridColor = Pal.MonitorGrid;
            trace.Thickness = 4f;
            trace.raycastTarget = false;
            trace.Animate = onHome;
            if (onHome)
            {
                var dot = UIKit.MakeImage(traceRt, Color.Lerp(Pal.MonitorGreen, Color.white, 0.55f), false, "SweepDot");
                dot.sprite = UIKit.Circle; dot.raycastTarget = false;
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                dot.rectTransform.sizeDelta = new Vector2(18, 18);
                var glow = UIKit.MakeImage(dot.transform, new Color(Pal.MonitorGreen.r, Pal.MonitorGreen.g, Pal.MonitorGreen.b, 0.28f), false, "Glow");
                glow.sprite = UIKit.Circle; glow.raycastTarget = false;
                glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                glow.rectTransform.sizeDelta = new Vector2(44, 44);
                trace.Dot = dot;
            }

            var readings = UIKit.NewRect("Readings", tr.transform);
            UIKit.VStack(readings, 2, 0, TextAnchor.MiddleLeft);
            UIKit.LE(readings, -1, -1, -1, 270);
            Reading(readings, "HR", "98", Pal.MonitorGreen);
            Reading(readings, "BP", "168/112", Pal.MonitorAmber);
            Reading(readings, "SpO2", "97%", Pal.MonitorCyan);
            if (onHome)
            {
                // readings fade in once the trace has drawn (timed, not chained to the trace callback)
                MenuMotion.FadeIn(readings, trace.DrawSeconds, 0.3f);
                UIKit.MakeText(card.transform, "Tap to read her case before you start", 24, Pal.MonitorSub);
                MenuUI.Tappable(card.gameObject, () => Go(CasePage));
            }
        }

        static void Reading(Transform parent, string label, string value, Color color)
        {
            var r = MenuUI.HRow(parent, 12);
            var l = UIKit.MakeText(r.transform, label, 22, Pal.MonitorSub, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(l, -1, -1, -1, 86);
            var v = UIKit.MakeText(r.transform, value, 40, color, FontStyle.Bold, TextAnchor.MiddleLeft);
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        void ParticipantLine(Transform parent)
        {
            var sheet = MenuUI.Sheet(parent, 0, 0, 0);
            var row = MenuUI.HRow(sheet, 16, MenuUI.Inset, 18, 8, 18);     // the Edit button brings its own 24 px
            var col = MenuUI.Column(row.transform, 2);
            UIKit.MakeText(col, Participant.Display, 30, Pal.Ink, FontStyle.Bold);
            UIKit.MakeText(col, string.Format(L10n.T("Group: {0}"), L10n.T(Participant.Group)), 24, Pal.Sub);
            MenuUI.TextButton(row.transform, "Edit", () => Go(ParticipantPage));
        }

        class StudyTask { public string Title, Desc, Key, Count, Badge; public Action Open; }

        List<StudyTask> StudyTasks()
        {
            int topics = ClinicalContent.Cards.Length;
            int read = StudyProgress.ReadCount(topics);
            int questions = ClinicalContent.Quiz.Length;
            int steps = ScenarioStepCount();
            int saved = MySessions().Count;
            var list = new List<StudyTask>
            {
                new StudyTask { Title = "Learn", Key = StudyProgress.Learn, Open = () => Go(LearnPage),
                    Desc = string.Format(L10n.T("Read the {0} topics on eclampsia and MgSO4"), topics),
                    Count = read > 0 ? string.Format(L10n.T("{0} of {1} read"), read, topics) : string.Format(L10n.T("{0} topics"), topics) },
                new StudyTask { Title = "Dose calculations", Key = StudyProgress.Dose, Open = () => Go(DosePage),
                    Desc = string.Format(L10n.T("Practise {0} calculations with worked answers"), DoseCount),
                    Count = string.Format(L10n.T("{0} questions"), DoseCount) },
                new StudyTask { Title = "Knowledge test", Key = StudyProgress.Quiz, Open = () => Go(QuizMenu),
                    Desc = L10n.T("Pre-test before you start, post-test at the end"),
                    Count = StudyProgress.IsDone(StudyProgress.PreTest) ? L10n.T("Pre-test done") : string.Format(L10n.T("{0} questions"), questions) },
                new StudyTask { Title = "Study questionnaires", Key = StudyProgress.Questionnaires, Open = () => Go(QuestionnairesPage), Badge = "Beta",
                    Desc = L10n.T("Self-efficacy and clinical reasoning, before and after"),
                    Count = string.Format(L10n.T("{0} forms"), 4) },
                new StudyTask { Title = "AR Clinical simulation", Key = StudyProgress.AR, Open = OpenSimulation,
                    Desc = L10n.T("Care for Mrs. Amal at the bedside in AR or 3D"),
                    Count = steps > 0 ? string.Format(L10n.T("{0} steps"), steps) : "" },
                new StudyTask { Title = "My results", Key = StudyProgress.Results, Open = () => Go(ResultsPage),
                    Desc = L10n.T("Your scores, pass marks and times"),
                    Count = saved > 0 ? string.Format(L10n.T("{0} saved"), saved) : "" },
            };
            // research study (MenuController.Research.cs): pilot feedback for pilot students; the control group gets no AR, lessons or practice
            if (Participant.IsPilot)
                list.Add(new StudyTask { Title = "Pilot feedback", Key = StudyProgress.Pilot, Open = () => Go(QuestionnairesPage), Badge = "Beta",
                    Desc = L10n.T("Tell the team how the app worked for you"), Count = "" });
            if (Participant.IsControl)
                list.RemoveAll(t => t.Key == StudyProgress.Learn || t.Key == StudyProgress.Dose || t.Key == StudyProgress.AR);
            if (!ShowKnowledgeTest) list.RemoveAll(t => t.Key == StudyProgress.Quiz);
            return list;
        }

        void Checklist(Transform parent, bool stagger)
        {
            var tasks = StudyTasks();
            string who = string.IsNullOrEmpty(Participant.Id) ? "guest" : Participant.Id;
            bool initSeen = seenDone == null;
            if (initSeen) seenDone = new HashSet<string>();
            int next = tasks.FindIndex(t => !StudyProgress.IsDone(t.Key));

            MenuUI.GroupTitle(parent, "Your study steps");
            var sheet = MenuUI.Sheet(parent, 0, 0, 0);
            for (int i = 0; i < tasks.Count; i++)
            {
                var task = tasks[i];
                if (i > 0) MenuUI.Hair(sheet, 116);
                var done = StudyProgress.DoneAt(task.Key);
                string seenKey = who + "/" + task.Key;
                bool justDone = done.HasValue && !initSeen && !seenDone.Contains(seenKey);
                if (done.HasValue) seenDone.Add(seenKey);

                var holder = UIKit.NewRect("Task", sheet);
                UIKit.LE(holder, 160, 160);
                MenuUI.Tappable(holder.gameObject, task.Open);
                var inner = UIKit.NewRect("Inner", holder);
                UIKit.Stretch(inner);
                var h = inner.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(MenuUI.Inset, 24, 0, 0); h.spacing = 24;
                h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
                MenuUI.Mirror(h);

                // tick box: the step number while open, a green check when done
                var box = MenuUI.Rounded(inner, done.HasValue ? Pal.Green : Pal.Surface, 14, "TickBox");
                box.raycastTarget = false;
                UIKit.LE(box, 60, 60, -1, 60, -1, 60);
                if (done.HasValue)
                {
                    var ck = UIKit.MakeIcon(box.transform, "check", Pal.OnAccent, 36);
                    Center(ck);
                }
                else
                {
                    var bd = Widgets.Border(box.transform, Pal.BoxOpen);
                    bd.pixelsPerUnitMultiplier = box.pixelsPerUnitMultiplier;
                    var num = UIKit.MakeText(box.transform, (i + 1).ToString(), 26, Pal.Sub, FontStyle.Bold, TextAnchor.MiddleCenter);
                    UIKit.Stretch(num.rectTransform);
                }

                var col = MenuUI.Column(inner, 4);
                UIKit.MakeText(col, task.Badge == null ? task.Title : L10n.T(task.Title) + "  " + Badges.Tag(task.Badge == "Beta"), 30, Pal.Ink, FontStyle.Bold);
                UIKit.MakeText(col, task.Desc, 24, Pal.Sub);

                string status; Color sc; FontStyle st = FontStyle.Normal;
                if (done.HasValue) { status = string.Format(L10n.T("Done {0}"), StudyProgress.TimeLabel(done.Value)); sc = Pal.Green; st = FontStyle.Bold; }
                else if (i == next) { status = L10n.T("Start here"); sc = Pal.Teal; st = FontStyle.Bold; }
                else { status = task.Count; sc = Pal.Sub; }
                var stt = UIKit.MakeText(inner, status, 24, sc, st, TextAnchor.MiddleRight);
                stt.horizontalOverflow = HorizontalWrapMode.Overflow;
                var chev = UIKit.MakeIcon(inner, "chevron", Pal.BoxOpen, 30);
                if (L10n.IsRTL) chev.rectTransform.localScale = new Vector3(-1, 1, 1);

                if (stagger) MenuMotion.FadeRise(inner, 0.08f + 0.04f * i, 0.22f, 16f);
                if (justDone && Moving)
                {
                    MenuMotion.Pop(box.transform, 0.25f);
                    MenuMotion.FadeIn(stt, 0.3f, 0.25f);
                }
            }
        }

        // ================================================================== case briefing
        void CasePage()
        {
            SetTitle("Case briefing");
            if (!C) MonitorCard(body, false);
            ScenarioStep brief = null;
            try
            {
                var all = ScenarioData.Build();
                brief = all.FirstOrDefault(s => s.Phase == ScenarioData.Briefing) ?? (all.Length > 0 ? all[0] : null);
            }
            catch (Exception e) { Debug.LogWarning("[MgSO4] briefing: " + e.Message); }
            var c = Card(body);
            if (C) UIKit.MakeText(c, "<b>" + L10n.T("Mrs. Amal, 24 years") + "</b>", 34, Ink);
            if (brief != null && !string.IsNullOrEmpty(brief.Narrative)) UIKit.MakeText(c, L10n.T(brief.Narrative), 30, Ink);

            bool noAR = ARFoundationMode.Supported == false || !Application.isMobilePlatform;
            bool chose3D = AppSettings.PreferredARMode == "3D";
            Btn(body, noAR || chose3D ? "Start the simulation in 3D view" : "Start the simulation", OpenSimulation, Bk.Primary, Theme.Primary, 36, 120);
            if (chose3D) UIKit.MakeText(body, "You chose 3D view in Settings.", 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
            else if (noAR) UIKit.MakeText(body, "This phone has no AR support, so the ward opens in 3D view.", 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        // ================================================================== participant
        void ParticipantPage()
        {
            SetTitle("Participant");
            var c = Card(body);
            UIKit.MakeText(c, "Participant or student ID", 32, Ink, FontStyle.Bold);
            UIKit.MakeText(c, "Used only to label your results for the study. Leave it empty to practise as a guest.", 26, Sub);
            var input = UIKit.MakeInput(c, L10n.T("For example AR-017"), InputField.ContentType.Standard);
            input.characterLimit = 24;
            // letters, digits, "-" and "_" only; upper case so "ar017" and "AR017" are one participant
            input.onValidateInput = (t, i, ch) => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? char.ToUpperInvariant(ch) : '\0';
            input.textComponent.color = Ink;
            input.text = Participant.Id;
            UIKit.MakeText(c, "Study group", 32, Ink, FontStyle.Bold);
            string group = Participant.Group;
            var groups = new[] { "AR Intervention", "Control", "Training" };
            if (C)
            {
                var buttons = new List<Button>();
                foreach (var g in groups)
                {
                    string gg = g;
                    var b = UIKit.MakeButton(c, g, g == group ? Theme.Primary : Theme.Neutral, null, 32, 100);
                    b.onClick.AddListener(() =>
                    {
                        group = gg;
                        for (int i = 0; i < groups.Length; i++) buttons[i].SetColor(groups[i] == group ? Theme.Primary : Theme.Neutral);
                    });
                    buttons.Add(b);
                }
            }
            else
            {
                SettingsWidgets.Segmented(c, groups, Array.IndexOf(groups, group), i => group = groups[i]);
            }
            // research study: pilot students are kept apart from the main study (MenuController.Research.cs)
            UIKit.MakeText(c, Badges.Title("Study phase", false), 32, Ink);
            UIKit.MakeText(c, "Set by the research team. Pilot students are not part of the main study.", 26, Sub);
            string phase = Participant.Phase;
            var phases = new[] { Participant.PhasePilot, Participant.PhaseMain };
            if (C)
            {
                var pb = new List<Button>();
                foreach (var ph in phases)
                {
                    string pp = ph;
                    var b = UIKit.MakeButton(c, ph, ph == phase ? Theme.Primary : Theme.Neutral, null, 32, 100);
                    b.onClick.AddListener(() =>
                    {
                        phase = pp;
                        for (int i = 0; i < phases.Length; i++) pb[i].SetColor(phases[i] == phase ? Theme.Primary : Theme.Neutral);
                    });
                    pb.Add(b);
                }
            }
            else SettingsWidgets.Segmented(c, phases, Array.IndexOf(phases, phase), i => phase = phases[i]);
            Btn(body, "Save", () =>
            {
                Participant.Id = input.text.Trim().ToUpperInvariant();
                Participant.Group = group;
                Participant.Phase = phase;
                Back();
            }, Bk.Primary, Theme.Navy, 36, 120);
        }
    }
}
#endif
