#if MGSO4_READY
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// Very soft, barely audible tap sound for buttons. The clip is generated in code (no audio asset):
    /// 25 ms mono at 22050 Hz, a 2.2 kHz sine burst with ~6 ms exponential decay over a faint low
    /// thump, 1 ms fade-in, peak about 0.12. Played through one persistent 2D AudioSource.
    /// Settings: UISound.Enabled ("ui_sounds", default on) and UISound.Volume ("ui_sounds_volume", 0..1, default 0.5).
    /// </summary>
    public static class UISound
    {
        public const string EnabledKey = "ui_sounds", VolumeKey = "ui_sounds_volume";
        const int Rate = 22050;

        static AudioSource source;
        static AudioClip clip;
        static float lastPlay = -1f;
        static int enabledCache = -1;
        static float volumeCache = -1f;

        public static bool Enabled
        {
            get
            {
                if (enabledCache < 0) enabledCache = PlayerPrefs.GetInt(EnabledKey, 1) == 1 ? 1 : 0;
                return enabledCache == 1;
            }
            set { enabledCache = value ? 1 : 0; PlayerPrefs.SetInt(EnabledKey, enabledCache); PlayerPrefs.Save(); }
        }

        /// <summary>0..1; the sound plays at Volume * 0.7. The setter does not save; see SaveVolume.</summary>
        public static float Volume
        {
            get
            {
                if (volumeCache < 0f) volumeCache = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.5f));
                return volumeCache;
            }
            // not saved here: the Settings slider sets this on every drag frame; call SaveVolume() on release
            set { volumeCache = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, volumeCache); }
        }

        /// <summary>Writes the volume to disk (call when the slider is released).</summary>
        public static void SaveVolume()
        {
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            PlayerPrefs.Save();
        }

        /// <summary>Tap sound (at most one every 40 ms).</summary>
        public static void Click()
        {
            if (!Enabled || Volume <= 0.001f) return;
            Play();
        }

        /// <summary>Plays the sound at the current volume even right after another one (Settings preview).</summary>
        public static void Preview()
        {
            lastPlay = -1f;
            if (Volume <= 0.001f) return;
            Play();
        }

        static void Play()
        {
            if (!Application.isPlaying) return;
            float now = Time.unscaledTime;
            if (lastPlay >= 0f && now - lastPlay < 0.04f) return;
            lastPlay = now;
            var src = Source();
            if (src == null) return;
            src.pitch = Random.Range(0.97f, 1.03f);
            src.PlayOneShot(Clip(), Volume * 0.7f);
        }

        static AudioSource Source()
        {
            if (source != null) return source;
            var go = new GameObject("UISound") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;      // 2D
            source.priority = 200;         // low priority: never steals a voice from the simulation
            source.volume = 1f;
            source.dopplerLevel = 0f;
            source.bypassReverbZones = true;
            return source;
        }

        static AudioClip Clip()
        {
            if (clip != null) return clip;
            int n = Mathf.RoundToInt(Rate * 0.025f);
            var data = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float fadeIn = Mathf.Clamp01(t / 0.001f);
                float tail = Mathf.Clamp01((0.025f - t) / 0.004f);                 // ends at exactly zero
                float click = Mathf.Sin(2f * Mathf.PI * 2200f * t) * Mathf.Exp(-t / 0.006f);
                float thump = 0.35f * Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t / 0.008f);
                data[i] = (click + thump) * fadeIn * tail;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float g = peak > 0f ? 0.12f / peak : 0f;
            for (int i = 0; i < n; i++) data[i] *= g;
            clip = AudioClip.Create("ui_click", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
#endif
