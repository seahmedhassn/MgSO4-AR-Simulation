#if MGSO4_READY
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// Screenshot and share, for the Bedside design of the new app only (not the Classic app).
    /// Saves a PNG in the app folder; on Android also to the gallery (Pictures/MgSO4 AR) and opens the
    /// share sheet so the student can send it. One entry point for every page: ScreenShare.Take(...).
    /// </summary>
    public class ScreenShare : MonoBehaviour
    {
        /// <summary>True when the screenshot button should be shown.</summary>
        public static bool Available
        {
            get
            {
#if UI_CLASSIC
                return false;
#else
                return !AppSettings.ClassicDesign;
#endif
            }
        }

        public static string Folder => Path.Combine(Application.persistentDataPath, "Screenshots");
        const string GalleryFolder = "Pictures/MgSO4 AR";

        static ScreenShare runner;
        static bool busy;

        /// <summary>Captures the screen at the end of this frame. hide: objects hidden during the capture
        /// (e.g. the camera button). done(message) gets a short status text to show as a toast.</summary>
        public static void Take(Action<string> done, params GameObject[] hide)
        {
            if (busy) return;
            if (runner == null)
            {
                var go = new GameObject("ScreenShare");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<ScreenShare>();
            }
            runner.StartCoroutine(runner.Run(done, hide));
        }

        IEnumerator Run(Action<string> done, GameObject[] hide)
        {
            busy = true;
            var hidden = new System.Collections.Generic.List<GameObject>();
            foreach (var g in hide) if (g != null && g.activeSelf) { g.SetActive(false); hidden.Add(g); }
            yield return new WaitForEndOfFrame();

            string msg;
            Texture2D tex = null;
            try
            {
                tex = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] png = tex.EncodeToPNG();
                string name = "MgSO4AR_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".png";
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, name);
                File.WriteAllBytes(path, png);
                msg = L10n.T("Screenshot saved");
#if UNITY_ANDROID && !UNITY_EDITOR
                if (ShareOnAndroid(png, name)) msg = L10n.T("Screenshot saved to Pictures/MgSO4 AR");
#else
                Debug.Log("[MgSO4] screenshot: " + path);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MgSO4] screenshot: " + e.Message);
                msg = L10n.T("Could not take the screenshot.");
            }
            finally
            {
                if (tex != null) Destroy(tex);
                foreach (var g in hidden) if (g != null) g.SetActive(true);
                busy = false;
            }
            Haptics.Tap();
            done?.Invoke(msg);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Writes the PNG to the gallery with MediaStore (no permission needed on Android 10+)
        /// and opens the share sheet with its content:// address.</summary>
        static bool ShareOnAndroid(byte[] png, string name)
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                using (var values = new AndroidJavaObject("android.content.ContentValues"))
                using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                using (var collection = media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                {
                    values.Call("put", "_display_name", name);
                    values.Call("put", "mime_type", "image/png");
                    values.Call("put", "relative_path", GalleryFolder);
                    using (var uri = resolver.Call<AndroidJavaObject>("insert", collection, values))
                    {
                        if (uri == null) return false;
                        var bytes = new sbyte[png.Length];
                        Buffer.BlockCopy(png, 0, bytes, 0, png.Length);
                        using (var stream = resolver.Call<AndroidJavaObject>("openOutputStream", uri))
                        {
                            stream.Call("write", bytes);
                            stream.Call("close");
                        }
                        using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                        using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                        {
                            intent.Call<AndroidJavaObject>("setType", "image/png").Dispose();
                            intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", uri).Dispose();
                            intent.Call<AndroidJavaObject>("addFlags", 1).Dispose();     // FLAG_GRANT_READ_URI_PERMISSION
                            using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, L10n.T("Share screenshot")))
                                activity.Call("startActivity", chooser);
                        }
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MgSO4] share: " + e.Message);
                return false;
            }
        }
#endif
    }
}
#endif
