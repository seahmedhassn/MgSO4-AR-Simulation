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
        public const string KeyShowSuggestions = "show_suggestions"; // 0/1: "next time" suggestions in My progress
        public const string KeyScenarioHints = "scenario_hints"; // 0/1: Study guide hint button in the AR scenario

        // Cached values (read every frame from Update loops): loaded once from PlayerPrefs on first use,
        // then kept in step by the setters and ResetDefaults.
        static bool loaded;
        static bool simSlow, textLarge, reduceMotion, showLabels, keepScreenOn;
        static bool showSuggestions;
        static bool scenarioHints;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            simSlow = PlayerPrefs.GetString(KeySimSpeed, "normal") == "slow";
            textLarge = PlayerPrefs.GetString(KeyTextSize, "normal") == "large";
            reduceMotion = PlayerPrefs.GetInt(KeyReduceMotion, 0) == 1;
            showLabels = PlayerPrefs.GetInt(KeyShowLabels, 1) == 1;
            keepScreenOn = PlayerPrefs.GetInt(KeyKeepScreenOn, 1) == 1;
            showSuggestions = PlayerPrefs.GetInt(KeyShowSuggestions, 1) == 1;
            scenarioHints = PlayerPrefs.GetInt(KeyScenarioHints, 1) == 1;
#if !UI_CLASSIC
            classicDesign = PlayerPrefs.GetString(KeyDesign, "bedside") == "classic";
#endif
        }

        public static bool SimSlow
        {
            get { Load(); return simSlow; }
            set { Load(); simSlow = value; PlayerPrefs.SetString(KeySimSpeed, value ? "slow" : "normal"); Save(); }
        }

        /// <summary>Multiplier for simulation animation and camera durations (1 = normal).</summary>
        public static float SimPace => SimSlow ? 1.6f : 1f;

        public static bool TextLarge
        {
            get { Load(); return textLarge; }
            set { Load(); textLarge = value; PlayerPrefs.SetString(KeyTextSize, value ? "large" : "normal"); Save(); }
        }

        /// <summary>Multiplier for body text sizes (1 = normal).</summary>
        public static float TextScale => TextLarge ? 1.15f : 1f;

        public static bool ReduceMotion
        {
            get { Load(); return reduceMotion; }
            set { Load(); reduceMotion = value; PlayerPrefs.SetInt(KeyReduceMotion, value ? 1 : 0); Save(); }
        }

        public static bool ShowLabels
        {
            get { Load(); return showLabels; }
            set { Load(); showLabels = value; PlayerPrefs.SetInt(KeyShowLabels, value ? 1 : 0); Save(); }
        }

        public static bool KeepScreenOn
        {
            get { Load(); return keepScreenOn; }
            set { Load(); keepScreenOn = value; PlayerPrefs.SetInt(KeyKeepScreenOn, value ? 1 : 0); ApplyScreen(); Save(); }
        }

        /// <summary>My progress, quiz result and debrief: show the "next time" suggestions (the facts are always shown).</summary>
        public static bool ShowSuggestions
        {
            get { Load(); return showSuggestions; }
            set { Load(); showSuggestions = value; PlayerPrefs.SetInt(KeyShowSuggestions, value ? 1 : 0); Save(); }
        }

        /// <summary>Shows the "Show a hint" button in the AR scenario (default on). Hints used are saved with the results.</summary>
        public static bool ScenarioHints
        {
            get { Load(); return scenarioHints; }
            set { Load(); scenarioHints = value; PlayerPrefs.SetInt(KeyScenarioHints, value ? 1 : 0); Save(); }
        }

        /// <summary>"" = choose automatically; otherwise the tracking mode short name used by ARSimController.</summary>
        public static string PreferredARMode
        {
            get => PlayerPrefs.GetString(KeyARMode, "");
            set { PlayerPrefs.SetString(KeyARMode, value ?? ""); Save(); }
        }

        public const string KeyDesign = "ui_design";            // "bedside" | "classic"
#if !UI_CLASSIC
        static bool classicDesign;
#endif

        /// <summary>True when the Classic design is shown. The classic app build (define UI_CLASSIC)
        /// is always Classic; the new app lets the user switch in Settings (default Bedside).</summary>
        public static bool ClassicDesign
        {
#if UI_CLASSIC
            get => true;
            set { }
#else
            get { Load(); return classicDesign; }
            set { Load(); classicDesign = value; PlayerPrefs.SetString(KeyDesign, value ? "classic" : "bedside"); Save(); }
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
            foreach (var k in new[] { KeySimSpeed, KeyTextSize, KeyReduceMotion, KeyShowLabels, KeyKeepScreenOn, KeyARMode, KeyShowSuggestions, KeyScenarioHints })
                PlayerPrefs.DeleteKey(k);
            // defaults, matching Load(); the design key is not reset
            Load();
            simSlow = false; textLarge = false; reduceMotion = false; showLabels = true; keepScreenOn = true;
            showSuggestions = true;
            scenarioHints = true;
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
