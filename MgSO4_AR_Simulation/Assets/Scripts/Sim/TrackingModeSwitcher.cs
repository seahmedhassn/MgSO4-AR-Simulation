#if MGSO4_READY
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Tracking modes of the AR simulation scene: the AR support check at start, the preferred or automatic
    /// choice (AR Foundation surface -> Vuforia marker -> camera/gyro overlay -> 3D), the "Choose AR mode"
    /// menu, the fallback when a mode fails, the flashlight and the Recenter / resize tools.
    /// </summary>
    public class TrackingModeSwitcher
    {
        readonly ARSimController sim;
        readonly Ward ward;
        readonly List<TrackingMode> modes;
        TrackingMode mode;
        bool probed, probeOk;

        GameObject modeMenu;
        bool torchOn;

        static bool Calm => ARSimController.Calm;
        SimHud Hud => sim.Hud;

        public TrackingModeSwitcher(ARSimController sim, Ward ward)
        {
            this.sim = sim;
            this.ward = ward;
            var go = sim.gameObject;
            modes = new List<TrackingMode>
            {
                go.AddComponent<ARFoundationMode>(),
                go.AddComponent<MarkerMode>(),
                go.AddComponent<CameraOverlayMode>(),
                go.AddComponent<FreeOrbitMode>(),
            };
            foreach (var m in modes) { m.Ctl = sim; m.enabled = false; }
        }

        /// <summary>The active mode (null before the first one is chosen).</summary>
        public TrackingMode Current => mode;
        public bool TorchOn => torchOn;
        public bool MenuOpen => modeMenu != null;

        /// <summary>Chooses the first tracking mode (called once at scene start, after the HUD is built).</summary>
        public void Begin()
        {
            // Start in the 3D view while the phone's AR support is checked, then pick the student's
            // preferred mode (Settings) or automatically: ARCore/ARKit -> markerless Surface (AR Foundation),
            // otherwise Vuforia marker -> Camera (gyro) -> 3D.
            SetMode(modes.First(m => m is FreeOrbitMode));
            sim.Toast("Checking AR support on this phone...", 2f);
            sim.StartCoroutine(ARFoundationMode.Probe(ok =>
            {
                if (sim == null) return;
                probed = true; probeOk = ok;
                var chosen = PreferredMode() ?? AutoMode();
                SetMode(chosen);
                sim.Toast(ok ? L10n.T("ARCore found. Using Surface AR, no marker needed.")
                         : string.Format(L10n.T("This phone has no ARCore. Using {0}."), L10n.T(chosen.Label)), 3f);
            }));
        }

        /// <summary>Scene teardown: flashlight off and the active mode left.</summary>
        public void Shutdown()
        {
            if (mode != null) { mode.SetTorch(false); mode.Exit(ward); }
        }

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
            Hud.SetTorchVisual(torchOn);
            if (!m.UsesVuforia) VuforiaSession.Release(sim);
            mode = m;
            mode.enabled = true;
            mode.Enter(ward);
            CamRef.Active = mode.Cam;
            Hud.SetModeLabel(mode);
            Hud.PopModeChip();
            PlayerPrefs.SetString("tracking_mode", mode.Short);
            sim.Toast(mode.Label);
        }

        public void ToggleTorch()
        {
            bool want = !torchOn;
            bool ok = mode != null && mode.SetTorch(want);
            torchOn = ok && want;
            Hud.SetTorchVisual(torchOn);
            if (want && !ok)
                sim.Toast(mode is FreeOrbitMode ? L10n.T("The 3D view does not use the camera, so there is no flashlight.")
                    : string.Format(L10n.T("The flashlight does not work in {0} mode on this phone. Try Surface or Marker mode."), L10n.T(mode != null ? mode.Short : "")), 4f);
        }

        public void CloseMenu() { if (modeMenu != null) Object.Destroy(modeMenu); modeMenu = null; }

        public void CycleMode()
        {
            if (modeMenu != null) { CloseMenu(); return; }
            var bg = UIKit.MakeImage(Hud.Canvas.transform, new Color(0, 0, 0, 0.6f), false, "ModeMenu");
            UIKit.Stretch(bg.rectTransform);
            modeMenu = bg.gameObject;
            var close = modeMenu.AddComponent<Button>();
            close.onClick.AddListener(CloseMenu);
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
                    CloseMenu();
                    if (mm.Available) { AppSettings.PreferredARMode = mm.Short; SetMode(mm); }
                }, 32, -1, null, TextAnchor.MiddleLeft);
                b.interactable = avail;
            }
            bool auto = string.IsNullOrEmpty(AppSettings.PreferredARMode);
            UIKit.MakeButton(card, auto ? "Choose automatically (current setting)" : "Choose automatically",
                Theme.Neutral, () =>
                {
                    CloseMenu();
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
            sim.Toast(message, 6f);
        }

        public void OnVuforiaFailed(string message)
        {
            if (mode != null && mode.UsesVuforia) SetMode(Fallback(mode));
            sim.Toast(L10n.T(message) + " " + string.Format(L10n.T("Switched to {0} mode."), L10n.T(mode != null ? mode.Short : "3D")), 6f);
        }

        public void Recenter() => mode?.Recenter();

        public void ResizeWard(float f)
        {
            if (mode != null && mode.Resize(f)) return;
            sim.Toast(mode is ARFoundationMode ? "Place the bed first: tap the ring on the surface."
                : mode is CameraOverlayMode ? "Resizing does not work in Camera mode."
                : "Point the camera at the marker first.", 2.5f);
        }
    }
}
#endif
