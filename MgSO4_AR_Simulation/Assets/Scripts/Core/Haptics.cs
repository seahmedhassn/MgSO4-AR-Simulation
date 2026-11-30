#if MGSO4_READY
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// Vibration feedback through Android's Vibrator service (predefined click/tick effects on
    /// Android 10+, custom waveforms for heartbeat / seizure / alarm). Can be switched off by the user.
    /// </summary>
    public static class Haptics
    {
        static int enabledCache = -1;
        public static bool Enabled
        {
            get
            {
                if (enabledCache < 0) enabledCache = PlayerPrefs.GetInt("haptics", 1) == 1 ? 1 : 0;
                return enabledCache == 1;
            }
            set { enabledCache = value ? 1 : 0; PlayerPrefs.SetInt("haptics", enabledCache); PlayerPrefs.Save(); }
        }

        public const string IntensityKey = "haptics_intensity";
        static float intensity = -1f;

        /// <summary>Vibration strength 0..1 (default 0.6 = the original strength; 0 is practically off).
        /// Scales the amplitude and length of every effect.</summary>
        public static float Intensity
        {
            get
            {
                if (intensity < 0f) intensity = Mathf.Clamp01(PlayerPrefs.GetFloat(IntensityKey, 0.6f));
                return intensity;
            }
            // not saved here: the Settings slider sets this on every drag frame; call SaveIntensity() on release
            set { intensity = Mathf.Clamp01(value); PlayerPrefs.SetFloat(IntensityKey, intensity); }
        }

        /// <summary>Writes the intensity to disk (call when the slider is released).</summary>
        public static void SaveIntensity()
        {
            PlayerPrefs.SetFloat(IntensityKey, Intensity);
            PlayerPrefs.Save();
        }

        /// <summary>False while vibration is switched off or turned all the way down.</summary>
        static bool On => Enabled && Intensity > 0.02f;

        /// <summary>Amplitude factor: 1 at the default intensity 0.6, up to ~1.6 at full.</summary>
        static float AmpK => Intensity / 0.6f;
        /// <summary>Duration factor: 1 at the default intensity, 0.55 at the lowest, 1.3 at full.</summary>
        static float DurK => 0.55f + 0.75f * Intensity;

        /// <summary>Scaled amplitude (0 stays 0, anything else is at least 1 = the weakest the motor allows).</summary>
        static int Amp(int a) => a <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(a * AmpK), 1, 255);
        static long Dur(long ms) => ms <= 0 ? 0 : (long)Mathf.Max(1, Mathf.RoundToInt(ms * DurK));

        /// <summary>Short sample used by the Settings slider.</summary>
        public static void Preview()
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            OneShot(30, 140);
#endif
        }

        static float lastTap;

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static AndroidJavaClass effectClass;
        static int sdk = -1;
        static bool init, available, amplitudeControl;

        static void Init()
        {
            if (init) return;
            init = true;
            EnsurePermission();
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                available = vibrator != null && vibrator.Call<bool>("hasVibrator");
                if (sdk >= 26) effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                amplitudeControl = available && sdk >= 26 && vibrator.Call<bool>("hasAmplitudeControl");
            }
            catch (System.Exception e) { Debug.LogWarning("[MgSO4] haptics: " + e.Message); available = false; }
        }

        static void Predefined(int effectId, long fallbackMs, int fallbackAmp)
        {
            Init();
            if (!available) return;
            try
            {
                float k = AmpK;
                if (amplitudeControl && (k < 0.75f || k > 1.3f)) { OneShot(fallbackMs, fallbackAmp); return; }
                if (sdk >= 29)
                {
                    using (var eff = effectClass.CallStatic<AndroidJavaObject>("createPredefined", effectId)) vibrator.Call("vibrate", eff);
                }
                else OneShot(fallbackMs, fallbackAmp);
            }
            catch (System.Exception e) { Debug.LogWarning("[MgSO4] haptics: " + e.Message); }
        }

        static void OneShot(long ms, int amp)
        {
            Init();
            if (!available) return;
            try
            {
                if (sdk >= 26)
                {
                    using (var eff = effectClass.CallStatic<AndroidJavaObject>("createOneShot", Dur(ms), Amp(amp))) vibrator.Call("vibrate", eff);
                }
                else vibrator.Call("vibrate", Dur(ms));
            }
            catch (System.Exception e) { Debug.LogWarning("[MgSO4] haptics: " + e.Message); }
        }

        static void Waveform(long[] timings, int[] amps)
        {
            Init();
            if (!available) return;
            var t = new long[timings.Length];
            for (int i = 0; i < t.Length; i++) t[i] = i == 0 ? timings[0] : Dur(timings[i]);
            timings = t;
            var a = new int[amps.Length];
            for (int i = 0; i < a.Length; i++) a[i] = Amp(amps[i]);
            amps = a;
            try
            {
                if (sdk >= 26)
                {
                    using (var eff = effectClass.CallStatic<AndroidJavaObject>("createWaveform", timings, amps, -1)) vibrator.Call("vibrate", eff);
                }
                else vibrator.Call("vibrate", timings, -1);
            }
            catch (System.Exception e) { Debug.LogWarning("[MgSO4] haptics: " + e.Message); }
        }
