#if MGSO4_READY
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>Settings: a plain grouped list (Display, Sound and touch, Simulation, Feedback, Reset).</summary>
    public partial class MenuController
    {
        static readonly string[] ARModes = { "", "Surface", "Marker", "3D" };   // short names used by ARSimController

        void SettingsPage()
        {
            SetTitle("Settings");

            // ---- Display
            var disp = SettingsWidgets.Group(body, "Display");
            if (AppSettings.CanSwitchDesign)
                SettingsWidgets.SegmentRow(disp, "Design", "Classic is the original look of the app.",
                    new[] { "Bedside", "Classic" }, C ? 1 : 0, i => AppSettings.ClassicDesign = i == 1);
            string mode = Theme.Mode ?? "light";
            int modeIdx = mode == "dark" ? 1 : mode == "auto" ? 2 : 0;
            SettingsWidgets.SegmentRow(disp, "Appearance", null, new[] { "Light", "Dark", "Auto" }, modeIdx,
                i => Theme.Mode = i == 1 ? "dark" : i == 2 ? "auto" : "light");
            SettingsWidgets.SegmentRow(disp, "Language", null, new[] { "English", "العربية" }, L10n.IsArabic ? 1 : 0,
                i => L10n.SetLanguage(i == 1 ? "ar" : "en"));
            SettingsWidgets.SegmentRow(disp, "Text size", null, new[] { "Normal", "Large" }, AppSettings.TextLarge ? 1 : 0,
                i => AppSettings.TextLarge = i == 1);

            // ---- Sound and touch
            var touch = SettingsWidgets.Group(body, "Sound and touch");
            SettingsWidgets.SliderHandle volume = null, strength = null;
            var soundRow = SettingsWidgets.SwitchRow(touch, "Sounds", "Soft click when you tap a button", UISound.Enabled, v =>
            {
                Quiet(() => UISound.Enabled = v);
                if (volume != null) volume.SetEnabled(v);
                if (v) UISound.Preview();
            });
            volume = SettingsWidgets.SliderRow(soundRow, "Volume", UISound.Volume, UISound.Enabled,
                v => Quiet(() => UISound.Volume = v), () => { UISound.SaveVolume(); UISound.Preview(); });
            var hapticRow = SettingsWidgets.SwitchRow(touch, "Haptics", "Vibration that follows the phone's movement and the patient's pulse", Haptics.Enabled, v =>
            {
                Quiet(() => Haptics.Enabled = v);
                if (strength != null) strength.SetEnabled(v);
                if (v) Haptics.Preview();
            });
            strength = SettingsWidgets.SliderRow(hapticRow, "Strength", Haptics.Intensity, Haptics.Enabled,
                v => Quiet(() => Haptics.Intensity = v), () => { Haptics.SaveIntensity(); Haptics.Preview(); });

            // ---- Simulation
            var sim = SettingsWidgets.Group(body, "Simulation");
            SettingsWidgets.SegmentRow(sim, "Speed", "Slow gives you more time to watch each step.", new[] { "Normal", "Slow" },
                AppSettings.SimSlow ? 1 : 0, i => Quiet(() => AppSettings.SimSlow = i == 1));
            int arIdx = Mathf.Max(0, Array.IndexOf(ARModes, AppSettings.PreferredARMode));
            SettingsWidgets.SegmentRow(sim, "AR mode", "Auto picks the best mode this phone supports.", new[] { "Auto", "Surface", "Marker", "3D" },
                arIdx, i => Quiet(() => AppSettings.PreferredARMode = ARModes[i]));
            SettingsWidgets.SwitchRow(sim, "Show labels on equipment", "Names next to the pump, the vials and the other objects in the scene.",
                AppSettings.ShowLabels, v => Quiet(() => AppSettings.ShowLabels = v));
            SettingsWidgets.SwitchRow(sim, "Hints in the scenario", "Adds a hint button to each step. Hints you open are saved with your results.",
                AppSettings.ScenarioHints, v => Quiet(() => AppSettings.ScenarioHints = v));
            SettingsWidgets.SwitchRow(sim, "Reduce motion", "Turns off the heart trace animation and shortens page slides.",
                AppSettings.ReduceMotion, v => Quiet(() => AppSettings.ReduceMotion = v));
            SettingsWidgets.SwitchRow(sim, "Keep screen on", "Stops the screen from turning off during the simulation.",
                AppSettings.KeepScreenOn, v => Quiet(() => AppSettings.KeepScreenOn = v));

            // ---- Feedback (My progress, test result and debrief)
            var feedback = SettingsWidgets.Group(body, "Feedback");
            SettingsWidgets.SwitchRow(feedback, "Show suggestions", "After a test or the scenario, show what to review next time, with a link to the Learn topic.",
                AppSettings.ShowSuggestions, v => Quiet(() => AppSettings.ShowSuggestions = v));

            // ---- Reset (two taps, no dialog)
            bool armed = false;
            Button reset = null;
            var note = UIKit.NewRect("ResetNote", body);
            reset = Btn(body, "Reset settings", () =>
            {
                if (!armed)
                {
                    armed = true;
                    ArmDanger(reset, "Tap again to reset settings");
                    note.gameObject.SetActive(true);
                    return;
                }
                ResetAllSettings();
            }, Bk.Danger, Theme.DangerBg, 32, 104);
            note.SetAsLastSibling();
            UIKit.VStack(note, 0, 0);
            UIKit.MakeText(note, "This puts every setting back to its default. Your language, design and results stay as they are.", 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
            note.gameObject.SetActive(false);
            UIKit.MakeText(body, "Your choices are saved on this phone.", 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
            WhatsNewButton(body);      // MenuController.Research.cs
            UpdateHistoryButton(body);  // MenuController.Updates.cs
        }

        void ResetAllSettings()
        {
            Quiet(() =>
            {
                UISound.Enabled = true; UISound.Volume = 0.5f;
                Haptics.Enabled = true; Haptics.Intensity = 0.6f;
                UISound.SaveVolume(); Haptics.SaveIntensity();
            });
            AppSettings.ResetDefaults();      // raises AppSettings.Changed: the page is redrawn
            Theme.Mode = "auto";
            toastAfterRebuild = "Settings reset";
            OnPrefsChanged();
        }
    }
}
#endif
