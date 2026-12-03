#if MGSO4_READY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// The HUD of the AR simulation scene: top toolbar (Back, flashlight, labels, screenshot, AR mode chip,
    /// full screen), the vitals strip with its live ECG, the right-side tools, the tracking hint pill,
    /// toasts, the frame of the bottom sheet (handle, tabs, scrolling content) and full screen with its
    /// exit pill. The content of the sheet is drawn by StepSheet, ToxicityExplorer and Debrief.
    /// Built again by ARSimController when the language, the theme or the design changes.
    /// </summary>
    public class SimHud
    {
        readonly ARSimController sim;

        Canvas canvas;
        RectTransform safe, sheet, sheetContent, hintBox, toastBox, topChrome, bottomChrome, exitFsBtn;
        CanvasGroup topCg, bottomCg, exitCg;
        ScrollRect sheetScroll;
        Text modeLabel, hintText, toastText;
        bool sheetCollapsed, labelsOn = true, lastShowLabels = true;
        float toastUntil;
        string toastMsg;

        // full screen (not remembered between visits)
        bool fullScreen;
        float fsF;                  // 0 = chrome shown, 1 = hidden
        Coroutine fsAnim;

        float sheetFrac = 0.46f;
        float SheetFracTarget => fullScreen ? 0f : sheetCollapsed ? 0.08f : 0.46f;

        Button torchBtn;
        Image torchIcon, labelsIcon;
        Widgets.Segmented tabsSeg;
        RectTransform sheetShadow;
        readonly VitalsStrip vitals = new VitalsStrip();
        internal const float SheetTop = 0.47f, SheetCollapsed = 0.045f;

        static bool Calm => ARSimController.Calm;

        public SimHud(ARSimController sim)
        {
            this.sim = sim;
        }

        /// <summary>Share of the screen covered by the bottom panel (the 3D camera keeps the ward above it).</summary>
        public float SheetFraction => sheetFrac;
        public Canvas Canvas => canvas;
        public RectTransform SheetContent => sheetContent;
        public ScrollRect SheetScroll => sheetScroll;
        public bool FullScreen => fullScreen;
        public bool SheetIsCollapsed => sheetCollapsed;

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

        static Button HudIconButton(Transform parent, string icon, System.Action onClick, out Image iconImg, float w = 100)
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

        /// <summary>Builds the HUD. explorerTab: the Toxicity explorer tab is the open one.</summary>
        public void Build(bool explorerTab)
        {
            var modes = sim.Modes;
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
            Object.Destroy(back.Label().gameObject);
            UIKit.MakeIcon(back.transform, "back", Color.white, 36);
            UIKit.MakeText(back.transform, "Back", 30, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            torchBtn = HudIconButton(topRow, "flash", modes.ToggleTorch, out torchIcon, 92);
            HudIconButton(topRow, "tag", ToggleLabels, out labelsIcon, 92);
            if (ScreenShare.Available)      // new app, Bedside design only (ScreenShare.cs)
            {
                Button shotBtn = null;
                shotBtn = HudIconButton(topRow, "camera", () => ScreenShare.Take(m => Toast(m), shotBtn != null ? shotBtn.gameObject : null), out _, 92);
            }
            var spacer = UIKit.NewRect("Flex", topRow); UIKit.LE(spacer, -1, -1, -1, -1, 1);
            var modeBtn = UIKit.MakeButton(topRow, "", glass, modes.CycleMode, 26, 92);
            UIKit.LE(modeBtn, 92, 92, -1, 300);
            var mh = modeBtn.gameObject.AddComponent<HorizontalLayoutGroup>();
            mh.padding = new RectOffset(20, 20, 0, 0); mh.spacing = 10; mh.childAlignment = TextAnchor.MiddleCenter;
            mh.childControlWidth = true; mh.childControlHeight = true; mh.childForceExpandWidth = false; mh.childForceExpandHeight = false;
            Object.Destroy(modeBtn.Label().gameObject);
            UIKit.MakeIcon(modeBtn.transform, "layers", Color.white, 36);
            modeLabel = UIKit.MakeText(modeBtn.transform, "", 26, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            modeLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var chev = UIKit.MakeIcon(modeBtn.transform, "chevron", new Color(1, 1, 1, 0.7f), 26);
            chev.rectTransform.localEulerAngles = new Vector3(0, 0, -90);
            var fsBtn = UIKit.MakeButton(topRow, "", glass, () => SetFullScreen(true, false), 24, 92);
            UIKit.LE(fsBtn, 92, 92, -1, 92);
            CornersIcon(fsBtn.transform, 38, false, Color.white);

            // --- vitals monitor card: labelled columns with coloured values + live ECG
            vitals.Build(topChrome, glass);

            // --- right-side tools: recenter, +, -
            var tools = UIKit.NewRect("Tools", topChrome);
            UIKit.Anchor(tools, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-104, -600), new Vector2(-18, -290));
            UIKit.VStack(tools, 14, 0);
            var recenter = UIKit.MakeButton(tools, "", glass, modes.Recenter, 26, 86);
            var ri = UIKit.MakeIcon(recenter.transform, "recenter", Color.white, 44);
            ri.rectTransform.anchorMin = ri.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            UIKit.MakeButton(tools, "+", glass, () => modes.ResizeWard(1.25f), 48, 86, Color.white);
            UIKit.MakeButton(tools, "-", glass, () => modes.ResizeWard(0.8f), 48, 86, Color.white);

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
            tabsSeg = Widgets.MakeSegmented(segHolder, new[] { "Clinical scenario", "Toxicity explorer" }, k => sim.SelectTab(k != 0), 84);
            if (explorerTab) tabsSeg.Select(1);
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
            Object.Destroy(exit.GetComponent<LayoutElement>());
            exitFsBtn.pivot = new Vector2(1, 1);
            UIKit.Anchor(exitFsBtn, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -94), new Vector2(-18, -18));
            var eh = exit.gameObject.AddComponent<HorizontalLayoutGroup>();
            eh.padding = new RectOffset(20, 24, 0, 0); eh.spacing = 12; eh.childAlignment = TextAnchor.MiddleCenter;
            eh.childControlWidth = eh.childControlHeight = true; eh.childForceExpandWidth = eh.childForceExpandHeight = false;
            var efit = exit.gameObject.AddComponent<ContentSizeFitter>();
            efit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            Object.Destroy(exit.Label().gameObject);
            CornersIcon(exit.transform, 30, true, new Color(1, 1, 1, 0.9f));
            var et = UIKit.MakeText(exit.transform, "Exit full screen", 24, new Color(1, 1, 1, 0.92f), FontStyle.Bold, TextAnchor.MiddleLeft);
            et.horizontalOverflow = HorizontalWrapMode.Overflow;
            exitCg = exit.gameObject.AddComponent<CanvasGroup>();

            LayoutSheet(true);
            ApplyFullScreen(fullScreen ? 1f : 0f);
            SetModeLabel(modes.Current);
            SetTorchVisual(modes.TorchOn);
            SetLabelsIcon();
        }

        /// <summary>First half of a rebuild: stops the full-screen animation and destroys the current HUD.</summary>
        public void Teardown()
        {
            if (fsAnim != null) { sim.StopCoroutine(fsAnim); fsAnim = null; }
            fsF = fullScreen ? 1f : 0f;
            if (canvas != null) { canvas.gameObject.SetActive(false); Object.Destroy(canvas.gameObject); }
        }

        /// <summary>Shows again a toast that was still on screen when the HUD was rebuilt.</summary>
        public void RestoreToast()
        {
            if (!string.IsNullOrEmpty(toastMsg) && Time.time < toastUntil) Toast(toastMsg, toastUntil - Time.time);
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

        public void ToggleSheet() { sheetCollapsed = !sheetCollapsed; LayoutSheet(); Haptics.Tap(); }

        /// <summary>Keeps the segmented tabs in step with the open tab (no callback when already shown).</summary>
        public void ShowTab(bool explorerTab)
        {
            if (tabsSeg != null && tabsSeg.Index != (explorerTab ? 1 : 0)) tabsSeg.Select(explorerTab ? 1 : 0);
        }

        // ------------------------------------------------------------------ full screen
        public void SetFullScreen(bool on, bool instant)
        {
            if (fullScreen == on && fsAnim == null) { ApplyFullScreen(on ? 1f : 0f); return; }
            fullScreen = on;
            sim.Modes.CloseMenu();
            if (fsAnim != null) { sim.StopCoroutine(fsAnim); fsAnim = null; }
            LayoutToast();
            if (instant || Calm) ApplyFullScreen(on ? 1f : 0f);
            else fsAnim = sim.StartCoroutine(FullScreenAnim(on ? 1f : 0f));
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

        // ------------------------------------------------------------------ mode chip, flashlight, labels
        public void SetModeLabel(TrackingMode mode)
        {
            if (modeLabel != null) modeLabel.text = string.Format(L10n.T("AR mode: {0}"), L10n.T(mode != null ? mode.Short : "3D"));
        }

        /// <summary>Short pop of the AR mode chip after a mode change.</summary>
        public void PopModeChip()
        {
            if (!Calm && modeLabel != null) AppearAnim.Apply(modeLabel.transform.parent, 0f, 0.85f);
        }

        public void SetTorchVisual(bool torchOn)
        {
            if (torchBtn == null) return;
            ((Image)torchBtn.targetGraphic).color = torchOn ? Theme.Highlight : Theme.HudButton;
            if (torchIcon != null) torchIcon.color = torchOn ? Theme.Ink : Color.white;
        }

        void SetLabelsIcon()
        {
            if (labelsIcon != null) labelsIcon.color = labelsOn ? Color.white : new Color(1, 1, 1, 0.35f);
        }

        /// <summary>Takes the labels setting at scene start.</summary>
        public void InitLabels(Ward ward)
        {
            labelsOn = lastShowLabels = AppSettings.ShowLabels;
            ward.SetLabelsVisible(labelsOn);
        }

        /// <summary>Follows Settings > Show labels when it changes.</summary>
        public void OnSettingsChanged(Ward ward)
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

        void ToggleLabels()
        {
            labelsOn = !labelsOn;
            sim.Ward.SetLabelsVisible(labelsOn);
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

        // ------------------------------------------------------------------ per-frame
        /// <summary>Tracking hint pill and toast timeout (Update).</summary>
        public void UpdateHintAndToast(TrackingMode mode)
        {
            string hint = mode != null ? mode.Hint : null;
            if (string.IsNullOrEmpty(hint) && mode != null && !(mode is FreeOrbitMode) && MotionSense.Intensity > 0.55f)
                hint = "Hold the phone steady for better tracking.";
            hintBox.gameObject.SetActive(!string.IsNullOrEmpty(hint));
            if (!string.IsNullOrEmpty(hint)) { var tr = L10n.T(hint); if (hintText.text != tr) hintText.text = tr; }
            if (toastBox.gameObject.activeSelf && Time.time > toastUntil) toastBox.gameObject.SetActive(false);
        }

        /// <summary>Vitals strip values (Update).</summary>
        public void UpdateVitals(VitalsMonitor monitor, bool explorer, HashSet<string> assessed) => vitals.UpdateValues(monitor, explorer, assessed);

        /// <summary>Sheet share, sheet shadow and ECG speed (LateUpdate).</summary>
        public void LateTick(VitalsMonitor monitor)
        {
            float target = SheetFracTarget;
            sheetFrac = Calm ? target : Mathf.Lerp(sheetFrac, target, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            if (sheetShadow != null && sheet != null)
            {
                sheetShadow.anchorMin = sheet.anchorMin; sheetShadow.anchorMax = sheet.anchorMax;
                sheetShadow.offsetMin = new Vector2(-30, -30); sheetShadow.offsetMax = new Vector2(30, 24);
            }
            vitals.UpdateEcg(monitor);
        }
    }
}
#endif
