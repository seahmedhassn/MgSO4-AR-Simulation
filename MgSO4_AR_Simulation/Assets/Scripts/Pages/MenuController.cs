#if MGSO4_READY
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Main menu and all non-AR pages (learn, dose practice, knowledge test, my results, how to use,
    /// settings, case briefing). Two designs are drawn from the same page logic: Classic (the original
    /// look) and Bedside (DESIGN.md). AppSettings.ClassicDesign picks one at runtime; the classic app
    /// build is always Classic. Only Home and the page chrome differ; page content is shared.
    /// This file holds navigation, the header, rebuilds and the QA hooks. Pages live in the other
    /// MenuController.*.cs partial files.
    /// </summary>
    public partial class MenuController : MonoBehaviour
    {
        Canvas canvas;
        RectTransform safe, header, body;     // body/scroll = the page currently being built / shown
        ScrollRect scroll;
        const float HeaderH = 130f;

        /// <summary>One full-screen page layer (iOS-style navigation keeps two: shown + incoming/underneath).</summary>
        class PageView { public RectTransform root, content; public ScrollRect scroll; public Image shade; }
        PageView viewA, viewB, shown;
        PageView Spare => shown == viewA ? viewB : viewA;
        bool animating;
        float pageW => safe.rect.width > 1 ? safe.rect.width : 1080f;
        Text headerTitle;
        Button backBtn;
        GameObject gearBtn, helpBtn;
        readonly Stack<Action> history = new Stack<Action>();
        readonly Stack<Action> forward = new Stack<Action>();   // pages left with "back", reachable by swiping left
        Action current;
        readonly DragFollow drag = new DragFollow();
        bool dragging;
        Image homeLogo;
        GameObject toastGo;
        GameObject overlay;
        static bool splashShown;

        // ------------------------------------------------------------------ design helpers
        static bool C => AppSettings.ClassicDesign;
        static Color Ink => C ? Theme.Text : Pal.Ink;
        static Color Sub => C ? Theme.SubText : Pal.Sub;
        static Color Accent => C ? Theme.Primary : Pal.Teal;
        static Color Ok => C ? Theme.Success : Pal.Green;
        static Color Bad => C ? Theme.Danger : Pal.Red;
        static Color Warn => C ? Theme.AccentText : Pal.Amber;
        static Color PageBg => C ? Theme.Bg : Pal.Bg;

        /// <summary>Bedside: motion is on (Classic keeps its own animations).</summary>
        static bool Moving => !AppSettings.ReduceMotion;

        /// <summary>Content card: the original white card in Classic, a hairline sheet in Bedside.</summary>
        static RectTransform Card(Transform parent, int pad = 36, float spacing = 18, Color? classicColor = null, Color? bedsideColor = null)
        {
            if (C) return UIKit.Card(parent, classicColor, pad, spacing);
            if (pad > 0) pad = MenuUI.Inset;      // one inner padding for every Bedside sheet
            var s = MenuUI.Sheet(parent, pad, pad, spacing);
            if (bedsideColor.HasValue) s.GetComponent<Image>().color = bedsideColor.Value;
            return s;
        }

        enum Bk { Primary, Secondary, Danger }

        /// <summary>Button: Classic keeps the original colour and size passed in; Bedside uses its button styles.</summary>
        static Button Btn(Transform parent, string label, Action onClick, Bk kind, Color classicBg, int classicFont = 36, float classicH = 120)
        {
            if (C) return UIKit.MakeButton(parent, label, classicBg, onClick, classicFont, classicH);
            switch (kind)
            {
                case Bk.Primary: return MenuUI.Primary(parent, label, onClick);
                case Bk.Danger: return MenuUI.Outlined(parent, label, Pal.Red, onClick);
                default: return MenuUI.Outlined(parent, label, Pal.Teal, onClick);
            }
        }

        /// <summary>Second step of a two-step confirm: the button turns red and says what the next tap does.</summary>
        static void ArmDanger(Button b, string label)
        {
            if (C) b.SetColor(Theme.Danger);
            else
            {
                ((Image)b.targetGraphic).color = Pal.RedSoft;
                var t = b.Label(); if (t != null) t.color = Pal.Red;
            }
            var l = b.Label(); if (l != null) l.text = L10n.T(label);
        }

        void Toast(string msg)
        {
            if (toastGo != null) Destroy(toastGo);
            var t = UIKit.MakeImage(canvas.transform, new Color(0.05f, 0.09f, 0.14f, 0.94f), true, "Toast");
            UIKit.Anchor(t.rectTransform, new Vector2(0.1f, 0.06f), new Vector2(0.9f, 0.06f), new Vector2(0, 0), new Vector2(0, 100));
            var tx = UIKit.MakeText(t.transform, L10n.T(msg), 28, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(tx.rectTransform, 20, 6, 20, 6);
            if (C || Moving) AppearAnim.Apply(t, 0f, 0.9f);
            toastGo = t.gameObject;
            Destroy(toastGo, 2.2f);
        }

        System.Collections.IEnumerator After(float s, Action a) { yield return new WaitForSeconds(s); a(); }

        // ------------------------------------------------------------------ lifecycle
        void Start()
        {
            Application.targetFrameRate = 60;
            SimAssets.Init();
            L10n.Changed += OnPrefsChanged;
            Theme.Changed += OnPrefsChanged;
            AppSettings.Changed += OnPrefsChanged;
            BuildChrome();
            Go(Home, false);
            MaybeShowVersionPanel();        // once per version, under the splash (MenuController.Research.cs)
            OpenPendingTopic();             // a Learn topic asked for by the AR debrief (MenuController.Progress.cs)
            if (!splashShown && Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") < 0 && !SelfTest.Running) Splash.ShowOnce(canvas);
            splashShown = true;
        }

        void OnDestroy()
        {
            L10n.Changed -= OnPrefsChanged;
            Theme.Changed -= OnPrefsChanged;
            AppSettings.Changed -= OnPrefsChanged;
            SettingsWidgets.Busy = false;
        }

        // ---- rebuild when the language, theme, design or a setting changes
        bool rebuildPending;
        float rebuildAt;
        int quiet;      // > 0 while Settings changes a value that needs no rebuild (the widget animates itself)

        void Quiet(Action change)
        {
            quiet++;
            try { change(); }
            finally { quiet--; }
        }

        void OnPrefsChanged()
        {
            if (quiet > 0) return;
            rebuildPending = true;
            // let the segmented pill finish its slide before the page is redrawn
            rebuildAt = Time.unscaledTime + (IsCurrent(SettingsPage) && !AppSettings.ReduceMotion ? 0.2f : 0f);
        }

        bool IsCurrent(Action page) => current != null && current.Equals(page);

        void LateUpdate()
        {
            if (!rebuildPending || animating || dragging || SettingsWidgets.Busy || Time.unscaledTime < rebuildAt) return;
            rebuildPending = false;
            RebuildAll();
        }

        /// <summary>Redraws the header and the current page (navigation history is kept).</summary>
        void RebuildAll()
        {
            float pos = shown != null && shown.scroll != null ? shown.scroll.verticalNormalizedPosition : 1f;
            StopAllCoroutines();
            CancelInvoke();
            animating = dragging = false;
            overlay = null; toastGo = null;
            if (canvas != null) Destroy(canvas.gameObject);
            builtTitle.Clear();
            BuildChrome();
            if (current == null) current = Home;
            Build(shown, current);
            builtTitle[shown] = headerTitle.text;
            UpdateChrome();
            Canvas.ForceUpdateCanvases();
            shown.scroll.verticalNormalizedPosition = pos;
            if (toastAfterRebuild != null) { Toast(toastAfterRebuild); toastAfterRebuild = null; }
        }

        string toastAfterRebuild;      // a message that should survive the next rebuild

        void Update()
        {
            bool back = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            back = Input.GetKeyDown(KeyCode.Escape);
#elif ENABLE_INPUT_SYSTEM
            back = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
            if (back) { if (overlay != null) CloseOverlay(); else Back(); }
            // iOS-style interactive navigation: drag right = back, drag left = forward again.
            // The page follows the finger with the other page visible underneath; letting go past
            // the threshold (or flicking) completes it, otherwise the page springs back.
            if (overlay != null || animating) { return; }
            int commit = drag.Update(out bool aborted);
            float sf = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            float off = drag.OffsetPx / sf;
            if (L10n.IsRTL) off = -off;          // right-to-left: the previous page is on the right
            if (drag.Active && !dragging && Mathf.Abs(off) > 1f)
            {
                if (off > 0 && history.Count > 0) BeginDrag(+1);
                else if (off < 0 && forward.Count > 0) BeginDrag(-1);
            }
            if (dragging)
            {
                if (drag.Active) DragTo(dragDir > 0 ? Mathf.Clamp01(off / pageW) : Mathf.Clamp01(-off / pageW));
                int c = L10n.IsRTL ? -commit : commit;
                if (c == dragDir) { Haptics.Tap(); FinishDrag(true); }
                else if (c != 0 || aborted || !drag.Active) FinishDrag(false);
            }
        }

        // ------------------------------------------------------------------ header (page chrome)
        void BuildChrome()
        {
            canvas = UIKit.CreateCanvas("MenuCanvas", 0);
            var bg = UIKit.MakeImage(canvas.transform, PageBg, false, "Background");
            UIKit.Stretch(bg.rectTransform);
            bg.transform.SetAsFirstSibling();
            safe = UIKit.SafeRoot(canvas);
            gearBtn = helpBtn = null; homeLogo = null;
            if (C) BuildClassicHeader(); else BuildBedsideHeader();
            viewA = MakeView(); viewB = MakeView();
            viewB.root.gameObject.SetActive(false);
            shown = viewA; Use(viewA);
            header.SetAsLastSibling();
        }

        static void Center(Graphic g) { g.rectTransform.anchorMin = g.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); g.rectTransform.anchoredPosition = Vector2.zero; }

        /// <summary>The original header: back, title, heart logo, Settings gear and the participant avatar.</summary>
        void BuildClassicHeader()
        {
            var head = UIKit.MakeImage(safe, Theme.Panel, false, "Header");
            header = head.rectTransform;
            UIKit.Anchor(header, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -HeaderH), Vector2.zero);
            var line = UIKit.MakeImage(header, Theme.Border, false, "Divider");
            UIKit.Anchor(line.rectTransform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 3));
            var h = UIKit.HStack(header, 16, 16);
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;       // keeps the round avatar and logo round (they were stretched to the bar height)
            h.childAlignment = TextAnchor.MiddleLeft;
            MenuUI.Mirror(h);
            backBtn = UIKit.MakeButton(header, "", Theme.Neutral, Back, 44, 98);
            UIKit.LE(backBtn, 98, 98, -1, 98);
            var bi = UIKit.MakeIcon(backBtn.transform, "back", Theme.Text, 44);
            Center(bi);
            if (L10n.IsRTL) bi.rectTransform.localScale = new Vector3(-1, 1, 1);
            headerTitle = UIKit.MakeText(header, "", 40, Theme.Text, FontStyle.Bold, TextAnchor.MiddleLeft);     // LText mirrors it in Arabic
            UIKit.LE(headerTitle, 98, 98, -1, -1, 1);
            homeLogo = UIKit.IconBadge(header, "heart", Theme.Primary, 84);
            homeLogo.transform.SetSiblingIndex(1);
            var lp = Pulse.On(homeLogo, 0.12f, 1.8f, true);
            lp.HapticBeats = true; lp.MotionOnly = true;
            var gear = UIKit.MakeButton(header, "", Theme.Panel, OpenSettings, 24, 84);
            UIKit.LE(gear, 84, 84, -1, 84);
            Center(MenuUI.GearGlyph(gear.transform, Theme.SubText, 46, Theme.Panel));
            gearBtn = gear.gameObject;
            var avatar = UIKit.MakeButton(header, "", Theme.Tint(Theme.Blue, 0.18f), () => Go(ParticipantPage), 24, 84);
            ((Image)avatar.targetGraphic).sprite = UIKit.Circle; ((Image)avatar.targetGraphic).type = Image.Type.Simple;
            ((Image)avatar.targetGraphic).preserveAspect = true;
            UIKit.LE(avatar, 84, 84, -1, 84);
            var avIc = UIKit.MakeIcon(avatar.transform, "user", Theme.Blue, 44);
            Center(avIc);
        }

        /// <summary>Bedside top bar: back, title, How to use (?) and Settings (gear) on Home.</summary>
        void BuildBedsideHeader()
        {
            var head = UIKit.MakeImage(safe, Pal.Bg, false, "Header");
            header = head.rectTransform;
            UIKit.Anchor(header, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -HeaderH), Vector2.zero);
            var line = UIKit.MakeImage(header, Pal.Hairline, false, "Hairline");
            UIKit.Anchor(line.rectTransform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2));
            var h = UIKit.HStack(header, 8, 16);
            h.padding = new RectOffset(20, 20, 16, 16);
            h.childForceExpandWidth = false;
            h.childAlignment = TextAnchor.MiddleLeft;
            MenuUI.Mirror(h);

            var back = UIKit.NewRect("Back", header);
            UIKit.LE(back, 98, 98, -1, 98);
            backBtn = MenuUI.Tappable(back.gameObject, Back);
            var bi = UIKit.MakeIcon(back, "back", Pal.Ink, 44);
            Center(bi);
            if (L10n.IsRTL) bi.rectTransform.localScale = new Vector3(-1, 1, 1);

            headerTitle = UIKit.MakeText(header, "", 36, Pal.Ink, FontStyle.Bold, TextAnchor.MiddleLeft);     // LText mirrors it in Arabic
            UIKit.LE(headerTitle, 98, 98, -1, -1, 1);

            // screenshot and share (new app, Bedside design only: ScreenShare.cs)
            if (ScreenShare.Available)
            {
                var shot = UIKit.NewRect("Screenshot", header);
                UIKit.LE(shot, 98, 98, -1, 98);
                MenuUI.Tappable(shot.gameObject, () => ScreenShare.Take(Toast, shot.gameObject));
                Center(UIKit.MakeIcon(shot, "camera", Pal.Ink, 48));
            }

            var help = UIKit.NewRect("HowToUse", header);
            UIKit.LE(help, 98, 98, -1, 98);
            MenuUI.Tappable(help.gameObject, () => Go(HowToPage));
            Center(MenuUI.HelpGlyph(help, Pal.Ink, 50));
            helpBtn = help.gameObject;

            var gear = UIKit.NewRect("Settings", header);
            UIKit.LE(gear, 98, 98, -1, 98);
            MenuUI.Tappable(gear.gameObject, OpenSettings);
            Center(MenuUI.GearGlyph(gear, Pal.Ink, 50, Pal.Bg));
            gearBtn = gear.gameObject;
        }

        void OpenSettings()
        {
            if (IsCurrent(SettingsPage)) return;
            Go(SettingsPage);
        }

        void UpdateChrome()
        {
            bool home = history.Count == 0;
            backBtn.gameObject.SetActive(!home);
            if (homeLogo != null) homeLogo.gameObject.SetActive(home);
            if (gearBtn != null) gearBtn.SetActive(C ? !IsCurrent(SettingsPage) : home);
            if (helpBtn != null) helpBtn.SetActive(home);
        }

        // ------------------------------------------------------------------ page layers & transitions
        PageView MakeView()
        {
            var v = new PageView();
            v.content = UIKit.MakeScroll(safe, out v.scroll, C ? 26 : 24, 36);
            v.root = (RectTransform)v.scroll.transform;
            UIKit.Stretch(v.root, 0, HeaderH, 0, 0);
            var bgImg = v.root.gameObject.AddComponent<Image>();          // opaque so the page underneath is hidden
            bgImg.color = PageBg;
            v.root.gameObject.AddComponent<CanvasGroup>();
            v.shade = UIKit.MakeImage(v.root, Color.black, false, "Shade");
            UIKit.Stretch(v.shade.rectTransform);
            v.shade.raycastTarget = false;
            v.shade.color = new Color(0, 0, 0, 0);
            v.shade.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return v;
        }

        void Use(PageView v) { body = v.content; scroll = v.scroll; }

        void Build(PageView v, Action page)
        {
            Use(v);
            UIKit.Clear(v.content);
            v.root.gameObject.SetActive(true);
            page();
            v.shade.transform.SetAsLastSibling();
            v.scroll.verticalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            v.scroll.verticalNormalizedPosition = 1f;
        }

        // x offsets as a fraction of the page width; the lower page is shaded like iOS
        // (mirrored in Arabic: new pages come in from the left)
        void Place(PageView top, float topX, PageView under, float underX)
        {
            SetX(top, topX); SetX(under, underX);
            top.shade.color = new Color(0, 0, 0, 0);
            under.shade.color = new Color(0, 0, 0, 0.18f * Mathf.Clamp01(-underX / 0.3f));
        }
        void SetX(PageView v, float f) { var ap = v.root.anchoredPosition; ap.x = (L10n.IsRTL ? -f : f) * pageW; v.root.anchoredPosition = ap; }

        static float SlideTime(float normal) => AppSettings.ReduceMotion ? normal * 0.45f : normal;

        System.Collections.IEnumerator Animate(PageView top, float t0, float t1, PageView under, float u0, float u1, float dur, Action done)
        {
            animating = true;
            top.scroll.vertical = under.scroll.vertical = false;
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime / dur;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);    // ease-out like UIKit's spring
                Place(top, Mathf.Lerp(t0, t1, k), under, Mathf.Lerp(u0, u1, k));
                yield return null;
            }
            top.scroll.vertical = under.scroll.vertical = true;
            animating = false;
            done?.Invoke();
        }

        // finish a transition: 'next' is now the visible page, the other layer is hidden
        void Settle(PageView next)
        {
            var other = next == viewA ? viewB : viewA;
            SetX(next, 0); next.shade.color = new Color(0, 0, 0, 0);
            other.root.gameObject.SetActive(false);
            UIKit.Clear(other.content);
            SetX(other, 0);
            shown = next; Use(next);
            header.SetAsLastSibling();
        }

        // ---- interactive drag
        int dragDir; float dragP; string titleBefore;
        PageView dragTop, dragUnder;
        bool buildingPreview;     // true while a swipe builds the neighbouring page: pages must not record visits then

        void BeginDrag(int dir)
        {
            dragging = true; dragDir = dir; dragP = 0;
            titleBefore = headerTitle.text;
            shown.scroll.vertical = false;
            var spare = Spare;
            if (dir > 0)
            {   // back: current page on top moves right, previous page underneath
                buildingPreview = true;
                try { Build(spare, history.Peek()); } finally { buildingPreview = false; }
                builtTitle[spare] = headerTitle.text;
                dragTop = shown; dragUnder = spare;
                spare.root.SetSiblingIndex(shown.root.GetSiblingIndex());
            }
            else
            {   // forward: the next page comes in from the right over the current one
                buildingPreview = true;
                try { Build(spare, forward.Peek()); } finally { buildingPreview = false; }
                builtTitle[spare] = headerTitle.text;
                dragTop = spare; dragUnder = shown;
                spare.root.SetSiblingIndex(shown.root.GetSiblingIndex() + 1);
            }
            header.SetAsLastSibling();
            headerTitle.text = titleBefore;      // keep the current title until the gesture completes
            Use(shown);
            DragTo(0);
        }

        void DragTo(float p)
        {
            dragP = p;
            if (dragDir > 0) Place(dragTop, p, dragUnder, -0.3f * (1f - p));
            else Place(dragTop, 1f - p, dragUnder, -0.3f * p);
        }

        void FinishDrag(bool commit)
        {
            dragging = false;
            var top = dragTop; var under = dragUnder; float p = dragP;
            float dur = SlideTime(0.28f);
            if (dragDir > 0)
            {
                if (commit)
                    StartCoroutine(Animate(top, p, 1f, under, -0.3f * (1f - p), 0f, dur, () =>
                    {
                        forward.Push(current); current = history.Pop();
                        Settle(under); RefreshTitle(); UpdateChrome();
                        if (IsCurrent(ResultsPage)) MarkResultsDone();     // the swipe was committed
                    }));
                else
                    StartCoroutine(Animate(top, p, 0f, under, -0.3f * (1f - p), -0.3f, dur, () => { Settle(top); headerTitle.text = titleBefore; }));
            }
            else
            {
                if (commit)
                    StartCoroutine(Animate(top, 1f - p, 0f, under, -0.3f * p, -0.3f, dur, () =>
                    {
                        history.Push(current); current = forward.Pop();
                        Settle(top); RefreshTitle(); UpdateChrome();
                        if (IsCurrent(ResultsPage)) MarkResultsDone();     // the swipe was committed
                    }));
                else
                    StartCoroutine(Animate(top, 1f - p, 1f, under, -0.3f * p, 0f, dur, () => { Settle(under); headerTitle.text = titleBefore; }));
            }
        }

        // we remember the title each page set when it was built
        readonly Dictionary<PageView, string> builtTitle = new Dictionary<PageView, string>();
        void RefreshTitle() { if (builtTitle.TryGetValue(shown, out var t)) headerTitle.text = t; }

        // ------------------------------------------------------------------ QA / presentation hooks
        Action PageFor(string page)
        {
            switch (page)
            {
                case "learn": return LearnPage;
                case "dose": return DosePage;
                case "quiz": return QuizMenu;
                case "results": return ResultsPage;
                case "help": case "marker": case "howto": return HowToPage;
                case "participant": return ParticipantPage;
                case "settings": return SettingsPage;
                case "case": return CasePage;
                case "questionnaires": return QuestionnairesPage;
                case "whatsnew": return WhatsNewPage;
                case "updates": return UpdateHistoryPage;
                case "progress": return ProgressPage;
                case "progress_last": return LatestAttemptPage();
                case "guide": return GuidePage;
                default: return null;
            }
        }

        /// <summary>Presentation recorder: open a page with the normal forward animation.</summary>
        public void DemoGo(string page)
        {
            var p = PageFor(page);
            if (p != null) Go(p);
        }
        public void DemoBack() => Back();

        /// <summary>QA hook (AutoShot): open a page directly as the first page.</summary>
        public void DebugOpen(string page)
        {
            history.Clear(); forward.Clear(); current = null;
            CloseOverlay();
            var p = PageFor(page);
            if (p != null) Go(p); else Go(Home, false);
        }

        /// <summary>QA hook (AutoShot): open screens inside the pages for screenshots.</summary>
        public void DebugInner(string what)
        {
            history.Clear(); forward.Clear(); current = null;
            CloseOverlay();       // a capture must not stay under the previous one's overlay (marker)
            var rnd = new System.Random(7);
            switch (what)
            {
                case "learn_open":
                    Go(LearnPage);
                    var bs = body.GetComponentsInChildren<Button>();
                    if (bs.Length > 0) bs[0].onClick.Invoke();
                    break;
                case "dose_question":
                    NewDoseSet(rnd, false);
                    Go(DoseQuestion);
                    break;
                case "dose_result":
                    NewDoseSet(rnd, false);
                    doseIndex = doseQs.Count; doseScore = 8; doseStart = Time.time - 312f;
                    Go(DoseResult);
                    break;
                case "quiz_question":
                    StartQuiz(ModePractice);
                    break;
                case "quiz_feedback":
                    StartQuiz(ModePractice);
                    var ob = body.GetComponentsInChildren<Widgets.Option>();
                    if (ob.Length > 1) ob[1].Button.onClick.Invoke();
                    break;
                case "quiz_result":
                    StartQuiz(ModePost);
                    for (int i = 0; i < quizAnswers.Length; i++) quizAnswers[i] = i % 5 == 4 ? (ClinicalContent.Quiz[i].Correct + 1) % ClinicalContent.Quiz[i].Options.Length : ClinicalContent.Quiz[i].Correct;
                    quizScore = 0;
                    for (int i = 0; i < quizAnswers.Length; i++) if (quizAnswers[i] == ClinicalContent.Quiz[i].Correct) quizScore++;
                    quizIndex = quizOrder.Count; quizStart = Time.time - 540f;
                    Go(QuizResult);
                    break;
                case "lses_form":
                    var lses = StudyInstruments.Get(StudyInstruments.SelfEfficacy);
                    if (lses != null) StartForm(lses, StudyInstruments.Pre); else Go(QuestionnairesPage);
                    break;
                case "marker":
                    Go(HowToPage);
                    ShowMarkerFullscreen();
                    break;
                case "case":
                    Go(CasePage);
                    break;
                case "settings":
                    Go(SettingsPage);
                    break;
                case "guide_answer":
                    guideQuery = L10n.T("What are the signs of magnesium toxicity?");
                    Go(GuidePage);
                    break;
            }
        }

        // ------------------------------------------------------------------ navigation
        void Go(Action page, bool push = true)
        {
            if (animating || dragging) return;
            if (!push || current == null)
            {   // first page / reset: no slide
                current = page;
                Build(shown, page);
                builtTitle[shown] = headerTitle.text;
                UpdateChrome();
                if (C || (Moving && !page.Equals((Action)Home))) AppearAnim.Stagger(body);
                return;
            }
            history.Push(current);
            forward.Clear();
            current = page;
            var from = shown; var to = Spare;
            Build(to, page);
            builtTitle[to] = headerTitle.text;
            to.root.SetSiblingIndex(from.root.GetSiblingIndex() + 1);
            header.SetAsLastSibling();
            UpdateChrome();
            Place(to, 1f, from, 0f);
            StartCoroutine(Animate(to, 1f, 0f, from, 0f, -0.3f, SlideTime(0.34f), () => Settle(to)));
        }

        /// <summary>Back with the iOS pop animation (header button, Android back button/gesture, swipe).</summary>
        void Back()
        {
            if (history.Count == 0 || animating || dragging) return;
            forward.Push(current);
            current = history.Pop();
            var from = shown; var to = Spare;
            Build(to, current);
            builtTitle[to] = headerTitle.text;
            to.root.SetSiblingIndex(from.root.GetSiblingIndex());     // previous page goes underneath
            header.SetAsLastSibling();
            UpdateChrome();
            Place(from, 0f, to, -0.3f);
            StartCoroutine(Animate(from, 0f, 1f, to, -0.3f, 0f, SlideTime(0.3f), () => Settle(to)));
        }

        void GoHome()
        {
            history.Clear(); forward.Clear();
            Go(Home, false);
        }

        void Refresh()
        {
            Build(shown, current);
            builtTitle[shown] = headerTitle.text;
            if (C || Moving) AppearAnim.Stagger(body, 0.04f);
        }

        /// <summary>Redraws the current page and keeps the scroll position (for in-page toggles).</summary>
        void RefreshInPlace()
        {
            float pos = scroll != null ? scroll.verticalNormalizedPosition : 1f;
            Build(shown, current);
            builtTitle[shown] = headerTitle.text;
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = pos;
        }

        void SetTitle(string t) => headerTitle.text = L10n.T(t);

        System.Collections.IEnumerator ScrollDown()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
        }
    }
}
#endif
