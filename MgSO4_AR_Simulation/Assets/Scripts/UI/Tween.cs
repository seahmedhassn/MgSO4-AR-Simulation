#if MGSO4_READY
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Small reusable UI animations. Each runs as a coroutine on a hidden TweenHost component added to
    /// the animated object, so it stops when that object is destroyed; starting a new tween of the
    /// same kind on the same object replaces the previous one. Time.deltaTime is used like UIFx.
    /// With AppSettings.ReduceMotion every tween jumps straight to its end value (and still calls onDone).
    ///
    ///   Tween.Fade(canvasGroup, 1f, 0.2f);
    ///   Tween.Move(rect, new Vector2(0, 40), 0.25f);
    ///   Tween.Pop(transform);
    ///   Tween.ColorTo(image, Theme.Amber, 0.3f);   // alerts: change colour once, then stay still
    /// </summary>
    public static class Tween
    {
        static bool Instant(Component c, float duration) => AppSettings.ReduceMotion || duration <= 0f || !Application.isPlaying || !c.gameObject.activeInHierarchy;

        /// <summary>Fades a CanvasGroup to alpha (adds one when given a component without it via FadeOf).</summary>
        public static void Fade(CanvasGroup cg, float to, float duration = 0.2f, Action onDone = null)
        {
            if (cg == null) return;
            if (Instant(cg, duration)) { cg.alpha = to; onDone?.Invoke(); return; }
            Host(cg).Run(TweenHost.Kind.Fade, FadeRun(cg, to, duration, onDone));
        }

        /// <summary>Fades any UI object (a CanvasGroup is added when missing).</summary>
        public static CanvasGroup FadeOf(Component c, float to, float duration = 0.2f, Action onDone = null)
        {
            if (c == null) return null;
            var cg = c.GetComponent<CanvasGroup>();
            if (cg == null) cg = c.gameObject.AddComponent<CanvasGroup>();
            Fade(cg, to, duration, onDone);
            return cg;
        }

        /// <summary>Moves a RectTransform's anchoredPosition.</summary>
        public static void Move(RectTransform rt, Vector2 to, float duration = 0.25f, Action onDone = null)
        {
            if (rt == null) return;
            if (Instant(rt, duration)) { rt.anchoredPosition = to; onDone?.Invoke(); return; }
            Host(rt).Run(TweenHost.Kind.Move, MoveRun(rt, to, duration, onDone));
        }

        /// <summary>Scale "pop": grows from `from` with a slight overshoot back to 1.</summary>
        public static void Pop(Transform t, float from = 0.92f, float duration = 0.22f, Action onDone = null)
        {
            if (t == null) return;
            if (Instant(t, duration)) { t.localScale = Vector3.one; onDone?.Invoke(); return; }
            Host(t).Run(TweenHost.Kind.Scale, PopRun(t, from, duration, onDone));
        }

        /// <summary>Scales to a uniform value.</summary>
        public static void Scale(Transform t, float to, float duration = 0.2f, Action onDone = null)
        {
            if (t == null) return;
            if (Instant(t, duration)) { t.localScale = Vector3.one * to; onDone?.Invoke(); return; }
            Host(t).Run(TweenHost.Kind.Scale, ScaleRun(t, to, duration, onDone));
        }

        /// <summary>Cross-fades a Graphic's colour (Image, Text, ...).</summary>
        public static void ColorTo(Graphic g, Color to, float duration = 0.25f, Action onDone = null)
        {
            if (g == null) return;
            if (Instant(g, duration)) { g.color = to; onDone?.Invoke(); return; }
            Host(g).Run(TweenHost.Kind.Color, ColorRun(g, to, duration, onDone));
        }

        /// <summary>Stops every tween on this object (values stay where they are).</summary>
        public static void Stop(Component c)
        {
            if (c == null) return;
            var h = c.GetComponent<TweenHost>();
            if (h != null) h.StopAllCoroutines();
        }

        static TweenHost Host(Component c)
        {
            var h = c.GetComponent<TweenHost>();
            if (h == null) { h = c.gameObject.AddComponent<TweenHost>(); h.hideFlags = HideFlags.HideInInspector; }
            return h;
        }

        static float Step(ref float t, float duration)
        {
            t += Time.deltaTime;
            return Ease.OutCubic(t / duration);
        }

        static IEnumerator FadeRun(CanvasGroup cg, float to, float d, Action done)
        {
            float a0 = cg.alpha, t = 0f;
            while (t < d && cg != null) { cg.alpha = Mathf.LerpUnclamped(a0, to, Step(ref t, d)); yield return null; }
            if (cg != null) cg.alpha = to;
            done?.Invoke();
        }

        static IEnumerator MoveRun(RectTransform rt, Vector2 to, float d, Action done)
        {
            Vector2 p0 = rt.anchoredPosition; float t = 0f;
            while (t < d && rt != null) { rt.anchoredPosition = Vector2.LerpUnclamped(p0, to, Step(ref t, d)); yield return null; }
            if (rt != null) rt.anchoredPosition = to;
            done?.Invoke();
        }

        static IEnumerator PopRun(Transform tr, float from, float d, Action done)
        {
            float t = 0f;
            tr.localScale = Vector3.one * from;
            while (t < d && tr != null)
            {
                t += Time.deltaTime;
                tr.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, Ease.OutBack(t / d));
                yield return null;
            }
            if (tr != null) tr.localScale = Vector3.one;
            done?.Invoke();
        }

        static IEnumerator ScaleRun(Transform tr, float to, float d, Action done)
        {
            Vector3 s0 = tr.localScale; float t = 0f;
            while (t < d && tr != null) { tr.localScale = Vector3.LerpUnclamped(s0, Vector3.one * to, Step(ref t, d)); yield return null; }
            if (tr != null) tr.localScale = Vector3.one * to;
            done?.Invoke();
        }

        static IEnumerator ColorRun(Graphic g, Color to, float d, Action done)
        {
            Color c0 = g.color; float t = 0f;
            while (t < d && g != null) { g.color = UnityEngine.Color.LerpUnclamped(c0, to, Step(ref t, d)); yield return null; }
            if (g != null) g.color = to;
            done?.Invoke();
        }
    }

    /// <summary>Runs the coroutines of Tween; one running tween per kind.</summary>
    public class TweenHost : MonoBehaviour
    {
        public enum Kind { Fade, Move, Scale, Color }
        readonly Coroutine[] running = new Coroutine[4];

        public void Run(Kind kind, IEnumerator routine)
        {
            int i = (int)kind;
            if (running[i] != null) StopCoroutine(running[i]);
            if (!isActiveAndEnabled) return;
            running[i] = StartCoroutine(routine);
        }
    }
}
#endif
