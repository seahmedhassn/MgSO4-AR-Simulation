#if MGSO4_READY
using UnityEngine;
using UnityEngine.SceneManagement;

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
    ///
    /// This MonoBehaviour owns the scene objects and the parts, wires them together and runs the frame loop
    /// and every coroutine. The parts:
    /// SimHud (+ VitalsStrip): toolbar, vitals strip, toasts, sheet frame, full screen.
    /// TrackingModeSwitcher: tracking modes, AR mode menu, flashlight, recenter / resize.
    /// ScenarioRunner: scenario state, answer checking, scoring, records, session saving.
    /// StepSheet (+ OptionShuffle): the step panel. WardDirector: what the scenario does in the 3D ward.
    /// ToxicityExplorer: the Mg slider tab. Debrief: the end-of-scenario summary.
    /// </summary>
    public class ARSimController : MonoBehaviour
    {
        [System.NonSerialized] public Camera simCamera;
        [System.NonSerialized] public GameObject vuforiaCameraObject;

        /// <summary>Share of the screen covered by the bottom panel (the 3D camera keeps the ward above it).</summary>
        public float SheetFraction => hud != null ? hud.SheetFraction : 0.46f;

        internal static float Pace => Mathf.Max(0.5f, AppSettings.SimPace);
        internal static bool Calm => AppSettings.ReduceMotion;
        /// <summary>Camera move duration: shortened with Reduce motion, longer at the slow pace.</summary>
        internal static float CamDur(float secs) => (Calm ? 0.3f : secs) * Pace;

        Ward ward;
        VitalsMonitor monitor;

        // parts (built in Start, in this order)
        SimHud hud;
        TrackingModeSwitcher modes;
        ScenarioRunner run;
        StepSheet sheet;
        WardDirector director;
        ToxicityExplorer explorer;
        Debrief debrief;

        bool rebuildPending;

        enum Tab { Scenario, Explorer }
        Tab tab = Tab.Scenario;

        internal Ward Ward => ward;
        internal SimHud Hud => hud;
        internal TrackingModeSwitcher Modes => modes;
        internal StepSheet Sheet => sheet;
        internal WardDirector Director => director;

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
            hud = new SimHud(this);
            hud.InitLabels(ward);

            modes = new TrackingModeSwitcher(this, ward);

            hud.Build(tab == Tab.Explorer);
            run = new ScenarioRunner(ScenarioData.Build());
            sheet = new StepSheet(this, run);
            director = new WardDirector(this, ward, monitor, run);
            explorer = new ToxicityExplorer(this, ward, monitor);
            debrief = new Debrief(this, run, ward);
            StartScenario();

            L10n.Changed += OnLookChanged;
            Theme.Changed += OnLookChanged;
            AppSettings.Changed += OnSettingsChanged;

            modes.Begin();
        }

        void OnDestroy()
        {
            L10n.Changed -= OnLookChanged;
            Theme.Changed -= OnLookChanged;
            AppSettings.Changed -= OnSettingsChanged;
            modes?.Shutdown();
        }

        void OnLookChanged() => rebuildPending = true;

        void OnSettingsChanged() => hud.OnSettingsChanged(ward);

        // QA hooks used by AutoShot / DemoRecorder
        public void DebugShowStep(int i) { if (tab != Tab.Scenario) SetTab(Tab.Scenario); ShowStep(Mathf.Clamp(i, 0, run.Count - 1), true); }
        public void DebugCollapse() => hud.ToggleSheet();
        public void DebugExplorer(float mg)
        {
            // open explorer: its slider moves (no rebuild: the panel stays still); otherwise the explorer opens
            if (!explorer.SetMg(mg, tab == Tab.Explorer)) SetTab(Tab.Explorer);
        }
        public void DebugDebrief() { SetTab(Tab.Scenario); run.JumpToLastStep(); ShowStep(run.Count, true); }
        public void DebugFullScreen(bool on) => hud.SetFullScreen(on, true);
        public void DebugReplay() => ReplayStep();

        // ------------------------------------------------------------------ used by the tracking modes
        public void OnTrackingFailed(TrackingMode failed, string message) => modes.OnTrackingFailed(failed, message);

        public void OnVuforiaFailed(string message) => modes.OnVuforiaFailed(message);

        public void Toast(string msg, float secs = 2.5f) => hud?.Toast(msg, secs);

        // ------------------------------------------------------------------ HUD rebuild and sheet content
        /// <summary>Rebuilds the HUD and the panel with the current language, theme and design.</summary>
        void RebuildUI()
        {
            rebuildPending = false;
            modes.CloseMenu();
            hud.Teardown();
            explorer.ForgetSlider();
            hud.Build(tab == Tab.Explorer);
            RenderSheet();
            hud.RestoreToast();
        }

        void RenderSheet()
        {
            if (tab == Tab.Explorer) explorer.Show();
            else if (run.DebriefSaved) debrief.Show(false);
            else ShowStep(run.StepIndex, false);
        }

        /// <summary>Tab chosen on the segmented control: Clinical scenario (false) or Toxicity explorer (true).</summary>
        internal void SelectTab(bool explorerTab) => SetTab(explorerTab ? Tab.Explorer : Tab.Scenario);

        void SetTab(Tab t)
        {
            var prevTab = tab;
            if (prevTab == Tab.Scenario && t == Tab.Explorer) director.PauseForExplorer();
            tab = t;
            hud.ShowTab(t == Tab.Explorer);
            if (hud.SheetIsCollapsed) hud.ToggleSheet();
            if (t == Tab.Scenario)
            {
                explorer.ForgetSlider();
                monitor.ShowMgOnMonitor = false;
                var steps = run.Steps;
                for (int k = Mathf.Min(run.StepIndex, steps.Length - 1); k >= 0; k--)
                    if (steps[k].Vitals.HasValue) { monitor.SetTarget(steps[k].Vitals.Value); break; }
                if (prevTab == Tab.Explorer) director.ResumeFromExplorer(run.DebriefSaved);
                RenderSheet();
            }
            else explorer.Show();
            if (prevTab != t && !Calm) PageSlide.In(hud.SheetContent, (t == Tab.Explorer ? 1 : -1) * (L10n.IsRTL ? -1 : 1));
        }

        // ------------------------------------------------------------------ scenario flow
        internal void StartScenario()
        {
            run.StartSession();
            sheet.ClearOptionOrder();     // a new session reshuffles the options
            ShowStep(0, true);
        }

        /// <summary>Shows step i (the debrief past the last step). enter: the step starts now.</summary>
        internal void ShowStep(int i, bool enter)
        {
            sheet.Clear();
            if (i >= run.Count) { ShowDebrief(); return; }
            var step = run.Steps[i];
            if (enter)
            {
                director.LeaveStep();
                run.EnterStep(i);
                sheet.ResetFeedback();
                director.EnterStep(i, step);
            }
            ward.Highlight(step.Kind == StepKind.Tap && !run.StepDone ? step.Targets : null);
            sheet.Render(step, i, enter);
        }

        void ShowDebrief()
        {
            run.Finish(modes.Current);
            debrief.Show(true);
        }

        /// <summary>Plays the step's camera move, animation and vitals change again. Scoring is not touched.</summary>
        internal void ReplayStep()
        {
            if (tab != Tab.Scenario || run.StepIndex >= run.Count || run.DebriefSaved) return;
            director.Replay(run.Steps[run.StepIndex]);
        }

        // ------------------------------------------------------------------ per-frame
        void LateUpdate()
        {
            if (rebuildPending) RebuildUI();
            hud?.LateTick(monitor);
        }

        readonly SwipeTracker swipe = new SwipeTracker();

        /// <summary>Swipe gestures: on the panel left/right switches tabs, down/up hides/shows it.</summary>
        void HandleSwipes()
        {
            var dir = swipe.Update();
            if (dir == SwipeDir.None || modes.MenuOpen || hud.FullScreen) return;
            var s0 = swipe.StartPos;
            bool collapsed = hud.SheetIsCollapsed;
            float sheetTopPx = Screen.height * (collapsed ? SimHud.SheetCollapsed : SimHud.SheetTop) + 20;
            bool onSheet = s0.y <= sheetTopPx;
            if (!onSheet) { if (dir == SwipeDir.Up && collapsed && s0.y < Screen.height * 0.3f) hud.ToggleSheet(); return; }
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
                    if (!collapsed && (hud.SheetScroll.verticalNormalizedPosition > 0.98f || s0.y > sheetTopPx - Screen.height * 0.12f)) hud.ToggleSheet();
                    break;
                case SwipeDir.Up: if (collapsed) hud.ToggleSheet(); break;
            }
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
            if (hud == null || hud.Canvas == null) return;
            // Android back: leave full screen first, then close the mode menu, then go back to the menu
            if (BackPressed())
            {
                if (hud.FullScreen) hud.SetFullScreen(false, false);
                else if (modes.MenuOpen) modes.CloseMenu();
                else { SceneManager.LoadScene("Menu"); return; }
            }

            hud.UpdateHintAndToast(modes.Current);
            director.UpdateSeizureHaptics();
            hud.UpdateVitals(monitor, tab == Tab.Explorer, director.Assessed);
            HandleSwipes();

            // taps on 3D objects (also in full screen)
            if (PointerInput.Down(out var pos) && !UIKit.OverUI(pos))
            {
                var mode = modes.Current;
                var cam = mode != null ? mode.Cam : simCamera;
                if (cam != null && cam.isActiveAndEnabled)
                {
                    var ray = cam.ScreenPointToRay(pos);
                    if (Physics.Raycast(ray, out var hit, 100f))
                    {
                        var it = hit.collider.GetComponentInParent<Interactable>();
                        if (it != null) director.OnItemTapped(it.Id, tab == Tab.Scenario);
                    }
                }
            }
        }
    }
}
#endif
