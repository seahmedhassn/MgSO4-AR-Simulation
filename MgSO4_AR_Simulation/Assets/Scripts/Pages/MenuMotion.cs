#if MGSO4_READY
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Small, calm tweens used by the Bedside design. Every helper finishes instantly when
    /// AppSettings.ReduceMotion is on. Unscaled time, so they also run while the game is paused.
    /// </summary>
    public static class MenuMotion
    {
        public static bool Reduced => AppSettings.ReduceMotion;

        public static float OutCubic(float t) { t = Mathf.Clamp01(t) - 1f; return t * t * t + 1f; }

        public static CanvasGroup Group(Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
            return g;
        }

        /// <summary>Fades a element in after a delay (alpha 0 to 1).</summary>
        public static void FadeIn(Component c, float delay, float duration = 0.22f)
        {
            if (c == null) return;
            var g = Group(c);
            if (Reduced) { g.alpha = 1f; return; }
            g.alpha = 0f;
            var tw = c.gameObject.AddComponent<MenuTween>();
            tw.Run(Fade(g, 0f, 1f, delay, duration));
        }

        /// <summary>Fades and rises an element that is NOT positioned by a layout group (an inner stretched rect).</summary>
        public static void FadeRise(RectTransform inner, float delay, float duration = 0.22f, float rise = 18f)
        {
            if (inner == null) return;
            var g = Group(inner);
            if (Reduced) { g.alpha = 1f; return; }
            g.alpha = 0f;
            var tw = inner.gameObject.AddComponent<MenuTween>();
            tw.Run(Rise(inner, g, delay, duration, rise));
        }

        /// <summary>Quick scale pop 0.9 to 1.08 to 1 (260 ms).</summary>
        public static void Pop(Transform t, float delay = 0f)
        {
            if (t == null || Reduced) return;
            var tw = t.gameObject.AddComponent<MenuTween>();
            tw.Run(PopRun(t, delay));
        }

        /// <summary>Alpha tween of a canvas group (for dimming rows); instant with reduce motion.</summary>
        public static void FadeTo(CanvasGroup g, float to, float duration = 0.15f)
        {
            if (g == null) return;
            if (Reduced || !g.gameObject.activeInHierarchy) { g.alpha = to; return; }
            var tw = g.GetComponent<MenuTween>();
            if (tw == null) tw = g.gameObject.AddComponent<MenuTween>();
            tw.Run(Fade(g, g.alpha, to, 0f, duration));
        }

        static IEnumerator Fade(CanvasGroup g, float from, float to, float delay, float dur)
        {
            g.alpha = from;
            float t = -delay;
            while (t < dur && g != null)
            {
                t += Time.unscaledDeltaTime;
                g.alpha = Mathf.Lerp(from, to, OutCubic(t / dur));
                yield return null;
            }
            if (g != null) g.alpha = to;
        }

        static IEnumerator Rise(RectTransform r, CanvasGroup g, float delay, float dur, float rise)
        {
            var basePos = r.anchoredPosition;
            r.anchoredPosition = basePos + new Vector2(0, -rise);
            float t = -delay;
            while (t < dur && r != null)
            {
                t += Time.unscaledDeltaTime;
                float k = OutCubic(t / dur);
                g.alpha = k;
                r.anchoredPosition = basePos + new Vector2(0, -rise * (1f - k));
                yield return null;
            }
            if (r != null) { r.anchoredPosition = basePos; g.alpha = 1f; }
        }

        static IEnumerator PopRun(Transform tr, float delay)
        {
            tr.localScale = Vector3.one * 0.9f;
            float t = -delay;
            const float dur = 0.26f;
            while (t < dur && tr != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float s = k < 0.55f ? Mathf.Lerp(0.9f, 1.08f, OutCubic(k / 0.55f)) : Mathf.Lerp(1.08f, 1f, OutCubic((k - 0.55f) / 0.45f));
                tr.localScale = Vector3.one * s;
                yield return null;
            }
            if (tr != null) tr.localScale = Vector3.one;
        }
    }

    /// <summary>Runs one coroutine at a time on its own object (a newer Run replaces the older one).</summary>
    public class MenuTween : MonoBehaviour
    {
        Coroutine running;
        IEnumerator waiting;
        public void Run(IEnumerator routine)
        {
            if (!isActiveAndEnabled) { waiting = routine; return; }   // starts when the object becomes active
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(routine);
        }
        void OnEnable()
        {
            if (waiting == null) return;
            var w = waiting; waiting = null;
            running = StartCoroutine(w);
        }
    }

    /// <summary>
    /// Bedside monitor ECG for the Home case card: draws itself left to right once (about 1.2 s,
    /// ease-out), then a soft bright dot sweeps along the trace every 2.5 s like a real monitor.
    /// With reduce motion the trace is drawn at once and the dot stays hidden.
    /// </summary>
    public class MonitorTrace : MaskableGraphic
    {
        public float Thickness = 4f;
        public float Beats = 3.2f;
        public Color GridColor = new Color(1, 1, 1, 0.05f);
        public float DrawSeconds = 1.2f, SweepSeconds = 2.5f;
        public bool Animate = true;
        public System.Action Drawn;           // called once when the trace is complete
        public Image Dot;                     // optional sweep dot (child)

        float reveal, sweep, t;
        bool drawnRaised;
        const int N = 180;

        protected override void Start()
        {
            base.Start();
            if (!Application.isPlaying) return;
            if (!Animate || MenuMotion.Reduced) { reveal = 1f; RaiseDrawn(); }
            if (Dot != null) Dot.gameObject.SetActive(false);
            SetVerticesDirty();
        }

        void RaiseDrawn()
        {
            if (drawnRaised) return;
            drawnRaised = true;
            Drawn?.Invoke();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (reveal < 1f)
            {
                t += Time.unscaledDeltaTime;
                reveal = MenuMotion.OutCubic(t / Mathf.Max(0.05f, DrawSeconds));
                if (t >= DrawSeconds) { reveal = 1f; RaiseDrawn(); }
                SetVerticesDirty();
                return;
            }
            if (Dot == null || !Animate || MenuMotion.Reduced) return;
            if (!Dot.gameObject.activeSelf) Dot.gameObject.SetActive(true);
            sweep = Mathf.Repeat(sweep + Time.unscaledDeltaTime / Mathf.Max(0.2f, SweepSeconds), 1f);
            var p = PointAt(sweep);
            Dot.rectTransform.anchoredPosition = p - rectTransform.rect.center;
            var c = Dot.color;
            c.a = 0.95f * Mathf.Clamp01(Mathf.Min(sweep, 1f - sweep) * 12f);   // fades at both ends
            Dot.color = c;
        }

        static float Beat(float x)
        {
            float y = 0f;
            y += 0.12f * Mathf.Exp(-Mathf.Pow((x - 0.18f) / 0.035f, 2));
            y -= 0.12f * Mathf.Exp(-Mathf.Pow((x - 0.30f) / 0.012f, 2));
            y += 1.00f * Mathf.Exp(-Mathf.Pow((x - 0.33f) / 0.012f, 2));
            y -= 0.25f * Mathf.Exp(-Mathf.Pow((x - 0.36f) / 0.012f, 2));
            y += 0.22f * Mathf.Exp(-Mathf.Pow((x - 0.58f) / 0.05f, 2));
            return y;
        }

        /// <summary>Point on the trace at u (0..1 across the width), in local coordinates.</summary>
        public Vector2 PointAt(float u)
        {
            var r = rectTransform.rect;
            float y = Beat(Mathf.Repeat(u * Beats, 1f));
            return new Vector2(r.xMin + u * r.width, r.yMin + r.height * (0.3f + 0.6f * y));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            // faint monitor grid
            for (int i = 1; i < 4; i++) Quad(vh, new Vector2(r.xMin, r.yMin + r.height * i / 4f), new Vector2(r.xMax, r.yMin + r.height * i / 4f), 1.5f, GridColor);
            int cols = Mathf.Max(2, Mathf.RoundToInt(r.width / Mathf.Max(1f, r.height / 4f)));
            for (int i = 1; i < cols; i++) Quad(vh, new Vector2(r.xMin + r.width * i / cols, r.yMin), new Vector2(r.xMin + r.width * i / cols, r.yMax), 1.5f, GridColor);
            int last = Mathf.CeilToInt(N * Mathf.Clamp01(reveal));
            Vector2 prev = PointAt(0f);
            for (int i = 1; i <= last; i++)
            {
                var p = PointAt((float)i / N);
                Quad(vh, prev, p, Thickness, color);
                prev = p;
            }
        }

        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, float w, Color c)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            d.Normalize();
            var n = new Vector2(-d.y, d.x) * w * 0.5f;
            var ext = d * w * 0.35f;              // small overlap so joints have no gaps
            int i = vh.currentVertCount;
            vh.AddVert(a - n - ext, c, Vector2.zero);
            vh.AddVert(a + n - ext, c, Vector2.zero);
            vh.AddVert(b + n + ext, c, Vector2.zero);
            vh.AddVert(b - n + ext, c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
#endif
