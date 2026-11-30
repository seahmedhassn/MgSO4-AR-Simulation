#if MGSO4_READY
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// The AR simulation scene: builds the ward, chooses a tracking mode (AR Foundation surface ->
    /// Vuforia marker -> camera/gyro overlay -> 3D), runs the clinical scenario and the toxicity explorer,
    /// and records results for the study.
    ///
    /// The student moves on with "Next step" only (nothing advances by itself). "Replay step" plays the
    /// step's camera move, animation and vitals change again. All simulation animation and camera
    /// durations are multiplied by AppSettings.SimPace. The HUD and the panel are rebuilt when the
    /// language, the theme or the design changes. Full screen hides everything but the scene.
    /// </summary>
    public class ARSimController : MonoBehaviour
    {
        [System.NonSerialized] public Camera simCamera;
        [System.NonSerialized] public GameObject vuforiaCameraObject;

        /// <summary>Share of the screen covered by the bottom panel (the 3D camera keeps the ward above it).</summary>
        public float SheetFraction => sheetFrac;
        float sheetFrac = 0.46f;
        float SheetFracTarget => fullScreen ? 0f : sheetCollapsed ? 0.08f : 0.46f;

        static float Pace => Mathf.Max(0.5f, AppSettings.SimPace);
        static bool Calm => AppSettings.ReduceMotion;
        /// <summary>Camera move duration: shortened with Reduce motion, longer at the slow pace.</summary>
        static float CamDur(float secs) => (Calm ? 0.3f : secs) * Pace;

        Ward ward;
        VitalsMonitor monitor;
        List<TrackingMode> modes;
        TrackingMode mode;
        bool probed, probeOk;

        // UI
        Canvas canvas;
        RectTransform safe, sheet, sheetContent, hintBox, toastBox, topChrome, bottomChrome, exitFsBtn;
        CanvasGroup topCg, bottomCg, exitCg;
        ScrollRect sheetScroll;
        Text modeLabel, hintText, toastText;
        bool sheetCollapsed, labelsOn = true, lastShowLabels = true;
        float toastUntil;
        string toastMsg;
        bool rebuildPending;

        // full screen (not remembered between visits)
        bool fullScreen;
        float fsF;                  // 0 = chrome shown, 1 = hidden
        Coroutine fsAnim;

        // scenario state
        enum Tab { Scenario, Explorer }
        Tab tab = Tab.Scenario;
        ScenarioStep[] steps;
        int stepIndex;
        float stepStart, sessionStart;
        int attempts;
        bool stepDone;
        readonly List<StepRecord> records = new List<StepRecord>();
        readonly HashSet<string> tapped = new HashSet<string>();
        readonly HashSet<int> multiSel = new HashSet<int>();
        readonly HashSet<int> wrongSingle = new HashSet<int>();
        readonly HashSet<string> assessed = new HashSet<string>();
        int singleFinal = -1;
        // Display order of choice options per step id, chosen once per session so the correct answer is not
        // always first. All answer state (multiSel, wrongSingle, singleFinal, scoring, records) stays in
        // ORIGINAL option indices; only the on-screen order is permuted.
        readonly Dictionary<string, int[]> optionOrder = new Dictionary<string, int[]>();
        readonly System.Random optionRng = new System.Random();
        RectTransform feedbackSlot, navRow;
        Text tapChecklist;
        float pumpRate;
        bool pumpRunning;
        float syringeFill;
        string sessionId;
        Vitals stepFromVitals;
        bool hasFromVitals;
        Coroutine replayCo;

        // feedback of the current step, kept so it survives a rebuild (language / theme change)
        bool fbShown, fbGood;
        float fbPts;
        System.Func<string> fbExtra, retryText;

        // explorer state
        float explorerMg = 6f;
        Slider explorerSlider;

        // ------------------------------------------------------------------
        void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            SimAssets.Init();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (simCamera == null && root.name == "SimCamera") simCamera = root.GetComponent<Camera>();
                if (vuforiaCameraObject == null && root.name == "VuforiaARCamera") vuforiaCameraObject = root;
            }
            if (simCamera == null) simCamera = Camera.main;
            CamRef.Active = simCamera;

            ward = Ward.Build(null);
            monitor = gameObject.AddComponent<VitalsMonitor>();
            monitor.ward = ward;
            labelsOn = lastShowLabels = AppSettings.ShowLabels;
            ward.SetLabelsVisible(labelsOn);

            modes = new List<TrackingMode>
            {
                gameObject.AddComponent<ARFoundationMode>(),
                gameObject.AddComponent<MarkerMode>(),
                gameObject.AddComponent<CameraOverlayMode>(),
                gameObject.AddComponent<FreeOrbitMode>(),
            };
            foreach (var m in modes) { m.Ctl = this; m.enabled = false; }

            BuildHud();
            steps = ScenarioData.Build();
            StartScenario();

            L10n.Changed += OnLookChanged;
            Theme.Changed += OnLookChanged;
            AppSettings.Changed += OnSettingsChanged;

            // Start in the 3D view while the phone's AR support is checked, then pick the student's
            // preferred mode (Settings) or automatically: ARCore/ARKit -> markerless Surface (AR Foundation),
            // otherwise Vuforia marker -> Camera (gyro) -> 3D.
            SetMode(modes.First(m => m is FreeOrbitMode));
            Toast("Checking AR support on this phone...", 2f);
            StartCoroutine(ARFoundationMode.Probe(ok =>
            {
                if (this == null) return;
                probed = true; probeOk = ok;
                var chosen = PreferredMode() ?? AutoMode();
                SetMode(chosen);
                Toast(ok ? L10n.T("ARCore found. Using Surface AR, no marker needed.")
                         : string.Format(L10n.T("This phone has no ARCore. Using {0}."), L10n.T(chosen.Label)), 3f);
            }));
        }

        void OnDestroy()
        {
            L10n.Changed -= OnLookChanged;
            Theme.Changed -= OnLookChanged;
            AppSettings.Changed -= OnSettingsChanged;
            if (mode != null) { mode.SetTorch(false); mode.Exit(ward); }
        }

        void OnLookChanged() => rebuildPending = true;

        void OnSettingsChanged()
        {
            bool show = AppSettings.ShowLabels;
            if (show != lastShowLabels)
            {
                lastShowLabels = show;
                labelsOn = show;
                if (ward != null) ward.SetLabelsVisible(labelsOn);
                SetLabelsIcon();
            }
        }

        // QA hooks used by AutoShot / DemoRecorder
        public void DebugShowStep(int i) { if (tab != Tab.Scenario) SetTab(Tab.Scenario); ShowStep(Mathf.Clamp(i, 0, steps.Length - 1), true); }
        public void DebugCollapse() => ToggleSheet();
        public void DebugExplorer(float mg)
        {
            explorerMg = mg;
            if (tab == Tab.Explorer && explorerSlider != null) explorerSlider.value = mg;   // no rebuild: the panel stays still
            else SetTab(Tab.Explorer);
        }
        public void DebugDebrief() { SetTab(Tab.Scenario); stepIndex = steps.Length - 1; ShowStep(steps.Length, true); }
        public void DebugFullScreen(bool on) => SetFullScreen(on, true);
        public void DebugReplay() => ReplayStep();

        // ------------------------------------------------------------------ modes
        TrackingMode PreferredMode()
        {
            var preferred = AppSettings.PreferredARMode;          // PlayerPrefs "tracking_mode_user", "" = automatic
            if (string.IsNullOrEmpty(preferred)) return null;
            return modes.FirstOrDefault(m => m.Short == preferred && m.Available && !(m is FreeOrbitMode && preferred != "3D"));
        }

        TrackingMode AutoMode()
        {
            if (probeOk) return modes.First(m => m is ARFoundationMode);
            return modes.FirstOrDefault(m => m is MarkerMode && m.Available)
                   ?? modes.FirstOrDefault(m => m is CameraOverlayMode && m.Available)
                   ?? modes.First(m => m is FreeOrbitMode);
        }

        void SetMode(TrackingMode m)
        {
            if (mode == m) return;
            if (mode != null) { if (torchOn) mode.SetTorch(false); mode.Exit(ward); }
            torchOn = false;
            SetTorchVisual();
            if (!m.UsesVuforia) VuforiaSession.Release(this);
            mode = m;
            mode.enabled = true;
            mode.Enter(ward);
            CamRef.Active = mode.Cam;
            SetModeLabel();
            if (!Calm && modeLabel != null) AppearAnim.Apply(modeLabel.transform.parent, 0f, 0.85f);
            PlayerPrefs.SetString("tracking_mode", mode.Short);
            Toast(mode.Label);
        }

        void SetModeLabel()
        {
            if (modeLabel != null) modeLabel.text = string.Format(L10n.T("AR mode: {0}"), L10n.T(mode != null ? mode.Short : "3D"));
        }

        GameObject modeMenu;
        Button torchBtn;
        bool torchOn;
        Image torchIcon, labelsIcon;

        void ToggleTorch()
        {
            bool want = !torchOn;
            bool ok = mode != null && mode.SetTorch(want);
            torchOn = ok && want;
            SetTorchVisual();
            if (want && !ok)
                Toast(mode is FreeOrbitMode ? L10n.T("The 3D view does not use the camera, so there is no flashlight.")
                    : string.Format(L10n.T("The flashlight does not work in {0} mode on this phone. Try Surface or Marker mode."), L10n.T(mode != null ? mode.Short : "")), 4f);
        }

        void SetTorchVisual()
        {
            if (torchBtn == null) return;
            ((Image)torchBtn.targetGraphic).color = torchOn ? Theme.Highlight : Theme.HudButton;
            if (torchIcon != null) torchIcon.color = torchOn ? Theme.Ink : Color.white;
        }

        void SetLabelsIcon()
        {
            if (labelsIcon != null) labelsIcon.color = labelsOn ? Color.white : new Color(1, 1, 1, 0.35f);
        }

        void CloseModeMenu() { if (modeMenu != null) Destroy(modeMenu); modeMenu = null; }

        void CycleMode()
        {
            if (modeMenu != null) { CloseModeMenu(); return; }
            var bg = UIKit.MakeImage(canvas.transform, new Color(0, 0, 0, 0.6f), false, "ModeMenu");
            UIKit.Stretch(bg.rectTransform);
            modeMenu = bg.gameObject;
            var close = modeMenu.AddComponent<Button>();
            close.onClick.AddListener(CloseModeMenu);
            var cardImg = UIKit.MakeImage(bg.transform, Theme.Panel, true, "ModeCard");
            var card = cardImg.rectTransform;
            UIKit.VStack(card, 18, 36);
            if (!Calm) AppearAnim.Apply(card, 0f, 0.9f);
            UIKit.Anchor(card, new Vector2(0.06f, 0.5f), new Vector2(0.94f, 0.5f), Vector2.zero, Vector2.zero);
            card.pivot = new Vector2(0.5f, 0.5f);
            var fit = card.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UIKit.MakeText(card, "Choose AR mode", 42, Theme.Text, FontStyle.Bold);
            var info = new Dictionary<string, string>
            {
                { "Surface", "Uses Google ARCore, no marker and no watermark. Scan a table or the floor and tap to place the bed. Pinch or use + and - to resize. Tap Recenter to move it." },
                { "Marker", "Uses Vuforia. Point the camera at the printed MgSO4 AR marker. Works without ARCore and may show a Vuforia watermark." },
                { "Camera", "Uses the camera and the gyroscope, no marker. Works on almost every phone." },
                { "3D", "No camera. Drag to turn the view and pinch to zoom." },
            };
            foreach (var m in modes)
            {
                var mm = m;
                bool avail = m.Available;
                string label = L10n.T(m.Label) + (avail ? "" : "\n<size=24>" + L10n.T("Not available on this phone") + "</size>");
                string desc = info.TryGetValue(m.Short, out var d) ? L10n.T(d) : "";
                var b = UIKit.MakeButton(card, label + "\n<size=26>" + desc + "</size>", m == mode ? Theme.Primary : Theme.Card, () =>
                {
                    CloseModeMenu();
                    if (mm.Available) { AppSettings.PreferredARMode = mm.Short; SetMode(mm); }
                }, 32, -1, null, TextAnchor.MiddleLeft);
                b.interactable = avail;
            }
            bool auto = string.IsNullOrEmpty(AppSettings.PreferredARMode);
            UIKit.MakeButton(card, auto ? "Choose automatically (current setting)" : "Choose automatically",
                Theme.Neutral, () =>
                {
                    CloseModeMenu();
                    AppSettings.PreferredARMode = "";
                    if (probed) SetMode(AutoMode());
                }, 30, 96);
        }

        TrackingMode Fallback(TrackingMode failed)
        {
            // no ARCore -> Vuforia marker; Vuforia failure -> Camera (gyro); last resort 3D
            if (failed is ARFoundationMode)
            {
                var marker = modes.FirstOrDefault(m => m is MarkerMode && m.Available);
                if (marker != null) return marker;
            }
            return modes.FirstOrDefault(m => m is CameraOverlayMode && m != failed && m.Available)
                ?? modes.First(m => m is FreeOrbitMode);
        }

        public void OnTrackingFailed(TrackingMode failed, string message)
        {
            if (mode == failed) SetMode(Fallback(failed));
            Toast(message, 6f);
        }

        public void OnVuforiaFailed(string message)
        {
            if (mode != null && mode.UsesVuforia) SetMode(Fallback(mode));
            Toast(L10n.T(message) + " " + string.Format(L10n.T("Switched to {0} mode."), L10n.T(mode != null ? mode.Short : "3D")), 6f);
        }

        // ------------------------------------------------------------------ HUD
        /// <summary>HUD glass over the camera: the original glass in Classic, the bedside monitor colour otherwise.</summary>
        static Color HudGlass
        {
            get
            {
                if (Theme.IsClassic) return Theme.Hud;
                var c = Theme.MonitorBg; c.a = 0.84f;
                return c;
            }
        }

        Button HudIconButton(Transform parent, string icon, System.Action onClick, out Image iconImg, float w = 100)
        {
            var b = UIKit.MakeButton(parent, "", Theme.HudButton, onClick, 24, 96);
            UIKit.LE(b, 96, 96, -1, w);
            iconImg = UIKit.MakeIcon(b.transform, icon, Color.white, 46);
            iconImg.rectTransform.anchorMin = iconImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return b;
        }

        /// <summary>Full-screen icon drawn from bars: corners pointing out (enter) or in (exit).</summary>
        static void CornersIcon(Transform parent, float size, bool inward, Color c)
        {
            var root = UIKit.NewRect("Corners", parent);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(size, size);
            var le = root.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size; le.preferredHeight = le.minHeight = size;
            float h = size * 0.5f, L = size * 0.36f, th = Mathf.Max(3f, size * 0.1f);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sy in new[] { -1f, 1f })
                {
                    Vector2 v = inward ? new Vector2(sx * h * 0.25f, sy * h * 0.25f) : new Vector2(sx * h, sy * h);
                    float dir = inward ? 1f : -1f;        // arms point away from the centre (exit) or towards it (enter)
                    Bar(root, c, new Vector2(v.x + dir * sx * L * 0.5f, v.y + dir * sy * th * 0.5f), new Vector2(L, th));
                    Bar(root, c, new Vector2(v.x + dir * sx * th * 0.5f, v.y + dir * sy * L * 0.5f), new Vector2(th, L));
                }
        }

        static void Bar(RectTransform parent, Color c, Vector2 center, Vector2 size)
        {
            var img = UIKit.MakeImage(parent, c, false, "Bar");
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = center;
            rt.sizeDelta = size;
        }

        Text[] vitalVals;
        Widgets.Segmented tabsSeg;
        EcgGraphic stripEcg;
        RectTransform sheetShadow;
        const float SheetTop = 0.47f, SheetCollapsed = 0.045f;

        void BuildHud()
        {
            canvas = UIKit.CreateCanvas("HUD", 10);
            safe = UIKit.SafeRoot(canvas);
            var glass = HudGlass;

            // chrome groups: everything except the scene slides away in full screen
            topChrome = UIKit.Stretch(UIKit.NewRect("TopChrome", safe));
            topCg = topChrome.gameObject.AddComponent<CanvasGroup>();
            bottomChrome = UIKit.Stretch(UIKit.NewRect("BottomChrome", safe));
            bottomCg = bottomChrome.gameObject.AddComponent<CanvasGroup>();

            // --- top row: Back pill | flash | labels | "AR mode: Surface" pill | full screen
            var topRow = UIKit.NewRect("TopRow", topChrome);
            UIKit.Anchor(topRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -116), new Vector2(-18, -18));
            var h = UIKit.HStack(topRow, 12);
            h.childForceExpandWidth = false; h.childAlignment = TextAnchor.MiddleLeft;
            var back = UIKit.MakeButton(topRow, "", glass, () => SceneManager.LoadScene("Menu"), 28, 92);
            UIKit.LE(back, 92, 92, -1, 190);
            var bh = back.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.padding = new RectOffset(22, 26, 0, 0); bh.spacing = 10; bh.childAlignment = TextAnchor.MiddleCenter;
            bh.childControlWidth = bh.childControlHeight = true; bh.childForceExpandWidth = bh.childForceExpandHeight = false;
            Destroy(back.Label().gameObject);
            UIKit.MakeIcon(back.transform, "back", Color.white, 36);
            UIKit.MakeText(back.transform, "Back", 30, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            torchBtn = HudIconButton(topRow, "flash", ToggleTorch, out torchIcon, 92);
            HudIconButton(topRow, "tag", ToggleLabels, out labelsIcon, 92);
            if (ScreenShare.Available)      // new app, Bedside design only (ScreenShare.cs)
            {
                Button shotBtn = null;
                shotBtn = HudIconButton(topRow, "camera", () => ScreenShare.Take(m => Toast(m), shotBtn != null ? shotBtn.gameObject : null), out _, 92);
            }
            var spacer = UIKit.NewRect("Flex", topRow); UIKit.LE(spacer, -1, -1, -1, -1, 1);
            var modeBtn = UIKit.MakeButton(topRow, "", glass, CycleMode, 26, 92);
            UIKit.LE(modeBtn, 92, 92, -1, 300);
            var mh = modeBtn.gameObject.AddComponent<HorizontalLayoutGroup>();
            mh.padding = new RectOffset(20, 20, 0, 0); mh.spacing = 10; mh.childAlignment = TextAnchor.MiddleCenter;
            mh.childControlWidth = true; mh.childControlHeight = true; mh.childForceExpandWidth = false; mh.childForceExpandHeight = false;
            Destroy(modeBtn.Label().gameObject);
            UIKit.MakeIcon(modeBtn.transform, "layers", Color.white, 36);
            modeLabel = UIKit.MakeText(modeBtn.transform, "", 26, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            modeLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var chev = UIKit.MakeIcon(modeBtn.transform, "chevron", new Color(1, 1, 1, 0.7f), 26);
            chev.rectTransform.localEulerAngles = new Vector3(0, 0, -90);
            var fsBtn = UIKit.MakeButton(topRow, "", glass, () => SetFullScreen(true, false), 24, 92);
            UIKit.LE(fsBtn, 92, 92, -1, 92);
            CornersIcon(fsBtn.transform, 38, false, Color.white);

            // --- vitals monitor card: labelled columns with coloured values + live ECG
            var strip = UIKit.MakeImage(topChrome, glass, true, "Vitals");
            UIKit.Anchor(strip.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -268), new Vector2(-18, -130));
            var cols = UIKit.NewRect("Cols", strip.transform);
            UIKit.Stretch(cols, 14, 10, 14, 26);
            UIKit.HStack(cols, 4);
            string[] names = { "HR", "BP", "SpO2", "RR", "Urine", "Reflex" };
            Color[] colours = { Theme.VitalGreen, Theme.VitalRed, Theme.VitalCyan, Theme.VitalYellow, Color.white, Theme.VitalYellow };
            vitalVals = new Text[names.Length];
            for (int k = 0; k < names.Length; k++)
            {
                var c = UIKit.NewRect(names[k], cols);
                UIKit.VStack(c, 0, 0, TextAnchor.UpperCenter);
                UIKit.LE(c, -1, -1, -1, -1, k == 1 ? 1.5f : 1f);
                UIKit.MakeText(c, names[k], 21, new Color(1, 1, 1, 0.6f), FontStyle.Normal, TextAnchor.MiddleCenter);
                vitalVals[k] = UIKit.MakeText(c, "--", 38, colours[k], FontStyle.Bold, TextAnchor.MiddleCenter);
                vitalVals[k].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            var ecgRt = UIKit.NewRect("ECG", strip.transform);
            UIKit.Anchor(ecgRt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 4), new Vector2(-20, 30));
            stripEcg = ecgRt.gameObject.AddComponent<EcgGraphic>();
            var ecgCol = Theme.VitalGreen; ecgCol.a = 0.8f;
            stripEcg.color = ecgCol; stripEcg.Thickness = 2.5f; stripEcg.raycastTarget = false;

            // --- right-side tools: recenter, +, -
            var tools = UIKit.NewRect("Tools", topChrome);
            UIKit.Anchor(tools, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-104, -600), new Vector2(-18, -290));
            UIKit.VStack(tools, 14, 0);
            var recenter = UIKit.MakeButton(tools, "", glass, () => mode?.Recenter(), 26, 86);
            var ri = UIKit.MakeIcon(recenter.transform, "recenter", Color.white, 44);
            ri.rectTransform.anchorMin = ri.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            UIKit.MakeButton(tools, "+", glass, () => ResizeWard(1.25f), 48, 86, Color.white);
            UIKit.MakeButton(tools, "-", glass, () => ResizeWard(0.8f), 48, 86, Color.white);

            // --- hint pill (sits just above the sheet; steady, no pulsing)
            var hint = UIKit.MakeImage(bottomChrome, glass, true, "Hint");
            hintBox = hint.rectTransform;
            hintText = UIKit.MakeText(hint.transform, "", 27, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(hintText.rectTransform, 26, 6, 26, 6);
            hintBox.gameObject.SetActive(false);

            // --- bottom sheet: handle, segmented tabs, scrolling content
            var shadow = UIKit.NewRect("Shadow", bottomChrome).gameObject.AddComponent<Image>();
            shadow.sprite = UIKit.ShadowSprite; shadow.type = Image.Type.Sliced; shadow.raycastTarget = false;
            shadow.color = new Color(1, 1, 1, Theme.IsDark ? 0.25f : 0.6f);
            sheetShadow = shadow.rectTransform;
            var sh = UIKit.MakeImage(bottomChrome, Theme.Panel, true, "Sheet");
            sheet = sh.rectTransform;
            var collapse = UIKit.MakeButton(sheet, "", new Color(1, 1, 1, 0.01f), ToggleSheet, 24, 54);
            var crt = (RectTransform)collapse.transform;
            UIKit.Anchor(crt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -54), Vector2.zero);
            var handle = UIKit.MakeImage(crt, Theme.Border, true, "Handle");
            handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0.5f, 0.55f);
            handle.rectTransform.sizeDelta = new Vector2(110, 12);
            var segHolder = UIKit.NewRect("Tabs", sheet);
            UIKit.Anchor(segHolder, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -142), new Vector2(-30, -54));
            UIKit.VStack(segHolder, 0, 0);
            tabsSeg = Widgets.MakeSegmented(segHolder, new[] { "Clinical scenario", "Toxicity explorer" }, k => SetTab(k == 0 ? Tab.Scenario : Tab.Explorer), 84);
            if (tab == Tab.Explorer) tabsSeg.Select(1);
            sheetContent = UIKit.MakeScroll(sheet, out sheetScroll, 22, 30);
            UIKit.Stretch((RectTransform)sheetScroll.transform, 0, 150, 0, 0);

            // --- toast (outside the chrome so it also shows in full screen)
            var toast = UIKit.MakeImage(safe, new Color(0.05f, 0.09f, 0.14f, 0.94f), true, "Toast");
            toastBox = toast.rectTransform;
            toastText = UIKit.MakeText(toast.transform, "", 28, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(toastText.rectTransform, 24, 8, 24, 8);
            toastBox.gameObject.SetActive(false);

            // --- small "Exit full screen" pill in the top corner
            var exit = UIKit.MakeButton(safe, "", new Color(0.05f, 0.09f, 0.14f, 0.86f), () => SetFullScreen(false, false), 24, 76);
            exitFsBtn = (RectTransform)exit.transform;
            Destroy(exit.GetComponent<LayoutElement>());
            exitFsBtn.pivot = new Vector2(1, 1);
            UIKit.Anchor(exitFsBtn, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -94), new Vector2(-18, -18));
            var eh = exit.gameObject.AddComponent<HorizontalLayoutGroup>();
            eh.padding = new RectOffset(20, 24, 0, 0); eh.spacing = 12; eh.childAlignment = TextAnchor.MiddleCenter;
            eh.childControlWidth = eh.childControlHeight = true; eh.childForceExpandWidth = eh.childForceExpandHeight = false;
            var efit = exit.gameObject.AddComponent<ContentSizeFitter>();
            efit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            Destroy(exit.Label().gameObject);
            CornersIcon(exit.transform, 30, true, new Color(1, 1, 1, 0.9f));
            var et = UIKit.MakeText(exit.transform, "Exit full screen", 24, new Color(1, 1, 1, 0.92f), FontStyle.Bold, TextAnchor.MiddleLeft);
            et.horizontalOverflow = HorizontalWrapMode.Overflow;
            exitCg = exit.gameObject.AddComponent<CanvasGroup>();

            LayoutSheet(true);
            ApplyFullScreen(fullScreen ? 1f : 0f);
            SetModeLabel();
            SetTorchVisual();
            SetLabelsIcon();
        }

        /// <summary>Rebuilds the HUD and the panel with the current language, theme and design.</summary>
        void RebuildUI()
        {
            rebuildPending = false;
            CloseModeMenu();
            if (fsAnim != null) { StopCoroutine(fsAnim); fsAnim = null; }
            fsF = fullScreen ? 1f : 0f;
            if (canvas != null) { canvas.gameObject.SetActive(false); Destroy(canvas.gameObject); }
            explorerSlider = null;
            BuildHud();
            RenderSheet();
            if (!string.IsNullOrEmpty(toastMsg) && Time.time < toastUntil) Toast(toastMsg, toastUntil - Time.time);
        }

        void RenderSheet()
        {
            if (tab == Tab.Explorer) ShowExplorer();
            else if (debriefSaved) ShowDebriefView(false);
            else ShowStep(stepIndex, false);
        }

        void ResizeWard(float f)
        {
            if (mode != null && mode.Resize(f)) return;
            Toast(mode is ARFoundationMode ? "Place the bed first: tap the ring on the surface."
                : mode is CameraOverlayMode ? "Resizing does not work in Camera mode."
                : "Point the camera at the marker first.", 2.5f);
        }

        void LayoutSheet(bool instant = false)
        {
            var max = new Vector2(1, sheetCollapsed ? SheetCollapsed : SheetTop);
            if (instant || Calm) { sheet.anchorMin = Vector2.zero; sheet.anchorMax = max; sheet.offsetMin = sheet.offsetMax = Vector2.zero; }
            else { sheet.offsetMin = sheet.offsetMax = Vector2.zero; AnchorTween.To(sheet, Vector2.zero, max, 0.32f); }
            sheetScroll.gameObject.SetActive(!sheetCollapsed);
            float y = sheetCollapsed ? SheetCollapsed : SheetTop;
            UIKit.Anchor(hintBox, new Vector2(0, y), new Vector2(1, y), new Vector2(70, 24), new Vector2(-70, 112));
            LayoutToast();
        }

        void LayoutToast()
        {
            if (toastBox == null) return;
            if (fullScreen)
                UIKit.Anchor(toastBox, new Vector2(0, 0), new Vector2(1, 0), new Vector2(80, 70), new Vector2(-80, 170));
            else
            {
                float y = sheetCollapsed ? SheetCollapsed : SheetTop;
                UIKit.Anchor(toastBox, new Vector2(0, y), new Vector2(1, y), new Vector2(60, 130), new Vector2(-60, 236));
            }
        }

        // ------------------------------------------------------------------ full screen
        void SetFullScreen(bool on, bool instant)
        {
            if (fullScreen == on && fsAnim == null) { ApplyFullScreen(on ? 1f : 0f); return; }
            fullScreen = on;
            CloseModeMenu();
            if (fsAnim != null) { StopCoroutine(fsAnim); fsAnim = null; }
            LayoutToast();
            if (instant || Calm) ApplyFullScreen(on ? 1f : 0f);
            else fsAnim = StartCoroutine(FullScreenAnim(on ? 1f : 0f));
            if (!instant) Haptics.Tap();
        }

        IEnumerator FullScreenAnim(float to)
        {
            float from = fsF, t = 0f;
            const float dur = 0.25f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                ApplyFullScreen(Mathf.Lerp(from, to, Ease.OutCubic(t / dur)));
                yield return null;
            }
            ApplyFullScreen(to);
            fsAnim = null;
        }

        /// <summary>f = 0: everything shown; f = 1: only the scene (and the exit pill) remains.</summary>
        void ApplyFullScreen(float f)
        {
            fsF = f;
            if (topChrome == null) return;
            float hgt = safe != null && safe.rect.height > 1 ? safe.rect.height : 1920f;
            topChrome.anchoredPosition = new Vector2(0, f * 320f);
            bottomChrome.anchoredPosition = new Vector2(0, -f * hgt * 0.5f);
            topCg.alpha = bottomCg.alpha = 1f - f;
            topCg.blocksRaycasts = bottomCg.blocksRaycasts = f < 0.5f;
            topChrome.gameObject.SetActive(f < 0.999f);
            bottomChrome.gameObject.SetActive(f < 0.999f);
            exitCg.alpha = f;
            exitCg.blocksRaycasts = f > 0.5f;
            exitFsBtn.gameObject.SetActive(f > 0.001f);
        }

        // ------------------------------------------------------------------ per-frame
        void LateUpdate()
        {
            if (rebuildPending) RebuildUI();
            float target = SheetFracTarget;
            sheetFrac = Calm ? target : Mathf.Lerp(sheetFrac, target, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            if (sheetShadow != null && sheet != null)
            {
                sheetShadow.anchorMin = sheet.anchorMin; sheetShadow.anchorMax = sheet.anchorMax;
                sheetShadow.offsetMin = new Vector2(-30, -30); sheetShadow.offsetMax = new Vector2(30, 24);
            }
            if (stripEcg != null && monitor != null)
            {
                stripEcg.Bpm = Mathf.Max(30f, monitor.Current.hr);
                stripEcg.Flat = monitor.Target.hr <= 0.5f;
            }
        }

        void ToggleSheet() { sheetCollapsed = !sheetCollapsed; LayoutSheet(); Haptics.Tap(); }

        readonly SwipeTracker swipe = new SwipeTracker();

        /// <summary>Swipe gestures: on the panel left/right switches tabs, down/up hides/shows it.</summary>
        void HandleSwipes()
        {
            var dir = swipe.Update();
            if (dir == SwipeDir.None || modeMenu != null || fullScreen) return;
            var s0 = swipe.StartPos;
            float sheetTopPx = Screen.height * (sheetCollapsed ? SheetCollapsed : SheetTop) + 20;
            bool onSheet = s0.y <= sheetTopPx;
            if (!onSheet) { if (dir == SwipeDir.Up && sheetCollapsed && s0.y < Screen.height * 0.3f) ToggleSheet(); return; }
            bool rtl = L10n.IsRTL;
            switch (dir)
            {
                case SwipeDir.Left:
                    if (!rtl && tab == Tab.Scenario) { SetTab(Tab.Explorer); Haptics.Tap(); }
                    else if (rtl && tab == Tab.Explorer) { SetTab(Tab.Scenario); Haptics.Tap(); }
                    break;
                case SwipeDir.Right:
                    if (!rtl && tab == Tab.Explorer) { SetTab(Tab.Scenario); Haptics.Tap(); }
                    else if (rtl && tab == Tab.Scenario) { SetTab(Tab.Explorer); Haptics.Tap(); }
                    break;
                case SwipeDir.Down:
                    // only collapse when the list is scrolled to the top (otherwise it is a scroll gesture)
                    if (!sheetCollapsed && (sheetScroll.verticalNormalizedPosition > 0.98f || s0.y > sheetTopPx - Screen.height * 0.12f)) ToggleSheet();
                    break;
                case SwipeDir.Up: if (sheetCollapsed) ToggleSheet(); break;
            }
        }

        void ToggleLabels()
        {
            labelsOn = !labelsOn;
            ward.SetLabelsVisible(labelsOn);
            SetLabelsIcon();
            Toast(labelsOn ? "Labels shown" : "Labels hidden", 1.2f);
        }

        public void Toast(string msg, float secs = 2.5f)
        {
            if (string.IsNullOrEmpty(msg)) return;
            toastMsg = msg;
            toastUntil = Time.time + secs;
            if (toastText == null) return;
            toastText.text = L10n.T(msg);
            toastBox.gameObject.SetActive(true);
            if (!Calm) AppearAnim.Apply(toastBox, 0f, 0.9f);
        }

        bool scenarioSeizing;      // seizure state of the scenario while the explorer is open

        void SetTab(Tab t)
        {
            var prevTab = tab;
            if (prevTab == Tab.Scenario && t == Tab.Explorer)
            {
                if (replayCo != null) { StopCoroutine(replayCo); replayCo = null; }
                StopBriefSeizure();
                scenarioSeizing = ward.Seizing;
            }
            tab = t;
            if (tabsSeg != null && tabsSeg.Index != (t == Tab.Scenario ? 0 : 1)) tabsSeg.Select(t == Tab.Scenario ? 0 : 1);
            if (sheetCollapsed) ToggleSheet();
            if (t == Tab.Scenario)
            {
                explorerSlider = null;
                monitor.ShowMgOnMonitor = false;
                for (int k = Mathf.Min(stepIndex, steps.Length - 1); k >= 0; k--)
                    if (steps[k].Vitals.HasValue) { monitor.SetTarget(steps[k].Vitals.Value); break; }
                if (prevTab == Tab.Explorer) ward.Seizing = scenarioSeizing && !debriefSaved;
                RenderSheet();
            }
            else ShowExplorer();
            if (prevTab != t && !Calm) PageSlide.In(sheetContent, (t == Tab.Explorer ? 1 : -1) * (L10n.IsRTL ? -1 : 1));
        }

        static bool BackPressed()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#elif ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return false;
#endif
        }

        void Update()
        {
            if (canvas == null) return;
            // Android back: leave full screen first, then close the mode menu, then go back to the menu
            if (BackPressed())
            {
                if (fullScreen) SetFullScreen(false, false);
                else if (modeMenu != null) CloseModeMenu();
                else { SceneManager.LoadScene("Menu"); return; }
            }

            string hint = mode != null ? mode.Hint : null;
            if (string.IsNullOrEmpty(hint) && mode != null && !(mode is FreeOrbitMode) && MotionSense.Intensity > 0.55f)
                hint = "Hold the phone steady for better tracking.";
            hintBox.gameObject.SetActive(!string.IsNullOrEmpty(hint));
            if (!string.IsNullOrEmpty(hint)) { var tr = L10n.T(hint); if (hintText.text != tr) hintText.text = tr; }
            if (toastBox.gameObject.activeSelf && Time.time > toastUntil) toastBox.gameObject.SetActive(false);

            UpdateVitalsStrip();
            HandleSwipes();

            // taps on 3D objects (also in full screen)
            if (PointerInput.Down(out var pos) && !UIKit.OverUI(pos))
            {
                var cam = mode != null ? mode.Cam : simCamera;
                if (cam != null && cam.isActiveAndEnabled)
                {
                    var ray = cam.ScreenPointToRay(pos);
                    if (Physics.Raycast(ray, out var hit, 100f))
                    {
                        var it = hit.collider.GetComponentInParent<Interactable>();
                        if (it != null) OnItemTapped(it.Id);
                    }
                }
            }
        }

        float nextSeizureBuzz;

        void UpdateVitalsStrip()
        {
            if (ward.Seizing && Time.time > nextSeizureBuzz) { Haptics.Seizure(); nextSeizureBuzz = Time.time + 1.6f; }
            var c = monitor.Current;
            bool explorer = tab == Tab.Explorer;
            bool alive = explorer || monitor.Target.hr > 0;
            int rf = monitor.Target.reflex;
            // the texts are rebuilt only when a shown value changes (no new strings every frame)
            int key = Hash(Mathf.RoundToInt(c.hr), Mathf.RoundToInt(c.sys), Mathf.RoundToInt(c.dia), Mathf.RoundToInt(c.spo2),
                Mathf.RoundToInt(c.rr), Mathf.RoundToInt(c.urine), rf,
                (alive ? 1 : 0) | (explorer ? 2 : 0) | (assessed.Contains("chest") ? 4 : 0) | (assessed.Contains("urine") ? 8 : 0) | (assessed.Contains("knee") ? 16 : 0));
            if (vitalVals == lastVitalTexts && key == lastVitalsKey) return;
            lastVitalTexts = vitalVals; lastVitalsKey = key;
            const string Q = "?";
            vitalVals[0].text = alive ? $"{c.hr:0}" : "--";
            vitalVals[1].text = alive ? $"{c.sys:0}/{c.dia:0}" : "--";
            vitalVals[2].text = alive ? $"{c.spo2:0}%" : "--";
            vitalVals[3].text = explorer || assessed.Contains("chest") ? $"{c.rr:0}" : Q;
            vitalVals[4].text = explorer || assessed.Contains("urine") ? $"{c.urine:0}<size=20>mL/h</size>" : Q;
            vitalVals[5].text = explorer || assessed.Contains("knee") ? (rf == 0 ? "0" : rf + "+") : Q;
            vitalVals[1].color = c.sys >= 160 || c.dia >= 110 ? Theme.VitalRed : Color.Lerp(Theme.VitalRed, Color.white, 0.4f);
            vitalVals[2].color = c.spo2 < 94 ? Theme.VitalRed : Theme.VitalCyan;
            vitalVals[3].color = (explorer || assessed.Contains("chest")) && c.rr < 16 ? Theme.VitalRed : Theme.VitalYellow;
            vitalVals[5].color = (explorer || assessed.Contains("knee")) && rf == 0 ? Theme.VitalRed : Theme.VitalYellow;
        }

        int lastVitalsKey;
        Text[] lastVitalTexts;          // the strip of the current HUD (a rebuild makes new texts)

        static int Hash(int a, int b, int c, int d, int e, int f, int g, int flags)
        {
            unchecked { return ((((((((17 * 31 + a) * 31 + b) * 31 + c) * 31 + d) * 31 + e) * 31 + f) * 31 + g) * 31) + flags; }
        }

        string ItemName(string id) => ward.Items.TryGetValue(id, out var it) ? L10n.T(it.DisplayName) : id;

        // ------------------------------------------------------------------ taps
        void OnItemTapped(string id)
        {
            Haptics.Click();
            var step = tab == Tab.Scenario && stepIndex < steps.Length ? steps[stepIndex] : null;
            bool isTapStep = step != null && step.Kind == StepKind.Tap && !stepDone;

            if (isTapStep && step.Targets.Contains(id))
            {
                if (tapped.Contains(id)) return;
                if (step.Ordered)
                {
                    var next = step.Targets.First(t => !tapped.Contains(t));
                    if (next != id)
                    {
                        attempts++;
                        Toast(string.Format(L10n.T("Not yet. Follow the checklist order. Next: {0}"), ItemName(next)), 3f);
                        return;
                    }
                }
                tapped.Add(id);
                PerformAction(id, step);
                UpdateTapChecklist(step);
                if (step.Targets.All(t => tapped.Contains(t))) StartCoroutine(CompleteTapStep(step));
                return;
            }

            // free exploration: assessments always allowed
            switch (id)
            {
                case "knee":
                case "chest":
                case "urine":
                case "monitor":
                    PerformAction(id, step);
                    break;
                default:
                    if (ward.Items.ContainsKey(id))
                        Toast(isTapStep ? string.Format(L10n.T("{0} is not needed for this step."), ItemName(id)) : ItemName(id));
                    if (isTapStep) attempts++;
                    break;
            }
        }

        void PerformAction(string id, ScenarioStep step)
        {
            var v = monitor.Target;
            var ci = CultureInfo.InvariantCulture;
            switch (id)
            {
                case "knee":
                    ward.Kick(v.reflex);
                    assessed.Add("knee");
                    Toast(string.Format(L10n.T("Patellar reflex: {0}"), L10n.T(Vitals.ReflexText(v.reflex))), 3f);
                    break;
                case "chest":
                    assessed.Add("chest");
                    Toast(string.Format(L10n.T("Respirations counted for 1 minute: {0}/min"), v.rr.ToString("0", ci)), 3f);
                    break;
                case "urine":
                    assessed.Add("urine");
                    Toast(string.Format(L10n.T("Urine output in the last hour: {0} mL"), v.urine.ToString("0", ci)), 3f);
                    break;
                case "monitor":
                    assessed.Add("monitor");
                    Toast(string.Format(L10n.T("Monitor: HR {0}, BP {1}/{2}, SpO2 {3}%"), v.hr.ToString("0", ci), v.sys.ToString("0", ci), v.dia.ToString("0", ci), v.spo2.ToString("0", ci)), 3f);
                    break;
                case "water":
                    syringeFill = 12f / 20f; ward.SetSyringeFill(syringeFill);
                    Toast("You drew 12 mL of sterile water into the 20 mL syringe.");
                    break;
                case "mgso4":
                    if (step != null && step.Id == "S10") { syringeFill = 10f / 20f; Toast("You drew 10 mL of MgSO4 50% (5 g)."); }
                    else { syringeFill = 1f; Toast("You added 8 mL of MgSO4 50%. The syringe now holds 20 mL of 20% (4 g)."); }
                    ward.SetSyringeFill(syringeFill);
                    break;
                case "lignocaine":
                    syringeFill = 11f / 20f; ward.SetSyringeFill(syringeFill);
                    Toast("You added 1 mL of lignocaine 2% to the 5 g of MgSO4.");
                    break;
                case "syringe":
                    Toast("Syringe labelled: MgSO4 4 g in 20 mL (20%).");
                    break;
                case "pump":
                    pumpRunning = false;
                    ward.SetPump(pumpRate, false);
                    Toast("Infusion stopped.");
                    break;
                case "o2":
                    ward.SetOxygen(true);
                    var t = monitor.Target; t.spo2 = Mathf.Max(t.spo2, 94f); monitor.SetTarget(t);
                    Toast("Oxygen is on by face mask.");
                    break;
                case "cagluc":
                    Toast("Calcium gluconate 10%, 10 mL (1 g), is drawn up.");
                    break;
                case "hammer":
                    Toast("Reflex hammer. Tap the knee to test the patellar reflex.");
                    break;
            }
        }

        IEnumerator CompleteTapStep(ScenarioStep step)
        {
            stepDone = true;
            ward.Highlight(null);
            yield return new WaitForSeconds(0.8f * Pace);
            if (stepIndex >= steps.Length || steps[stepIndex] != step) yield break;
            float pts = Mathf.Max(0f, step.Points - Mathf.Max(0, attempts) * 2f);
            Record(step, pts, attempts == 0);
            ShowFeedback(true, step, pts);
        }

        // ------------------------------------------------------------------ scenario
        void StartScenario()
        {
            stepIndex = 0;
            debriefSaved = false;
            records.Clear();
            hintSteps.Clear();
            optionOrder.Clear();     // a new session reshuffles the options
            sessionStart = Time.time;
            sessionId = ResultsStore.NewSessionId();
            ShowStep(0, true);
        }

        void ShowStep(int i, bool enter)
        {
            UIKit.Clear(sheetContent);
            tapChecklist = null;
            if (i >= steps.Length) { ShowDebrief(); return; }
            var step = steps[i];
            if (enter)
            {
                if (replayCo != null) { StopCoroutine(replayCo); replayCo = null; }
                StopBriefSeizure();
                stepIndex = i;
                stepStart = Time.time;
                attempts = 0;
                stepDone = false;
                tapped.Clear();
                multiSel.Clear();
                wrongSingle.Clear();
                singleFinal = -1;
                fbShown = false; fbExtra = null; retryText = null;
                stepFromVitals = monitor.Current; hasFromVitals = i > 0;
                if (step.Vitals.HasValue) monitor.SetTarget(step.Vitals.Value, i == 0);
                ApplyEvent(step.OnEnter);
                FocusCamera(step);
            }
            ward.Highlight(step.Kind == StepKind.Tap && !stepDone ? step.Targets : null);

            // header: "Step 5 of 31", "Phase: Noticing" + score chip
            var head = UIKit.NewRect("Header", sheetContent);
            var hh = UIKit.HStack(head, 12);
            hh.childForceExpandWidth = false; hh.childAlignment = TextAnchor.MiddleLeft;
            var col = UIKit.NewRect("Col", head);
            UIKit.VStack(col, 2, 0);
            UIKit.LE(col, -1, -1, -1, -1, 1);
            UIKit.MakeText(col, string.Format(L10n.T("Step {0} of {1}"), i + 1, steps.Length), 38, Theme.Text, FontStyle.Bold);
            UIKit.MakeText(col, string.Format(L10n.T("Phase: {0}"), $"<color={Theme.Html(PhaseColor(step.Phase))}><b>{L10n.T(step.Phase)}</b></color>"), 25, Theme.SubText);
            UIKit.Chip(head, string.Format(L10n.T("Score: {0}"), records.Sum(r => r.Points).ToString("0", CultureInfo.InvariantCulture)), Theme.CardLight, 25);
            ProgressBar.Make(sheetContent, (i + 1f) / steps.Length, PhaseColor(step.Phase), 8);

            UIKit.MakeText(sheetContent, step.Title, 40, Theme.Text, FontStyle.Bold);
            UIKit.MakeText(sheetContent, step.Narrative, 31, Theme.Text);

            switch (step.Kind)
            {
                case StepKind.Info:
                    break;
                case StepKind.Single:
                {
                    var opts = NewOptionList(step.Options.Length);   // indexed by original option index
                    int chosen = -1;
                    foreach (int k in OptionOrder(step))
                    {
                        int idx = k;
                        opts[idx] = Widgets.MakeOption(sheetContent, step.Options[k], false, () =>
                        {
                            if (stepDone) return;
                            chosen = idx;
                            for (int q = 0; q < opts.Count; q++) if (opts[q].Button.interactable) opts[q].SetSelected(q == idx);
                        });
                    }
                    foreach (var w in wrongSingle) if (w >= 0 && w < opts.Count) { opts[w].SetResult(-1, true); opts[w].Button.interactable = false; }
                    if (stepDone && singleFinal >= 0) ShowSingleResult(step, singleFinal, opts);
                    if (!stepDone)
                        UIKit.MakeButton(sheetContent, "Submit", Theme.Navy, () =>
                        {
                            if (stepDone) return;
                            // a wrong option is disabled after the first try; a second tap on Submit must not count it again
                            if (chosen < 0 || wrongSingle.Contains(chosen)) { Toast("Choose an answer first.", 1.5f); return; }
                            AnswerSingle(step, chosen, opts);
                        }, 34, 104);
                    break;
                }
                case StepKind.Multi:
                {
                    var opts = NewOptionList(step.Options.Length);   // indexed by original option index
                    foreach (int k in OptionOrder(step))
                    {
                        int idx = k;
                        opts[idx] = Widgets.MakeOption(sheetContent, step.Options[k], true, () =>
                        {
                            if (stepDone) return;
                            if (!multiSel.Add(idx)) multiSel.Remove(idx);
                            opts[idx].SetSelected(multiSel.Contains(idx));
                        });
                    }
                    if (stepDone) ShowMultiResult(step, opts);
                    else
                    {
                        foreach (var s in multiSel) if (s >= 0 && s < opts.Count) opts[s].SetSelected(true);
                        UIKit.MakeButton(sheetContent, "Submit", Theme.Navy, () => AnswerMulti(step, opts), 34, 104);
                    }
                    break;
                }
                case StepKind.Numeric:
                    if (!stepDone) Widgets.MakeKeypad(sheetContent, step.Unit, v => AnswerNumeric(step, v));
                    break;
                case StepKind.Tap:
                    tapChecklist = UIKit.MakeText(sheetContent, "", 32, Theme.AccentText, FontStyle.Bold);
                    UpdateTapChecklist(step);
                    UIKit.MakeText(sheetContent, "<i>" + L10n.T("Tap the objects that glow yellow. Hide the panel or use full screen to see more of the scene.") + "</i>", 26, Theme.SubText);
                    break;
                case StepKind.Pump:
                    BuildPumpUI(step);
                    break;
            }

            HintSlot(step);      // Study guide hint (below)
            feedbackSlot = UIKit.NewRect("Feedback", sheetContent);
            UIKit.VStack(feedbackSlot, 18, 0);
            navRow = UIKit.Row(sheetContent, 112, 16);
            BuildNav();

            if (stepDone && fbShown) ShowFeedback(fbGood, step, fbPts, fbExtra, true);
            else if (!stepDone && retryText != null) ShowRetry(retryText, true);

            sheetScroll.verticalNormalizedPosition = 1f;
            if (enter && !Calm) AppearAnim.Stagger(sheetContent, 0.035f);
        }

        /// <summary>"Replay step" and, once the step is answered (or for information steps), "Next step".</summary>
        void BuildNav()
        {
            if (navRow == null || stepIndex >= steps.Length) return;
            UIKit.Clear(navRow);
            var step = steps[stepIndex];
            UIKit.MakeButton(navRow, "Replay step", Theme.Neutral, ReplayStep, 32, 112);
            if (step.Kind == StepKind.Info || stepDone)
            {
                string label = stepIndex == 0 ? "Start the scenario" : stepIndex == steps.Length - 1 ? "Finish and see results" : "Next step";
                UIKit.MakeButton(navRow, label, Theme.Primary, NextStep, 34, 112);
            }
        }

        // ---- Study guide hint for the current step: the principle behind it, never the answer
        // (Core/StepHints.cs). Shown only before the step is answered and when Settings > Hints in the
        // scenario is on. Every step whose hint was opened is saved: ";hint=1" after the title in the
        // steps file and "hints_on=..; hints=N; hint_steps=.." in the session details (no new columns).
        readonly HashSet<string> hintSteps = new HashSet<string>();

        void HintSlot(ScenarioStep step)
        {
            if (stepDone || !AppSettings.ScenarioHints) return;
            var hint = StepHints.For(step.Id);
            if (hint == null) return;
            var slot = UIKit.NewRect("HintSlot", sheetContent);
            UIKit.VStack(slot, 0, 0);
            if (hintSteps.Contains(step.Id)) { HintCard(slot, hint); return; }
            UIKit.MakeButton(slot, "Show a hint", Theme.Neutral, () =>
            {
                if (stepDone) return;
                hintSteps.Add(step.Id);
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

        /// <summary>Hint part of the session details, e.g. "; hints_on=1; hints=2; hint_steps=S05|S12".</summary>
        string HintDetails()
        {
            var ids = steps.Where(s => hintSteps.Contains(s.Id)).Select(s => s.Id).ToList();
            string d = "; hints_on=" + (AppSettings.ScenarioHints ? "1" : "0") + "; hints=" + ids.Count.ToString(CultureInfo.InvariantCulture);
            return ids.Count > 0 ? d + "; hint_steps=" + string.Join("|", ids) : d;
        }

        void UpdateTapChecklist(ScenarioStep step)
        {
            if (tapChecklist == null) return;
            string done = Theme.Html(Theme.Success);
            var lines = step.Targets.Select(t => tapped.Contains(t)
                ? $"<color={done}>{L10n.T("Done")}</color>   {ItemName(t)}"
                : "•   " + ItemName(t));
            tapChecklist.text = string.Join("\n", lines);
        }

        void BuildPumpUI(ScenarioStep step)
        {
            var disp = UIKit.Card(sheetContent, Theme.MonitorBg);
            var rateText = UIKit.MakeText(disp, "", 54, new Color(0.4f, 1f, 0.75f), FontStyle.Bold, TextAnchor.MiddleCenter);
            System.Action refresh = () =>
            {
                rateText.text = pumpRate.ToString("0.0", CultureInfo.InvariantCulture) + " mL/h";
                ward.SetPump(pumpRate, pumpRunning);
            };
            refresh();
            if (stepDone) return;
            var row = UIKit.Row(sheetContent, 100, 12);
            foreach (var d in new[] { -10f, -1f, -0.5f, 0.5f, 1f, 10f })
            {
                float delta = d;
                UIKit.MakeButton(row, (d > 0 ? "+" : "") + d.ToString("0.#", CultureInfo.InvariantCulture), Theme.Neutral, () =>
                {
                    if (stepDone) return;
                    pumpRate = Mathf.Clamp(pumpRate + delta, 0f, 999f);
                    refresh();
                }, 32, 100);
            }
            // "START" is the pump's own key label (device text, stays in English like the step text says)
            UIKit.MakeButton(sheetContent, "START", Theme.Success, () =>
            {
                if (stepDone) return;
                attempts++;
                bool ok = Mathf.Abs(pumpRate - step.Answer) <= 0.01f;
                if (ok)
                {
                    pumpRunning = true; refresh();
                    stepDone = true;
                    float pts = attempts == 1 ? step.Points : attempts == 2 ? step.Points * 0.5f : 0f;
                    Record(step, pts, attempts == 1);
                    ShowFeedback(true, step, pts);
                }
                else if (attempts >= 3)
                {
                    pumpRate = step.Answer; pumpRunning = true; refresh();
                    stepDone = true;
                    Record(step, 0, false);
                    ShowFeedback(false, step, 0, () => L10n.T("The correct rate is 25 mL/h. Your colleague corrected the pump during the double-check."));
                }
                else
                {
                    float gph = pumpRate * 0.04f;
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

        /// <summary>Options that must stay last when shuffled ("all of the above" style).</summary>
        static bool IsPinnedOption(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var t = text.ToLowerInvariant();
            return t.Contains("all of the above") || t.Contains("none of the above") || t.Contains("both of the above");
        }

        /// <summary>
        /// Display order (original option indices) for a choice step: shuffled once per step id per session
        /// and reused on rebuilds, language changes and Replay step. Pinned options keep their relative order at the end.
        /// </summary>
        int[] OptionOrder(ScenarioStep step)
        {
            int n = step.Options != null ? step.Options.Length : 0;
            if (optionOrder.TryGetValue(step.Id, out var order) && order.Length == n) return order;
            var free = new List<int>();
            var pinned = new List<int>();
            for (int k = 0; k < n; k++) (IsPinnedOption(step.Options[k]) ? pinned : free).Add(k);
            for (int k = free.Count - 1; k > 0; k--)   // Fisher-Yates
            {
                int j = optionRng.Next(k + 1);
                int tmp = free[k]; free[k] = free[j]; free[j] = tmp;
            }
            free.AddRange(pinned);
            order = free.ToArray();
            optionOrder[step.Id] = order;
            return order;
        }

        void ShowSingleResult(ScenarioStep step, int idx, List<Widgets.Option> opts)
        {
            int c = step.Correct[0];
            if (idx == c) opts[idx].SetResult(1, true);
            else for (int q = 0; q < opts.Count; q++) opts[q].SetResult(q == c ? 1 : q == idx ? -1 : 0, q == idx);
            foreach (var o in opts) o.Button.interactable = false;
        }

        void ShowMultiResult(ScenarioStep step, List<Widgets.Option> buttons)
        {
            var correct = new HashSet<int>(step.Correct);
            for (int i = 0; i < buttons.Count; i++)
            {
                bool c = correct.Contains(i), s = multiSel.Contains(i);
                buttons[i].SetResult(c ? 1 : s ? -1 : 0, s);
                buttons[i].Button.interactable = false;
            }
        }

        void AnswerSingle(ScenarioStep step, int idx, List<Widgets.Option> opts)
        {
            if (stepDone) return;
            attempts++;
            if (idx == step.Correct[0])
            {
                stepDone = true;
                singleFinal = idx;
                ShowSingleResult(step, idx, opts);
                float pts = attempts == 1 ? step.Points : attempts == 2 ? step.Points * 0.5f : 0f;
                Record(step, pts, attempts == 1);
                ShowFeedback(true, step, pts);
            }
            else if (attempts >= 2)
            {
                stepDone = true;
                singleFinal = idx;
                ShowSingleResult(step, idx, opts);
                Record(step, 0, false);
                var answer = step.Options[step.Correct[0]];
                ShowFeedback(false, step, 0, () => string.Format(L10n.T("Correct answer: {0}"), L10n.T(answer)));
            }
            else
            {
                wrongSingle.Add(idx);
                opts[idx].SetResult(-1, true);
                opts[idx].Button.interactable = false;
                ShowRetry(() => L10n.T("Not quite. Think again and choose another answer."));
            }
        }

        void AnswerMulti(ScenarioStep step, List<Widgets.Option> buttons)
        {
            if (stepDone) return;
            if (multiSel.Count == 0) { Toast("Choose an answer first.", 1.5f); return; }   // an accidental tap must not score the step 0
            attempts++;
            stepDone = true;
            var correct = new HashSet<int>(step.Correct);
            int hits = multiSel.Count(i => correct.Contains(i));
            int wrong = multiSel.Count(i => !correct.Contains(i));
            float pts = Mathf.Clamp(step.Points * (hits - wrong) / correct.Count, 0f, step.Points);
            ShowMultiResult(step, buttons);
            Record(step, pts, hits == correct.Count && wrong == 0);
            int n = correct.Count;
            ShowFeedback(hits == correct.Count && wrong == 0, step, pts, () => wrong > 0
                ? string.Format(L10n.T("You chose {0} of {1} correct actions and {2} incorrect ones."), hits, n, wrong)
                : string.Format(L10n.T("You chose {0} of {1} correct actions."), hits, n));
        }

        void AnswerNumeric(ScenarioStep step, string text)
        {
            if (stepDone) return;
            if (!float.TryParse((text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            { ShowRetry(() => L10n.T("Enter a number.")); return; }
            attempts++;
            bool ok = Mathf.Abs(val - step.Answer) <= Mathf.Max(step.Tolerance, step.Answer * 0.01f);
            var ci = CultureInfo.InvariantCulture;
            if (ok)
            {
                stepDone = true;
                float pts = attempts == 1 ? step.Points : attempts == 2 ? step.Points * 0.5f : 0f;
                Record(step, pts, attempts == 1);
                ShowFeedback(true, step, pts);
            }
            else if (attempts >= 2)
            {
                stepDone = true;
                Record(step, 0, false);
                ShowFeedback(false, step, 0, () => string.Format(L10n.T("Correct answer: {0}"), step.Answer.ToString("0.##", ci) + " " + step.Unit));
                ShowStep(stepIndex, false);     // the keypad goes away once the step is answered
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
            if (!quiet && fullScreen) Toast(msg(), 3.5f);
        }

        /// <summary>Feedback card; it stays until the student taps Next step.</summary>
        void ShowFeedback(bool good, ScenarioStep step, float pts, System.Func<string> extra = null, bool quiet = false)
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
                StartCoroutine(ScrollToBottom());
                if (fullScreen)
                    Toast(string.Format(L10n.T(good ? "Correct, +{0} points." : "Not quite, +{0} points."), ptsText) + " " + L10n.T("Exit full screen to read the feedback."), 4f);
            }
        }

        IEnumerator ScrollToBottom()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (sheetScroll != null) sheetScroll.verticalNormalizedPosition = 0f;
        }

        void NextStep()
        {
            var step = steps[stepIndex];
            if (step.Kind == StepKind.Info && !records.Any(r => r.StepId == step.Id)) Record(step, 0, true);
            ShowStep(stepIndex + 1, true);
            if (!Calm) PageSlide.In(sheetContent, L10n.IsRTL ? -1 : 1);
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

        void ApplyEvent(string ev)
        {
            switch (ev)
            {
                case "reset":
                    ward.Seizing = false;
                    ward.SetOxygen(false);
                    pumpRate = 0; pumpRunning = false; ward.SetPump(0, false);
                    syringeFill = 0; ward.SetSyringeFill(0);
                    assessed.Clear();
                    break;
                case "seizure_on": ward.Seizing = true; Haptics.Seizure(); nextSeizureBuzz = Time.time + 1.6f; break;
                case "seizure_off": ward.Seizing = false; break;
                case "seizure_brief": StartBriefSeizure(); break;
                case "syringe_empty": syringeFill = 0; ward.SetSyringeFill(0); break;
                case "pump_reset": pumpRate = 0; pumpRunning = false; ward.SetPump(0, false); break;
                case "timeskip":
                    assessed.Clear();
                    Toast("4 hours later", 3.5f * Pace);
                    break;
                case "recovery":
                    ward.SetOxygen(true);
                    break;
            }
        }

        // The brief seizure restores the vitals after 4 s. It is stopped when the step changes or the explorer
        // opens, otherwise it would overwrite the vitals of the next step (or of the explorer).
        Coroutine briefCo;
        Vitals briefBefore;

        void StartBriefSeizure()
        {
            StopBriefSeizure();
            briefCo = StartCoroutine(BriefSeizure());
        }

        void StopBriefSeizure()
        {
            if (briefCo == null) return;
            StopCoroutine(briefCo);
            briefCo = null;
            ward.Seizing = false;
            briefBefore.loc = "Post-ictal, drowsy";
            monitor.SetTarget(briefBefore);
        }

        IEnumerator BriefSeizure()
        {
            ward.Seizing = true;
            var before = monitor.Target;
            briefBefore = before;
            var t = before; t.hr = 126; t.spo2 = 92; t.loc = "Seizing"; monitor.SetTarget(t);
            yield return new WaitForSeconds(4f * Pace);
            briefCo = null;
            ward.Seizing = false;
            before.loc = "Post-ictal, drowsy";
            monitor.SetTarget(before);
        }

        // ------------------------------------------------------------------ camera moves and replay
        /// <summary>What the 3D camera looks at during a step: "targets", an item id, "face" or null (overview).</summary>
        string FocusKey(ScenarioStep step, Vitals from, bool hasFrom)
        {
            if (step.Kind == StepKind.Tap && step.Targets != null && step.Targets.Length > 0) return "targets";
            if (step.Kind == StepKind.Pump) return "pump";
            switch (step.OnEnter)
            {
                case "seizure_on": case "seizure_off": case "seizure_brief": case "recovery": return "face";
                case "timeskip": return "monitor";
            }
            if (hasFrom && step.Vitals.HasValue)
            {
                var v = step.Vitals.Value;
                if (Mathf.Abs(v.hr - from.hr) > 6f || Mathf.Abs(v.sys - from.sys) > 8f || Mathf.Abs(v.spo2 - from.spo2) > 2f || Mathf.Abs(v.rr - from.rr) > 2f)
                    return "monitor";
            }
            return null;
        }

        /// <summary>Smooth camera move to the part of the bedside this step is about (3D view only).</summary>
        void FocusCamera(ScenarioStep step)
        {
            var orbit = mode as FreeOrbitMode;
            if (orbit == null || !orbit.enabled || ward == null) return;
            float dur = CamDur(1.4f);
            string key = FocusKey(step, stepFromVitals, hasFromVitals);
            if (key == null) { orbit.FlyHome(dur); return; }
            Vector3 p;
            float dist, yaw = 200f, pitch = 30f;
            if (key == "targets")
            {
                var pts = step.Targets.Where(t => ward.Items.ContainsKey(t)).Select(t => ward.FocusPoint(t)).ToList();
                if (pts.Count == 0) { orbit.FlyHome(dur); return; }
                p = pts.Aggregate(Vector3.zero, (a, b) => a + b) / pts.Count;
                float spread = pts.Max(q => (q - p).magnitude);
                dist = Mathf.Clamp(1.4f + spread * 2.2f, 1.5f, orbit.OverviewDistance);
                if (p.x > 0.6f) yaw = 175f;
                else if (p.x < -0.8f) yaw = 220f;
            }
            else
            {
                p = ward.FocusPoint(key);
                switch (key)
                {
                    case "face": dist = 1.5f; yaw = 220f; pitch = 34f; break;
                    case "monitor": dist = 1.9f; yaw = 215f; pitch = 18f; break;
                    case "pump": dist = 1.7f; yaw = 222f; pitch = 16f; break;
                    default: dist = 1.9f; break;
                }
            }
            orbit.FlyTo(yaw, pitch, dist, p, dur);
        }

        /// <summary>Plays the step's camera move, animation and vitals change again. Scoring is not touched.</summary>
        void ReplayStep()
        {
            if (tab != Tab.Scenario || stepIndex >= steps.Length || debriefSaved) return;
            if (replayCo != null) StopCoroutine(replayCo);
            replayCo = StartCoroutine(Replay(steps[stepIndex]));
        }

        IEnumerator Replay(ScenarioStep step)
        {
            Haptics.Tap();
            var orbit = mode as FreeOrbitMode;
            if (orbit != null && orbit.enabled) orbit.FlyHome(0f);      // start from the overview
            if (step.Vitals.HasValue && hasFromVitals) monitor.SetTarget(stepFromVitals, true);
            if (step.OnEnter == "seizure_on") ward.Seizing = false;
            yield return new WaitForSeconds(0.35f * Pace);

            FocusCamera(step);
            if (step.Vitals.HasValue)
            {
                var v = step.Vitals.Value;
                if (ward.OxygenOn) v.spo2 = Mathf.Max(v.spo2, monitor.Target.spo2);
                monitor.SetTarget(v);
            }
            switch (step.OnEnter)
            {
                case "seizure_on": ward.Seizing = true; Haptics.Seizure(); nextSeizureBuzz = Time.time + 1.6f; break;
                case "seizure_brief": StartBriefSeizure(); break;
                case "timeskip": Toast("4 hours later", 3.5f * Pace); break;
                case "recovery": ward.SetOxygen(true); break;
            }
            if (step.Kind == StepKind.Tap && step.Targets != null && step.Targets.Contains("knee") && tapped.Contains("knee"))
            {
                yield return new WaitForSeconds(CamDur(1.4f));
                ward.Kick(monitor.Target.reflex);
            }
            replayCo = null;
        }

        static Color PhaseColor(string p)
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

        // ------------------------------------------------------------------ debrief
        bool debriefSaved;
        void ShowDebrief()
        {
            if (!debriefSaved)
            {
                debriefSaved = true;
                SaveSession();
            }
            ShowDebriefView(true);
        }

        void SaveSession()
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

        float sessionEnd;
        void ShowDebriefView(bool animate)
        {
            UIKit.Clear(sheetContent);
            navRow = feedbackSlot = null;
            ward.Highlight(null);
            var ci = CultureInfo.InvariantCulture;
            float total = records.Sum(r => r.Points), max = steps.Sum(s => s.Points);
            float dur = sessionEnd - sessionStart;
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
                float s = records.Where(r => r.Phase == p).Sum(r => r.Points), m = steps.Where(x => x.Phase == p).Sum(x => x.Points);
                UIKit.MakeText(bars, $"{L10n.T(p)}  <color={Theme.Html(Theme.SubText)}>{s.ToString("0", ci)}/{m.ToString("0", ci)}</color>", 26, Theme.Text, FontStyle.Bold);
                ProgressBar.Make(bars, m > 0 ? s / m : 0, PhaseColor(p), 12);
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
            if (debriefSaved) ProgressViews.ShortFor(sheetContent, "AR Scenario", sessionId, ProgressViews.OpenTopicInMenu, true);
            UIKit.MakeText(sheetContent, "Remember: give MgSO4 for eclampsia. Prepare 4 g as a 20% solution (8 mL of 50% plus 12 mL of water). Every hour, check that RR is 16/min or more, the reflexes are present and urine is 30 mL/h or more. If she shows signs of toxicity, stop the infusion, call for help, give oxygen and give calcium gluconate 1 g slowly.", 28, Theme.SubText);
            UIKit.MakeText(sheetContent, "<i>" + L10n.T("Your results are saved on this phone for the study.") + "</i>", 26, Theme.SubText);
            UIKit.MakeButton(sheetContent, "Start the scenario again", Theme.Navy, () => { StartScenario(); if (!Calm) PageSlide.In(sheetContent, L10n.IsRTL ? -1 : 1); }, 34, 110);
            UIKit.MakeButton(sheetContent, "Back to the menu", Theme.Neutral, () => SceneManager.LoadScene("Menu"), 34, 110);
            sheetScroll.verticalNormalizedPosition = 1f;
            if (animate && !Calm) AppearAnim.Stagger(sheetContent, 0.03f);
        }

        // ------------------------------------------------------------------ explorer
        /// <summary>
        /// Toxicity explorer. Every block has a fixed height, so moving the slider never resizes the panel
        /// (a resizing panel moved the slider under the finger and made it shake). The alert list is
        /// recoloured only when the number of signs changes, with one short colour fade, and then stays still.
        /// </summary>
        void ShowExplorer()
        {
            UIKit.Clear(sheetContent);
            navRow = feedbackSlot = null;
            tapChecklist = null;
            ward.Highlight(null);
            ward.Seizing = false;
            monitor.ShowMgOnMonitor = true;
            var ci = CultureInfo.InvariantCulture;

            // header row: "Serum magnesium" ... value + conversions
            var head = UIKit.Row(sheetContent, 96, 10);
            var hh = head.GetComponent<HorizontalLayoutGroup>(); hh.childForceExpandWidth = false; hh.childAlignment = TextAnchor.MiddleLeft;
            var title = UIKit.MakeText(head, "Serum magnesium", 40, Theme.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(title, -1, -1, -1, -1, 1);
            var valueCol = UIKit.NewRect("Value", head);
            UIKit.VStack(valueCol, 0, 0, TextAnchor.MiddleRight);
            UIKit.LE(valueCol, 96, 96, -1, 400);
            var valueMain = UIKit.MakeText(valueCol, "", 36, Theme.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            valueMain.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.LE(valueMain, 50, 50);
            var valueSub = UIKit.MakeText(valueCol, "", 24, Theme.SubText, FontStyle.Normal, TextAnchor.MiddleRight);
            valueSub.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.LE(valueSub, 34, 34);

            // gradient slider: green (therapeutic) -> amber -> red (toxic)
            var sliderHolder = UIKit.NewRect("GradSlider", sheetContent);
            UIKit.LE(sliderHolder, 120, 120);
            var zone = UIKit.MakeText(sliderHolder, "Toxic", 24, Theme.Danger, FontStyle.Bold, TextAnchor.UpperCenter);
            UIKit.Anchor(zone.rectTransform, new Vector2(0.25f, 0.72f), new Vector2(0.75f, 1f), Vector2.zero, Vector2.zero);
            var trackA = UIKit.MakeImage(sliderHolder, Color.white, true, "TrackA");
            UIKit.Anchor(trackA.rectTransform, new Vector2(0, 0.42f), new Vector2(0.24f, 0.62f), new Vector2(34, 0), Vector2.zero);
            UIGradient.On(trackA, Theme.Success, Theme.Accent, true);
            var trackB = UIKit.MakeImage(sliderHolder, Color.white, true, "TrackB");
            UIKit.Anchor(trackB.rectTransform, new Vector2(0.23f, 0.42f), new Vector2(1f, 0.62f), Vector2.zero, new Vector2(-34, 0));
            UIGradient.On(trackB, Theme.Accent, Theme.Danger, true);
            foreach (var (pos, txt) in new[] { (0f, "1.7"), (0.26f, "10.5"), (1f, "35") })
            {
                var t = UIKit.MakeText(sliderHolder, txt, 22, Theme.SubText, FontStyle.Normal, TextAnchor.LowerCenter);
                UIKit.Anchor(t.rectTransform, new Vector2(pos, 0), new Vector2(pos, 0.38f), new Vector2(-50, 0), new Vector2(50, 0));
            }
            var slider = UIKit.MakeSlider(sliderHolder, 1.7f, 35f, explorerMg, null, 120);
            explorerSlider = slider;
            var srt = (RectTransform)slider.transform; UIKit.Stretch(srt);
            Destroy(srt.GetComponent<LayoutElement>());
            foreach (var img in slider.GetComponentsInChildren<Image>())
                if (img.name == "Background" || img.name == "Fill") img.color = new Color(1, 1, 1, 0);
            var handleImg = slider.handleRect.GetComponent<Image>();
            handleImg.sprite = UIKit.Circle; handleImg.type = Image.Type.Simple; handleImg.color = Color.white;
            slider.handleRect.anchorMin = new Vector2(0, 0.3f); slider.handleRect.anchorMax = new Vector2(0, 0.74f); slider.handleRect.sizeDelta = new Vector2(52, 0);
            Widgets.Border(slider.handleRect, Theme.Navy);

            var presets = UIKit.Row(sheetContent, 80, 10);
            foreach (var p in new[] { 2f, 7f, 10f, 14f, 20f, 32f })
            {
                float pv = p;
                UIKit.MakeButton(presets, pv.ToString("0", ci), Theme.Neutral, () => slider.value = pv, 28, 80);
            }

            // alerts card: a fixed list of every toxicity sign; the signs present are coloured
            var alertsCard = UIKit.Card(sheetContent, Theme.Surface, 0, 0);
            alertsCard.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var alertHead = UIKit.MakeImage(alertsCard, Theme.Success, false, "AlertHead");
            UIKit.LE(alertHead, 72, 72);
            var ah = alertHead.gameObject.AddComponent<HorizontalLayoutGroup>();
            ah.padding = new RectOffset(26, 26, 14, 14); ah.spacing = 14; ah.childAlignment = TextAnchor.MiddleLeft;
            ah.childControlWidth = ah.childControlHeight = true; ah.childForceExpandWidth = ah.childForceExpandHeight = false;
            UIKit.MakeIcon(alertHead.transform, "info", Color.white, 38);
            var alertHeadText = UIKit.MakeText(alertHead.transform, "", 30, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            alertHeadText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rowBg = new List<Image>();
            var rowDot = new List<Image>();
            var rowText = new List<Text>();
            var rowSigns = new List<int>();
            for (int k = 2; k < VitalsMonitor.ToxTable.Length; k++)      // first two rows are reference ranges, not signs
            {
                var tr = VitalsMonitor.ToxTable[k];
                var row = UIKit.MakeImage(alertsCard, Theme.Surface, false, "Alert" + k);
                UIKit.LE(row, 58, 58);
                var rh = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rh.padding = new RectOffset(28, 28, 8, 8); rh.spacing = 16; rh.childAlignment = TextAnchor.MiddleLeft;
                rh.childControlWidth = rh.childControlHeight = true; rh.childForceExpandWidth = false; rh.childForceExpandHeight = false;
                var dot = UIKit.MakeImage(row.transform, Theme.Border, false, "Dot");
                dot.sprite = UIKit.Circle; dot.raycastTarget = false;
                UIKit.LE(dot, 18, 18, -1, 18, -1, 18);
                var txt = UIKit.MakeText(row.transform, L10n.T(tr.sign) + "   <size=22>" + string.Format(L10n.T("from {0} mg/dL"), tr.lo.ToString("0.#", ci)) + "</size>",
                    26, Theme.SubText, FontStyle.Bold, TextAnchor.MiddleLeft);
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.LE(txt, 40, 40, -1, -1, 1);
                rowBg.Add(row); rowDot.Add(dot); rowText.Add(txt); rowSigns.Add(k);
            }

            // patient status + recommended action (fixed heights)
            var statusRow = UIKit.Card(sheetContent, Theme.Surface, 22, 6);
            var sr = UIKit.Row(statusRow, 60, 10);
            var srh = sr.GetComponent<HorizontalLayoutGroup>(); srh.childForceExpandWidth = false; srh.childAlignment = TextAnchor.MiddleLeft;
            var stl = UIKit.MakeText(sr, "Patient status", 30, Theme.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(stl, -1, -1, -1, -1, 1);
            var chip = UIKit.Chip(sr, "", Theme.SuccessBg, 26);
            var chipImg = chip.GetComponent<Image>();
            var chipText = chip.GetComponentInChildren<Text>();
            var actionCard = UIKit.Card(sheetContent, Theme.InfoBg, 26, 6);
            var ar = UIKit.Row(actionCard, -1, 18);
            var arh = ar.GetComponent<HorizontalLayoutGroup>(); arh.childForceExpandWidth = false; arh.childForceExpandHeight = false; arh.childAlignment = TextAnchor.MiddleLeft;
            Destroy(ar.GetComponent<LayoutElement>());
            UIKit.IconBadge(ar, "info", Theme.Blue, 72);
            var action = UIKit.MakeText(ar, "", 28, Theme.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            UIKit.LE(action, 176, 176, -1, -1, 1);
            UIKit.MakeText(sheetContent, "<i>" + L10n.T("Tap the knee to test the reflex and watch the breathing rate. Source: AHRQ table, adapted from Simpson 2004.") + "</i>", 23, Theme.SubText);

            int lastZone = -1, lastCount = -1, lastStatus = -1;
            bool first = true;
            System.Action<float> apply = mg =>
            {
                explorerMg = mg;
                var v = Vitals.FromSerumMg(mg);
                v.urine = 40;
                monitor.SetTarget(v);
                valueMain.text = mg.ToString("0.0", ci) + " mg/dL";
                valueSub.text = (mg / 1.215f).ToString("0.0", ci) + " mEq/L  |  " + (mg / 2.43f).ToString("0.00", ci) + " mmol/L";
                float fade = first ? 0f : 0.4f;

                int zoneNow = mg >= 9.5f ? 2 : mg >= 5f ? 1 : 0;
                if (zoneNow != lastZone)
                {
                    lastZone = zoneNow;
                    SimFade.To(valueMain, zoneNow == 2 ? Theme.Danger : zoneNow == 1 ? Theme.Success : Theme.AccentText, fade);
                }

                int count = 0;
                foreach (var k in rowSigns) if (mg >= VitalsMonitor.ToxTable[k].lo) count++;
                if (count != lastCount)
                {
                    lastCount = count;
                    for (int r = 0; r < rowSigns.Count; r++)
                    {
                        int k = rowSigns[r];
                        bool on = mg >= VitalsMonitor.ToxTable[k].lo;
                        var sev = Color.Lerp(Theme.Accent, Theme.Danger, Mathf.InverseLerp(2, 8, k));
                        SimFade.To(rowBg[r], on ? Color.Lerp(Theme.Surface, sev, Theme.IsDark ? 0.22f : 0.14f) : Theme.Surface, fade);
                        SimFade.To(rowDot[r], on ? sev : Theme.Border, fade);
                        var tc = Theme.SubText; if (!on) tc.a = 0.55f;
                        SimFade.To(rowText[r], on ? Theme.Text : tc, fade);
                    }
                    int level = count == 0 ? 0 : mg >= 12f ? 2 : 1;
                    SimFade.To(alertHead, level == 0 ? Theme.Success : level == 2 ? Theme.Danger : Theme.Accent, fade);
                    alertHeadText.text = count == 0 ? L10n.T("No signs of toxicity")
                        : count == 1 ? L10n.T("1 sign of toxicity")
                        : string.Format(L10n.T("{0} signs of toxicity"), count);
                }

                int status = mg < 5f ? 0 : mg < 8f ? 1 : mg < 30f ? 2 : 3;
                if (status != lastStatus)
                {
                    lastStatus = status;
                    chipText.text = L10n.T(status == 0 ? "Below therapeutic range" : status == 1 ? "Therapeutic" : status == 2 ? "Toxic" : "Cardiac arrest");
                    SimFade.To(chipImg, status == 1 ? Theme.SuccessBg : status == 0 ? Theme.WarnBg : Theme.DangerBg, fade);
                    SimFade.To(chipText, status == 1 ? Theme.Success : status == 0 ? Theme.AccentText : Theme.Danger, fade);
                }
                string at, ab;
                if (mg < 5f) { at = "Check the dose and the infusion"; ab = "Below the therapeutic range. Seizure protection may not be enough."; }
                else if (mg <= 8f) { at = "Continue hourly monitoring"; ab = "RR 16/min or more, patellar reflexes present, urine 30 mL/h or more."; }
                else if (mg < 12f) { at = "Stop MgSO4 and tell the doctor"; ab = "Check urine output and serum Mg. Prepare calcium gluconate."; }
                else if (mg < 30f) { at = "Give calcium gluconate"; ab = "1 g (10 mL of 10%) IV slowly. Give oxygen, call for help and support breathing."; }
                else { at = "Start resuscitation"; ab = "Calcium gluconate, advanced airway and the cardiac arrest protocol."; }
                string actionText = "<b>" + L10n.T(at) + "</b>\n" + L10n.T(ab);
                if (action.text != actionText) action.text = actionText;
                first = false;
            };
            slider.onValueChanged.AddListener(v => apply(v));
            apply(explorerMg);
            sheetScroll.verticalNormalizedPosition = 1f;
        }
    }

    /// <summary>One short colour fade on a UI graphic (instant with Reduce motion), then it stays still.</summary>
    public class SimFade : MonoBehaviour
    {
        Graphic g;
        Color from, to;
        float t = 1f, dur = 0.4f;

        public static void To(Graphic g, Color c, float duration = 0.4f)
        {
            if (g == null) return;
            var f = g.GetComponent<SimFade>();
            if (duration <= 0.01f || AppSettings.ReduceMotion || !g.gameObject.activeInHierarchy)
            {
                if (f != null) f.t = 1f;
                g.color = c;
                return;
            }
            if (f == null) f = g.gameObject.AddComponent<SimFade>();
            if (f.t < 1f && f.to == c) return;
            f.g = g; f.from = g.color; f.to = c; f.dur = duration; f.t = 0f;
        }

        void Update()
        {
            if (t >= 1f || g == null) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / dur);
            g.color = Color.Lerp(from, to, Ease.InOutSine(t));
        }
    }
}
#endif
