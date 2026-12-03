#if MGSO4_READY
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>One short colour fade on a UI graphic (instant with Reduce motion), then it stays still.</summary>
    public class SimFade : MonoBehaviour
    {
        Graphic g;
        Color from, to;
        float t = 1f, dur = 0.4f;

        public static void To(Graphic g, Color c, float duration = 0.4f)
        {
            if (g == null) return;
            var f = g.GetComponent<SimFade>();
            if (duration <= 0.01f || AppSettings.ReduceMotion || !g.gameObject.activeInHierarchy)
            {
                if (f != null) f.t = 1f;
                g.color = c;
                return;
            }
            if (f == null) f = g.gameObject.AddComponent<SimFade>();
            if (f.t < 1f && f.to == c) return;
            f.g = g; f.from = g.color; f.to = c; f.dur = duration; f.t = 0f;
        }

        void Update()
        {
            if (t >= 1f || g == null) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / dur);
            g.color = Color.Lerp(from, to, Ease.InOutSine(t));
        }
    }
}
#endif
