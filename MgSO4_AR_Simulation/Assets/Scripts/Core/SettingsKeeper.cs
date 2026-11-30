#if MGSO4_READY
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// Persistent helper created before the first scene: applies the screen settings at start, writes
    /// PlayerPrefs to disk when the app is paused or closed (Android may kill a paused app), and
    /// re-applies the theme when the app comes back, so "auto" follows a changed system dark mode.
    /// </summary>
    public class SettingsKeeper : MonoBehaviour
    {
        static SettingsKeeper inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("SettingsKeeper") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            inst = go.AddComponent<SettingsKeeper>();
        }

        void Start()
        {
            AppSettings.ApplyScreen();
            Theme.Apply();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
            else Theme.OnFocus();
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus) Theme.OnFocus();
            else PlayerPrefs.Save();
        }

        void OnApplicationQuit() => PlayerPrefs.Save();
    }
}
#endif
