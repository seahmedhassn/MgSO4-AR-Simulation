#if MGSO4_READY
using System;
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// Every user setting of the app, stored in PlayerPrefs so the app remembers it between launches.
    /// Language lives in L10n, appearance in Theme.Mode, sounds in UISound.Enabled, haptics in Haptics.Enabled;
    /// the rest is here. Raise Changed after any change so open screens can refresh.
    /// </summary>
    public static class AppSettings
    {
        public static event Action Changed;

        public const string KeySimSpeed = "sim_speed";          // "normal" | "slow"
        public const string KeyTextSize = "text_size";          // "normal" | "large"
        public const string KeyReduceMotion = "reduce_motion";  // 0/1
        public const string KeyShowLabels = "show_labels";      // 0/1
        public const string KeyKeepScreenOn = "keep_screen_on"; // 0/1
        public const string KeyARMode = "tracking_mode_user";   // "" = auto, else a tracking mode short name

        public static bool SimSlow
        {
            get => PlayerPrefs.GetString(KeySimSpeed, "normal") == "slow";
            set { PlayerPrefs.SetString(KeySimSpeed, value ? "slow" : "normal"); Save(); }
        }

        /// <summary>Multiplier for simulation animation and camera durations (1 = normal).</summary>
        public static float SimPace => SimSlow ? 1.6f : 1f;

        public static bool TextLarge
        {
            get => PlayerPrefs.GetString(KeyTextSize, "normal") == "large";
            set { PlayerPrefs.SetString(KeyTextSize, value ? "large" : "normal"); Save(); }
        }

        /// <summary>Multiplier for body text sizes (1 = normal).</summary>
        public static float TextScale => TextLarge ? 1.15f : 1f;

        public static bool ReduceMotion
        {
            get => PlayerPrefs.GetInt(KeyReduceMotion, 0) == 1;
            set { PlayerPrefs.SetInt(KeyReduceMotion, value ? 1 : 0); Save(); }
        }

        public static bool ShowLabels
        {
            get => PlayerPrefs.GetInt(KeyShowLabels, 1) == 1;
            set { PlayerPrefs.SetInt(KeyShowLabels, value ? 1 : 0); Save(); }
        }

        public static bool KeepScreenOn
        {
            get => PlayerPrefs.GetInt(KeyKeepScreenOn, 1) == 1;
            set { PlayerPrefs.SetInt(KeyKeepScreenOn, value ? 1 : 0); ApplyScreen(); Save(); }
        }

        /// <summary>"" = choose automatically; otherwise the tracking mode short name used by ARSimController.</summary>
        public static string PreferredARMode
        {
            get => PlayerPrefs.GetString(KeyARMode, "");
            set { PlayerPrefs.SetString(KeyARMode, value ?? ""); Save(); }
        }

        public const string KeyDesign = "ui_design";            // "bedside" | "classic"

        /// <summary>True when the Classic design is shown. The classic app build (define UI_CLASSIC)
        /// is always Classic; the new app lets the user switch in Settings (default Bedside).</summary>
        public static bool ClassicDesign
        {
#if UI_CLASSIC
            get => true;
            set { }
#else
            get => PlayerPrefs.GetString(KeyDesign, "bedside") == "classic";
            set { PlayerPrefs.SetString(KeyDesign, value ? "classic" : "bedside"); Save(); }
#endif
        }

        /// <summary>False in the classic app build, where the design cannot be changed.</summary>
        public static bool CanSwitchDesign
        {
#if UI_CLASSIC
            get => false;
#else
            get => true;
#endif
        }

        public static void ApplyScreen()
        {
            Screen.sleepTimeout = KeepScreenOn ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        /// <summary>Restores every setting in this class to its default.</summary>
        public static void ResetDefaults()
        {
            foreach (var k in new[] { KeySimSpeed, KeyTextSize, KeyReduceMotion, KeyShowLabels, KeyKeepScreenOn, KeyARMode })
                PlayerPrefs.DeleteKey(k);
            ApplyScreen();
            Save();
        }

        static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() => ApplyScreen();
    }
}
#endif
