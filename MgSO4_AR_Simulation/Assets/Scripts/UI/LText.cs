#if MGSO4_READY
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Legacy uGUI Text that localizes and lays out Arabic itself.
    /// - text setter stores the source; the getter (and Source) return it unchanged.
    /// - If the whole source is a translation key, L10n.T(source) is shown instead.
    /// - Strings that contain Arabic are shaped, wrapped to the rect width per visual line and
    ///   reordered right to left (uGUI can do neither); they use an Arabic OS font.
    /// - While Arabic is selected, left/right alignment is mirrored.
    /// - Base font sizes below 50 follow AppSettings.TextScale (large text setting).
    /// Refreshes itself on L10n.Changed, AppSettings.Changed and when its width changes.
    /// </summary>
    public class LText : Text
    {
        static readonly string[] ArabicFontNames = { "Noto Naskh Arabic UI", "Noto Naskh Arabic", "Noto Sans Arabic", "Segoe UI", "Tahoma", "Arial", "Roboto" };
        // Matched (case-insensitive substring) against Font.GetOSInstalledFontNames(), in this order.
        // Android reports names like "NotoNaskhArabicUI-Regular", which the display names above may not match.
        static readonly string[] ArabicFontPatterns = { "NaskhArabicUI", "NaskhArabic", "SansArabicUI", "SansArabic", "Segoe UI", "Tahoma", "Arial" };
        static Font arabicFont;
        static bool arabicFontTried;
        public static Font ArabicFont
        {
            get
            {
                if (arabicFont == null && !arabicFontTried)
                {
                    arabicFontTried = true;     // create once; do not retry every call if it fails
                    try
                    {
                        string chosen = PickArabicFontName();
                        if (chosen != null) arabicFont = Font.CreateDynamicFontFromOSFont(chosen, 32);
                        if (arabicFont == null)
                        {
                            chosen = string.Join(", ", ArabicFontNames);
                            arabicFont = Font.CreateDynamicFontFromOSFont(ArabicFontNames, 32);
                        }
                        Debug.Log("[MgSO4] Arabic font: " + (arabicFont != null ? chosen : "none"));
                    }
                    catch (System.Exception e) { Debug.LogWarning("[LText] Arabic font: " + e.Message); }
                }
                return arabicFont;
            }
        }

        static string PickArabicFontName()
        {
            string[] installed = null;
            try { installed = Font.GetOSInstalledFontNames(); }
            catch (System.Exception e) { Debug.LogWarning("[LText] font list: " + e.Message); }
            if (installed == null || installed.Length == 0) return null;
            foreach (var pattern in ArabicFontPatterns)
                foreach (var name in installed)
                    if (!string.IsNullOrEmpty(name) && name.IndexOf(pattern, System.StringComparison.OrdinalIgnoreCase) >= 0
                        && name.IndexOf("Typesetting", System.StringComparison.OrdinalIgnoreCase) < 0)   // calligraphic: tiny glyphs, narrow spaces
                        return name;
            return null;
        }

        string source = "";
        bool inPopulate;

        // values we applied; anything else seen on the component was set from outside and becomes the new base
        Font baseFont, appliedFont;
        FontStyle baseStyle, appliedStyle;
        TextAnchor baseAlign, appliedAlign;
        HorizontalWrapMode baseWrap, appliedWrap;
        int baseSize = -1, appliedSize = -1;
        bool captured;
        float lastWidth = -1f;
        bool arabicLayout;
        float unwrappedWidth;               // Arabic only: width of the shaped text on one line per paragraph

        static int version;                 // bumped on language / settings changes
        int seenVersion = -1;
        static bool hooked;
        static readonly HashSet<LText> pending = new HashSet<LText>();

        /// <summary>The text as set by code (English key or composed text), before translation.</summary>
        public string Source => source;

        public override string text
        {
            get => inPopulate ? base.text : source;
            set
            {
                value = value ?? "";
                if (value == source && seenVersion == version && captured) return;
                source = value;
                Refresh();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Hook();
            if (seenVersion != version) Refresh();
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            L10n.Changed += Bump;
            AppSettings.Changed += Bump;
        }

        static void Bump()
        {
            version++;
            // refresh every live LText (disabled ones refresh on enable)
            foreach (var t in Resources.FindObjectsOfTypeAll<LText>())
                if (t != null && t.isActiveAndEnabled) t.Refresh();
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            // font, size or alignment changed from outside since the last refresh: re-apply next frame
            if (captured && Application.isPlaying && (font != appliedFont || fontSize != appliedSize || alignment != appliedAlign || fontStyle != appliedStyle))
            {
                pending.Add(this);
                LTextReflow.Ensure();
            }
            inPopulate = true;
            try { base.OnPopulateMesh(toFill); }
            finally { inPopulate = false; }
        }

        void Capture()
        {
            if (!captured || font != appliedFont) { baseFont = font; }
            if (!captured || fontStyle != appliedStyle) baseStyle = fontStyle;
            if (!captured || alignment != appliedAlign) baseAlign = alignment;
            if (!captured || horizontalOverflow != appliedWrap) baseWrap = horizontalOverflow;
            if (!captured || fontSize != appliedSize) baseSize = fontSize;
            captured = true;
        }

        /// <summary>Re-applies translation, font, size, alignment and Arabic layout.</summary>
        public void Refresh()
        {
            Capture();
            seenVersion = version;

            // size
            int size = baseSize < 50 ? Mathf.RoundToInt(baseSize * AppSettings.TextScale) : baseSize;
            if (fontSize != size) fontSize = size;
            appliedSize = size;

            string shown = L10n.T(source);
            bool hasArabic = ArabicShaper.ContainsArabic(shown);
            arabicLayout = hasArabic;

            // font
            Font f = baseFont;
            FontStyle st = baseStyle;
            if (hasArabic && ArabicFont != null)
            {
                f = ArabicFont;
                if (baseFont != null && baseFont == UIKit.FontBold && st == FontStyle.Normal) st = FontStyle.Bold;
                else if (baseFont != null && baseFont == UIKit.FontBold && st == FontStyle.Italic) st = FontStyle.BoldAndItalic;
            }
            if (font != f) font = f;
            if (fontStyle != st) fontStyle = st;
            appliedFont = font; appliedStyle = st;

            // alignment
            var al = L10n.IsRTL ? MirrorAlign(baseAlign) : baseAlign;
            if (alignment != al) alignment = al;
            appliedAlign = al;

            // Keep the caller's wrap mode (a label set to Overflow must stay on one line). For wrapped
            // Arabic we insert the line breaks ourselves (Layout) only when a paragraph is wider than the rect.
            var wrap = baseWrap;
            if (horizontalOverflow != wrap) horizontalOverflow = wrap;
            appliedWrap = wrap;

            if (hasArabic)
            {
                float w = rectTransform.rect.width;
                lastWidth = w;
                // our line breaks must not change the preferred width, or a label sized by it would
                // shrink and re-wrap every frame: preferredWidth reports the unwrapped width instead
                unwrappedWidth = UnwrappedWidth(shown);
                shown = Layout(shown, baseWrap == HorizontalWrapMode.Wrap ? w : 0f);
            }
            if (base.text != shown) base.text = shown;
        }

        public static TextAnchor MirrorAlign(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
                case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
                case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
                case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
                default: return a;
            }
        }

        /// <summary>For Arabic, the width of the unwrapped shaped text (independent of the line breaks
        /// Layout inserts), so layout groups that size the label by it reach a fixed point.</summary>
        public override float preferredWidth => arabicLayout ? unwrappedWidth + WrapMargin : base.preferredWidth;

        /// <summary>Lines are broken this far inside the rect so uGUI never re-breaks them; preferredWidth
        /// includes it, so a label sized by its preferred width does not wrap at all.</summary>
        const float WrapMargin = 2f;

        // ------------------------------------------------------------------ Arabic layout
        static TextGenerator measureGen;

        float UnwrappedWidth(string logical)
        {
            if (font == null) return 0f;
            float max = 0f;
            foreach (var para in ArabicShaper.Shape(logical).Replace("\r\n", "\n").Split('\n'))
                if (para.Length > 0) max = Mathf.Max(max, Measure(para));
            return max;
        }

        float Measure(string s)
        {
            if (measureGen == null) measureGen = new TextGenerator();
            var settings = GetGenerationSettings(Vector2.zero);
            settings.richText = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.generateOutOfBounds = true;
            return measureGen.GetPreferredWidth(StripTags(s), settings) / Mathf.Max(0.0001f, pixelsPerUnit);
        }

        static string StripTags(string s)
        {
            if (s.IndexOf('<') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                int len = s[i] == '<' ? ArabicShaper.TagLength(s, i) : 0;
                if (len > 0) { i += len - 1; continue; }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        /// <summary>Shapes, wraps (width &gt; 0) and reorders logical text into visual lines.</summary>
        string Layout(string logical, float width)
        {
            string shaped = ArabicShaper.Shape(logical);
            var state = new ArabicShaper.TagState();
            var outSb = new StringBuilder(shaped.Length + 32);
            var paragraphs = shaped.Replace("\r\n", "\n").Split('\n');
            float limit = width > WrapMargin + 1f ? width - WrapMargin : 0f;     // the only margin
            for (int p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0) outSb.Append('\n');
                var para = paragraphs[p];
                if (limit <= 0f || para.Length == 0 || Measure(para) <= limit)
                {
                    outSb.Append(ArabicShaper.ToVisual(para, state));
                    continue;
                }
                var words = para.Split(' ');
                var line = new StringBuilder();
                bool firstLine = true;
                foreach (var word in words)
                {
                    if (line.Length == 0) { line.Append(word); continue; }
                    string candidate = line + " " + word;
                    if (Measure(candidate) <= limit) { line.Append(' ').Append(word); continue; }
                    if (!firstLine) outSb.Append('\n');
                    outSb.Append(ArabicShaper.ToVisual(line.ToString(), state));
                    firstLine = false;
                    line.Length = 0;
                    line.Append(word);
                }
                if (line.Length > 0)
                {
                    if (!firstLine) outSb.Append('\n');
                    outSb.Append(ArabicShaper.ToVisual(line.ToString(), state));
                }
            }
            return outSb.ToString();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!arabicLayout || !captured || baseWrap != HorizontalWrapMode.Wrap) return;
            float w = rectTransform.rect.width;
            if (Mathf.Abs(w - lastWidth) < 0.5f) return;
            // never mark layout dirty from inside a layout rebuild: re-flow on the next LateUpdate
            pending.Add(this);
            LTextReflow.Ensure();
        }

        internal static void FlushPending()
        {
            if (pending.Count == 0) return;
            var list = new List<LText>(pending);
            pending.Clear();
            foreach (var t in list) if (t != null && t.isActiveAndEnabled) t.Refresh();
        }
    }

    /// <summary>Hidden helper that re-flows Arabic LText components after their width changed.</summary>
    public class LTextReflow : MonoBehaviour
    {
        static LTextReflow inst;
        public static void Ensure()
        {
            if (inst != null || !Application.isPlaying) return;
            var go = new GameObject("LTextReflow") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            inst = go.AddComponent<LTextReflow>();
        }
        void LateUpdate() => LText.FlushPending();
    }
}
#endif
