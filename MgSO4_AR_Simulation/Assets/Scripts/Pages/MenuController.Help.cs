#if MGSO4_READY
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>How to use (replaces the old "AR Marker &amp; Help" page) and the full-screen marker.</summary>
    public partial class MenuController
    {
        RectTransform HelpSection(string title)
        {
            var c = Card(body);
            UIKit.MakeText(c, "<b>" + L10n.T(title) + "</b>", C ? 34 : 30, Ink);
            return c;
        }

        void HelpText(RectTransform card, string text) => UIKit.MakeText(card, text, 28, Ink);

        void HowToPage()
        {
            SetTitle("How to use");
            WhatsNewButton(body);      // MenuController.Research.cs
            GuideButton(body);         // MenuController.Guide.cs

            var a = HelpSection("What this app is for");
            HelpText(a, "This app helps you practise giving magnesium sulfate (MgSO4) to a woman with severe pre-eclampsia or eclampsia. You read the facts, practise the dose calculations, test yourself and then care for a simulated patient in AR. It is part of a study at the Faculty of Nursing, Mansoura University.");

            var o = HelpSection("Recommended order");
            HelpText(o, "1. Learn\n2. Dose calculations\n3. Knowledge test\n4. AR Clinical simulation\n5. My results");
            UIKit.MakeText(o, "You can open any step at any time. If your instructor gives you a different order, follow it.", 26, Sub);

            var s = HelpSection("AR on a table or floor");
            HelpText(s, "On phones with ARCore the simulation uses Surface mode. Move the phone slowly over a table or the floor until the ring appears, then tap to place the bed. Pinch with two fingers, or use + and -, to resize it. Tap Recenter to pick the bed up and place it again. Step back or walk around the bed to see the whole bedside.");
            UIKit.MakeText(s, "Camera mode works on most other phones: hold the phone up and look around, and tap Recenter to bring the ward in front of you.", 26, Sub);

            var m = HelpSection("Printed marker");
            HelpText(m, "If Surface mode does not work on your phone, use the marker. Print it 18 cm wide (the file MgSO4_AR_Marker_A4.pdf in Documents/App Guide), or show it full screen on a second phone, tablet or laptop. Put it flat on a table and point this phone at it. Pinch to resize the bed and tap Recenter to place it again.");
            if (Prim.Marker != null)
            {
                var holder = UIKit.NewRect("MarkerHolder", m);
                UIKit.LE(holder, 600, 600);
                var raw = UIKit.NewRect("Marker", holder).gameObject.AddComponent<RawImage>();
                raw.texture = Prim.Marker;
                raw.raycastTarget = false;
                raw.rectTransform.anchorMin = raw.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                raw.rectTransform.sizeDelta = new Vector2(600f * Prim.Marker.width / Prim.Marker.height, 600f);
                Btn(m, "Show marker full screen", ShowMarkerFullscreen, Bk.Primary, Theme.Primary, 34, 110);
            }

            var d = HelpSection("Phones without AR");
            HelpText(d, "On phones without AR the simulation opens in 3D view. Drag with one finger to turn the ward and pinch to zoom. The steps and questions are the same.");

            var f = HelpSection("Full screen in the AR view");
            HelpText(f, "Tap the full screen button in the AR view to hide the panel and see more of the scene. Tap it again to bring the panel back.");

            var q = HelpSection("In the simulation");
            HelpText(q, "Read the panel and answer, then tap the highlighted objects in the scene: the knee for the reflex, the chest for breathing, the urine bag, the pump, the vials, the oxygen mask and the antidote.");

            var t = HelpSection("Tips");
            HelpText(t, "• Use the app in good light. AR needs to see the table or floor clearly.\n• Allow camera access when the phone asks. Without it the simulation opens in 3D view.\n• Sounds, haptics, language and appearance are in Settings.");
            Btn(t, "Open settings", OpenSettings, Bk.Secondary, Theme.Neutral, 32, 100);

            var k = HelpSection("Questions");
            HelpText(k, "Ask your instructor or the research team if something does not work or you are not sure what to do.");

            var r = HelpSection("References used to build this app");
            UIKit.MakeText(r,
                "1. El-Kurdy RM, Shiba HAA, Hassan MS, Osman NE. Effect of applying AR simulation on nursing students' knowledge, self-efficacy and clinical reasoning competency in MgSO4 administration for eclamptic patients: an RCT (proposal). Faculty of Nursing, Mansoura University, 2026.\n" +
                "2. Eclampsia and role of magnesium sulfate, summary notes (ACOG recommendations).\n" +
                "3. Jhpiego. MgSO4 Dosing and Monitoring Checklist. 2017.\n" +
                "4. USAID MaMoni MNCSP. Flow chart for specific management of severe pre-eclampsia and eclampsia (WHO guidelines). 2020.\n" +
                "5. AHRQ Safety Program for Perinatal Care. Safe Medication Administration: Magnesium Sulfate.", 26, Sub);
            UIKit.MakeText(body, string.Format(L10n.T("Version {0}  |  Vuforia licence {1}"), Application.version,
                L10n.T(string.IsNullOrEmpty(MarkerMode.LicenseKey) ? "missing" : "installed")), 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        void ShowMarkerFullscreen()
        {
            if (Prim.Marker == null) return;
            overlay = UIKit.MakeImage(canvas.transform, Color.white, false, "MarkerOverlay").gameObject;
            var rt = (RectTransform)overlay.transform;
            UIKit.Stretch(rt);
            var raw = UIKit.NewRect("Marker", rt).gameObject.AddComponent<RawImage>();
            raw.texture = Prim.Marker;
            raw.raycastTarget = false;
            var fitter = raw.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)Prim.Marker.width / Prim.Marker.height;
            var close = overlay.AddComponent<Button>();
            close.onClick.AddListener(CloseOverlay);
            var t = UIKit.MakeText(rt, "Tap anywhere to close", 28, new Color(0.3f, 0.3f, 0.3f), FontStyle.Normal, TextAnchor.LowerCenter);
            UIKit.Stretch(t.rectTransform, 0, 0, 0, 40);
            Screen.brightness = 1f;
        }

        void CloseOverlay()
        {
            if (overlay != null) Destroy(overlay);
            overlay = null;
        }
    }
}
#endif