#endif

        /// <summary>Very light tick for button presses (rate limited).</summary>
        public static void Tap()
        {
            if (!On || Time.unscaledTime - lastTap < 0.06f) return;
            lastTap = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            Predefined(2 /*EFFECT_TICK*/, 10, 60);
#endif
        }

        /// <summary>Crisp click (selecting an option, tapping an object in the ward).</summary>
        public static void Click()
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Predefined(0 /*EFFECT_CLICK*/, 18, 120);
#endif
        }

        public static void Success()
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Waveform(new long[] { 0, 25, 70, 35 }, new[] { 0, 140, 0, 220 });
#endif
        }

        public static void Error()
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Waveform(new long[] { 0, 60, 60, 60 }, new[] { 0, 255, 0, 255 });
#endif
        }

        /// <summary>Gentle "lub-dub" heartbeat (splash). strength 0..1.</summary>
        public static void Heartbeat(float strength = 0.4f)
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Init();
            if (!amplitudeControl) { if (strength > 0.5f) Predefined(2 /*TICK*/, 8, 40); return; }
            int a = Mathf.RoundToInt(Mathf.Lerp(20, 90, Mathf.Clamp01(strength)));
            Waveform(new long[] { 0, 14, 120, 12 }, new[] { 0, a, 0, Mathf.RoundToInt(a * 0.6f) });
#endif
        }

        static float motionNext; static bool motionOn;
        /// <summary>
        /// Continuous vibration that follows the phone's own movement (level 0..1, called every frame):
        /// nothing while still, barely noticeable for a small tremor, clearly noticeable for a hard
        /// shake - never strong. Implemented as overlapping short one-shots re-issued every 40 ms
        /// with the current amplitude, so the feeling rises and falls with the motion instead of
        /// pulsing. Phones without amplitude control are skipped (they only vibrate at full power).
        /// </summary>
        public static void Motion(float level)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const float threshold = 0.06f;
            if (!On || level < threshold)
            {
                if (motionOn) { motionOn = false; Init(); try { if (available) vibrator.Call("cancel"); } catch { } }
                return;
            }
            if (Time.unscaledTime < motionNext) return;
            Init();
            if (!available || !amplitudeControl) return;
            motionNext = Time.unscaledTime + 0.04f;
            motionOn = true;
            float k = Mathf.Clamp01((level - threshold) / (1f - threshold));
            OneShot((long)Mathf.Ceil(60f / DurK), Mathf.RoundToInt(Mathf.Lerp(3, 60, Mathf.Pow(k, 1.3f))));   // ~60 ms whatever the intensity, so the overlapping shots stay seamless
#endif
        }

        static float shakeNext;
        /// <summary>
        /// One soft beat whose strength follows a movement level 0..1 (for example a single shake of the
        /// phone). Rate limited to one beat per 250 ms; nothing below level 0.08; skipped on phones
        /// without amplitude control, where it could only be a full-power buzz.
        /// </summary>
        public static void ShakeBeat(float level)
        {
            if (!On || level < 0.08f || Time.unscaledTime < shakeNext) return;
            shakeNext = Time.unscaledTime + 0.25f;
#if UNITY_ANDROID && !UNITY_EDITOR
            Init();
            if (!available || !amplitudeControl) return;
            OneShot(Mathf.RoundToInt(Mathf.Lerp(12, 28, level)), Mathf.RoundToInt(Mathf.Lerp(8, 80, Mathf.Clamp01(level))));
#endif
        }

        /// <summary>Irregular rumble for an eclamptic seizure (~1.5 s).</summary>
        public static void Seizure()
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            var t = new long[16]; var a = new int[16];
            for (int i = 0; i < 16; i++) { t[i] = i % 2 == 0 ? Random.Range(40, 90) : Random.Range(30, 70); a[i] = i % 2 == 0 ? Random.Range(150, 256) : 0; }
            Waveform(t, a);
#endif
        }

        /// <summary>Monitor alarm: three short buzzes.</summary>
        public static void Alarm()
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Waveform(new long[] { 0, 80, 90, 80, 90, 80 }, new[] { 0, 200, 0, 200, 0, 200 });
#endif
        }

        // Handheld.Vibrate is referenced (never called) so Unity adds the VIBRATE permission to the
        // Android manifest. neverVibrate is a mutable static that nothing sets, so the compiler cannot
        // fold the branch away, yet it is always false at runtime. EnsurePermission is called from
        // Init() so the method is not stripped as unused.
#if UNITY_ANDROID || UNITY_IOS
        static bool neverVibrate = false;
        static void EnsurePermission() { if (neverVibrate) Handheld.Vibrate(); }
#endif
    }
}
#endif
