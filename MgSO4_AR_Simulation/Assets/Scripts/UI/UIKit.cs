#if MGSO4_READY
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Colour tokens. Two designs chosen at runtime (AppSettings.ClassicDesign): Bedside (DESIGN.md)
    /// and Classic (the original teal/blue medical palette), each with a light and a dark variant.
    /// Theme.Mode = "light" | "dark" | "auto" (auto follows Android night mode). Apply() re-reads both
    /// settings and swaps every colour; Changed fires when the effective palette changed. Colours are
    /// read when an element is built, so open pages rebuild themselves on Theme.Changed.
    /// </summary>
    public static class Theme
    {
        public static event Action Changed;
        public const string ModeKey = "theme_mode";

        public static Color Bg, Panel, Card, CardLight, Surface, Border, Primary, PrimaryDark, Blue, Accent, AccentText,
            Danger, Success, Info, Purple, Orange, Text, SubText, Neutral, Navy,
            VitalGreen, VitalRed, VitalCyan, VitalYellow, Highlight, Hud, HudButton,
            SuccessBg, DangerBg, WarnBg, InfoBg,
            Amber, Alert, MonitorBg, Hairline, Green;

        /// <summary>Dark ink of the current design (readable on light fills in both themes).</summary>
        public static Color Ink;

        public static bool IsDark { get; private set; }
        public static bool IsClassic { get; private set; }

        /// <summary>"light", "dark" or "auto" (default). Setting it saves and applies the theme.</summary>
        public static string Mode
        {
            get
            {
                string m = "auto";
                try { m = PlayerPrefs.GetString(ModeKey, "auto"); } catch { }
                return m == "light" || m == "dark" ? m : "auto";
            }
            set
            {
                string m = value == "light" || value == "dark" ? value : "auto";
                PlayerPrefs.SetString(ModeKey, m);
                PlayerPrefs.Save();
                Apply();
            }
        }

        static bool applied;
        static Theme() { Apply(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Apply();
            AppSettings.Changed -= Apply;
            AppSettings.Changed += Apply;
        }

        /// <summary>Re-reads Mode and AppSettings.ClassicDesign and swaps every colour.</summary>
        public static void Apply()
        {
            bool classic = false, dark = false;
            try
            {
                classic = AppSettings.ClassicDesign;
                string m = Mode;
                dark = m == "dark" || (m == "auto" && SystemNightMode());
            }
            catch (Exception e) { Debug.LogWarning("[Theme] " + e.Message); }
            bool changed = !applied || classic != IsClassic || dark != IsDark;
            applied = true;
            IsClassic = classic; IsDark = dark;
            if (classic) { if (dark) ClassicDark(); else ClassicLight(); }
            else { if (dark) BedsideDark(); else BedsideLight(); }
            Hud = new Color(0.04f, 0.10f, 0.16f, 0.80f);       // dark glass over the camera
            HudButton = new Color(1f, 1f, 1f, 0.14f);
            Alert = Danger;
            Hairline = Border;
            if (changed) Changed?.Invoke();
        }

        /// <summary>Called when the app regains focus: picks up a changed system night mode.</summary>
        public static void OnFocus()
        {
            if (Mode == "auto") Apply();
        }

        /// <summary>Android night mode (Configuration.uiMode &amp; UI_MODE_NIGHT_MASK == UI_MODE_NIGHT_YES).</summary>
        public static bool SystemNightMode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var res = activity.Call<AndroidJavaObject>("getResources"))
                using (var cfg = res.Call<AndroidJavaObject>("getConfiguration"))
                {
                    int ui = cfg.Get<int>("uiMode");
                    return (ui & 0x30) == 0x20;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Theme] night mode: " + e.Message); return false; }
#else
            return false;
#endif
        }

        // ---------- palettes ----------
        static void BedsideLight()
        {
            Bg = Hex("EEF4F5"); Panel = Hex("FFFFFF"); Card = Hex("F5F9FA"); CardLight = Hex("E7EFF1"); Surface = Hex("FFFFFF");
            Border = Hex("D8E3E7"); Primary = Hex("0C8A80"); PrimaryDark = Hex("096E66"); Blue = Hex("2B78B8");
            Accent = Hex("E0851C"); AccentText = Hex("A85F0E"); Danger = Hex("D2453F"); Success = Hex("23A866");
            Info = Hex("2B78B8"); Purple = Hex("6D5BC4"); Orange = Hex("E0851C"); Text = Hex("13324A"); SubText = Hex("5B7285");
            Neutral = Hex("E3ECEF"); Navy = Hex("13324A");
            VitalGreen = Hex("3CCB84"); VitalRed = Hex("EE6A63"); VitalCyan = Hex("5FD4E8"); VitalYellow = Hex("F0A13C");
            Highlight = Hex("F6D365");
            SuccessBg = Hex("E2F4EA"); DangerBg = Hex("FBE8E7"); WarnBg = Hex("FCF0E0"); InfoBg = Hex("E5EFF7");
            Amber = Hex("E0851C"); MonitorBg = Hex("0C1922"); Green = Hex("23A866"); Ink = Hex("13324A");
        }

        static void BedsideDark()
        {
            Bg = Hex("0C1922"); Panel = Hex("13242F"); Card = Hex("1A303D"); CardLight = Hex("1A303D"); Surface = Hex("13242F");
            Border = Hex("24404F"); Primary = Hex("2DB5A9"); PrimaryDark = Hex("22948A"); Blue = Hex("5AA3D9");
            Accent = Hex("F0A13C"); AccentText = Hex("F0A13C"); Danger = Hex("EE6A63"); Success = Hex("3CCB84");
            Info = Hex("5AA3D9"); Purple = Hex("9A8AE6"); Orange = Hex("F0A13C"); Text = Hex("E2EDF1"); SubText = Hex("93A8B5");
            Neutral = Hex("1F3846"); Navy = Hex("2A4C5E");
            VitalGreen = Hex("3CCB84"); VitalRed = Hex("EE6A63"); VitalCyan = Hex("5FD4E8"); VitalYellow = Hex("F0A13C");
            Highlight = Hex("F6D365");
            SuccessBg = Hex("153A2B"); DangerBg = Hex("3A1E22"); WarnBg = Hex("3A2C17"); InfoBg = Hex("15304A");
            Amber = Hex("F0A13C"); MonitorBg = Hex("0C1922"); Green = Hex("3CCB84"); Ink = Hex("13324A");
        }

        /// <summary>The original light palette, unchanged.</summary>
        static void ClassicLight()
        {
            Bg = Hex("F2F6FA"); Panel = Hex("FFFFFF"); Card = Hex("F6F9FC"); CardLight = Hex("EAF2F7"); Surface = Hex("FFFFFF");
            Border = Hex("DCE7EF"); Primary = Hex("0EA5A0"); PrimaryDark = Hex("0B7F7B"); Blue = Hex("2F80ED");
            Accent = Hex("F5A524"); AccentText = Hex("B86E00"); Danger = Hex("E5484D"); Success = Hex("1FAA6B");
            Info = Hex("2F80ED"); Purple = Hex("7C5CE0"); Orange = Hex("F07C2E"); Text = Hex("0E2233"); SubText = Hex("5E7184");
            Neutral = Hex("E6EEF4"); Navy = Hex("12304D");
            VitalGreen = Hex("3BE37A"); VitalRed = Hex("FF6B5B"); VitalCyan = Hex("4AD8FF"); VitalYellow = Hex("FFD24A");
            Highlight = Hex("FFE14D");
            SuccessBg = Hex("E3F6EC"); DangerBg = Hex("FDE9EA"); WarnBg = Hex("FFF4DE"); InfoBg = Hex("E7F0FD");
            Amber = Hex("F5A524"); MonitorBg = Hex("0A1A26"); Green = Hex("1FAA6B"); Ink = Hex("0E2233");
        }

        /// <summary>Dark variant derived from the original palette (same hues, night surfaces).</summary>
        static void ClassicDark()
        {
            Bg = Hex("0F1A24"); Panel = Hex("16232F"); Card = Hex("1B2A37"); CardLight = Hex("213242"); Surface = Hex("182736");
            Border = Hex("2A3C4C"); Primary = Hex("2CC2BC"); PrimaryDark = Hex("1FA19C"); Blue = Hex("5B9DF2");
            Accent = Hex("F5B547"); AccentText = Hex("F5B547"); Danger = Hex("F06A6E"); Success = Hex("3CC98A");
            Info = Hex("5B9DF2"); Purple = Hex("9C84F0"); Orange = Hex("F59A5A"); Text = Hex("E6EEF5"); SubText = Hex("9AACBC");
            Neutral = Hex("26384A"); Navy = Hex("2E5579");
            VitalGreen = Hex("3BE37A"); VitalRed = Hex("FF6B5B"); VitalCyan = Hex("4AD8FF"); VitalYellow = Hex("FFD24A");
            Highlight = Hex("FFE14D");
            SuccessBg = Hex("173A2C"); DangerBg = Hex("3E1F24"); WarnBg = Hex("3D3220"); InfoBg = Hex("1B2E4A");
            Amber = Hex("F5B547"); MonitorBg = Hex("0A1A26"); Green = Hex("3CC98A"); Ink = Hex("0E2233");
        }

        /// <summary>Parses "RRGGBB", "#RRGGBB" or "RRGGBBAA".</summary>
        public static Color Hex(string h)
        {
            if (string.IsNullOrEmpty(h)) return Color.magenta;
            if (h[0] != '#') h = "#" + h;
            return ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
        }
        public static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        public static float Luma(Color c) => (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) * c.a + (1f - c.a) * (IsDark ? 0.1f : 0.9f);
        /// <summary>Readable text colour for a given background.</summary>
        public static Color On(Color bg) => Luma(bg) > 0.62f ? Ink : (IsDark ? Text : Color.white);
        /// <summary>Soft tint of a colour over the surface (white in light themes, the dark surface in dark themes).</summary>
        public static Color Tint(Color c, float k) => Color.Lerp(IsDark ? Surface : Color.white, c, k);
    }

    /// <summary>Builds uGUI elements from code so the whole app is data-driven and needs no prefabs.</summary>
    public static class UIKit
    {
        static Font font, fontBold, fontSemi;
        public static Font Font
        {
            get
            {
                if (font == null) font = AppFonts.Regular;      // IBM Plex Sans (AppFonts.cs)
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }
        public static Font FontBold
        {
            get
            {
                if (fontBold == null) fontBold = AppFonts.Bold;
                return fontBold != null ? fontBold : Font;
            }
        }
        public static Font FontSemi
        {
            get
            {
                if (fontSemi == null) fontSemi = AppFonts.SemiBold;
                return fontSemi != null ? fontSemi : Font;
            }
        }

        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        public static Sprite Icon(string name)
        {
            if (icons.TryGetValue(name, out var sp) && sp != null) return sp;
            var tex = Resources.Load<Texture2D>("Icons/" + name);
            sp = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            icons[name] = sp;
            return sp;
        }

        public static Image MakeIcon(Transform parent, string name, Color color, float size)
        {
            var rt = NewRect("Icon_" + name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Icon(name);
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            LE(img, size, size, -1, size, -1, size);
            return img;
        }

        /// <summary>Round tinted badge with an icon (used on tiles and headers).</summary>
        public static Image IconBadge(Transform parent, string icon, Color color, float size = 104)
        {
            var bg = MakeImage(parent, Theme.Tint(color, 0.16f), true, "Badge");
            bg.sprite = Circle; bg.type = Image.Type.Simple; bg.preserveAspect = true;
            bg.raycastTarget = false;
            LE(bg, size, size, -1, size, -1, size);
            var ic = MakeIcon(bg.transform, icon, color, size * 0.52f);
            var r = ic.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            return bg;
        }

        static Sprite circle, shadow;
        public static Sprite Circle { get { if (circle == null) circle = MakeRounded(128, 64); return circle; } }
        public static Sprite ShadowSprite
        {
            get
            {
                if (shadow != null) return shadow;
                int size = 128, r = 30, blur = 22;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float m = blur + r;
                        float cx = Mathf.Clamp(x + 0.5f, m, size - m), cy = Mathf.Clamp(y + 0.5f, m, size - m);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r;
                        float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / blur));
                        px[y * size + x] = new Color32(16, 42, 66, (byte)(a * 255));
                    }
                tex.SetPixels32(px); tex.Apply(false, true);
                int bdr = blur + r + 2;
                shadow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(bdr, bdr, bdr, bdr));
                return shadow;
            }
        }

        /// <summary>Adds a soft drop shadow behind an element that lives in a layout group.</summary>
        public static RectTransform WithShadow(RectTransform inner, float alpha = 0.10f, float spread = 22, float drop = 8)
        {
            if (Theme.IsDark) return inner;          // shadows only on the light theme
            var parent = inner.parent;
            int idx = inner.GetSiblingIndex();
            var wrap = NewRect("Shadowed", parent);
            wrap.SetSiblingIndex(idx);
            var v = wrap.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var sh = NewRect("Shadow", wrap).gameObject.AddComponent<Image>();
            sh.sprite = ShadowSprite; sh.type = Image.Type.Sliced; sh.color = new Color(1, 1, 1, alpha * 2.2f); sh.raycastTarget = false;
            var le = sh.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true;
            sh.rectTransform.anchorMin = Vector2.zero; sh.rectTransform.anchorMax = Vector2.one;
            sh.rectTransform.offsetMin = new Vector2(-spread, -spread - drop); sh.rectTransform.offsetMax = new Vector2(spread, spread - drop);
            inner.SetParent(wrap, false);
            var innerLe = inner.GetComponent<LayoutElement>();
            if (innerLe != null)
            {
                var wl = wrap.gameObject.AddComponent<LayoutElement>();
                wl.minHeight = innerLe.minHeight; wl.preferredHeight = innerLe.preferredHeight; wl.flexibleWidth = innerLe.flexibleWidth;
            }
            return inner;
        }

        static Sprite rounded;
        public static Sprite Rounded { get { if (rounded == null) rounded = MakeRounded(96, 30); return rounded; } }

        static Sprite MakeRounded(int size, int r)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        // ---------- structure ----------
        public static Canvas CreateCanvas(string name, int sortOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = 5;
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1080, 1920);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
            return c;
        }

        public static RectTransform SafeRoot(Canvas canvas)
        {
            var rt = NewRect("SafeArea", canvas.transform);
            Stretch(rt);
            rt.gameObject.AddComponent<SafeArea>();
            return rt;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        public static RectTransform Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        public static VerticalLayoutGroup VStack(RectTransform rt, float spacing, int pad, TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = rt.gameObject.GetComponent<VerticalLayoutGroup>();
            if (v == null) v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childAlignment = align;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HStack(RectTransform rt, float spacing, int pad = 0)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(pad, pad, pad, pad);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            return h;
        }

        public static LayoutElement LE(Component c, float minH = -1, float prefH = -1, float flexH = -1, float prefW = -1, float flexW = -1, float minW = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = minH; le.preferredHeight = prefH; le.flexibleHeight = flexH;
            le.preferredWidth = prefW; le.flexibleWidth = flexW; le.minWidth = minW;
            return le;
        }

        public static RectTransform Row(Transform parent, float height, float spacing = 16)
        {
            var rt = NewRect("Row", parent);
            HStack(rt, spacing);
            LE(rt, height, height);
            return rt;
        }

        public static RectTransform Spacer(Transform parent, float h)
        {
            var rt = NewRect("Spacer", parent);
            LE(rt, h, h);
            return rt;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                c.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(c);
            }
        }

        // ---------- widgets ----------
        public static Image MakeImage(Transform parent, Color color, bool rounded = true, string name = "Image")
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded)
            {
                img.sprite = Rounded;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                rt.gameObject.AddComponent<RoundFit>();
            }
            return img;
        }

        public static Text MakeText(Transform parent, string text, int size = 34, Color? color = null,
            FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.UpperLeft)
        {
            var rt = NewRect("Text", parent);
            var t = rt.gameObject.AddComponent<LText>();
            t.font = style == FontStyle.Bold || style == FontStyle.BoldAndItalic ? FontBold : Font;
            t.fontSize = size;
            t.color = color ?? Theme.Text;
            t.fontStyle = style == FontStyle.Bold ? FontStyle.Normal : style == FontStyle.BoldAndItalic ? FontStyle.Italic : style;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.lineSpacing = 1.08f;
            t.text = text;
            return t;
        }

        /// <summary>Card: rounded panel with vertical layout that grows with its content.</summary>
        public static RectTransform Card(Transform parent, Color? color = null, int pad = 36, float spacing = 18)
        {
            var c = color ?? Theme.Surface;
            var img = MakeImage(parent, c, true, "Card");
            img.raycastTarget = false;
            VStack(img.rectTransform, spacing, pad);
            if (c.a > 0.99f && Theme.Luma(c) > 0.9f) WithShadow(img.rectTransform);
            return img.rectTransform;
        }

        /// <summary>Fixed-height button (height &gt; 0) or auto-height button sized to its text (height &lt;= 0).</summary>
        public static Button MakeButton(Transform parent, string label, Color bg, Action onClick, int fontSize = 36,
            float height = 120, Color? textColor = null, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var img = MakeImage(parent, bg, true, "Button");
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white; cb.highlightedColor = Color.white; cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<PressFx>();

            var t = MakeText(img.transform, label, fontSize, textColor ?? Theme.On(bg), FontStyle.Bold, align);
            if (height > 0)
            {
                Stretch(t.rectTransform, 24, 6, 24, 6);
                LE(img, height, height);
            }
            else
            {
                var v = VStack(img.rectTransform, 0, 0);
                v.padding = new RectOffset(34, 34, 26, 26);
                LE(img, 104);
                t.font = Font;
                t.fontStyle = FontStyle.Normal;
                (t as LText)?.Refresh();
            }
            return b;
        }

        public static Text Label(this Button b) => b.GetComponentInChildren<Text>(true);
        public static void SetColor(this Button b, Color c)
        {
            ((Image)b.targetGraphic).color = c;
            var t = b.Label();
            if (t != null) t.color = Theme.On(c);
        }

        /// <summary>Menu tile: surface card, tinted icon badge, title, description, chevron.</summary>
        public static Button MakeTile(Transform parent, string title, string desc, Color accent, Action onClick, string icon = "info")
        {
            var img = MakeImage(parent, Theme.Surface, true, "Tile");
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var cb = b.colors; cb.pressedColor = Color.Lerp(Color.white, Theme.Primary, 0.10f); b.colors = cb;
            b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<PressFx>();
            var h = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(30, 30, 26, 26); h.spacing = 26;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            IconBadge(img.transform, icon, accent, 104);
            var col = NewRect("Text", img.transform);
            VStack(col, 4, 0);
            LE(col, -1, -1, -1, -1, 1);
            MakeText(col, title, 38, Theme.Text, FontStyle.Bold);
            MakeText(col, desc, 27, Theme.SubText);
            MakeIcon(img.transform, "chevron", Theme.Tint(Theme.SubText, 0.6f), 40);
            LE(img, 150);
            WithShadow(img.rectTransform, 0.08f, 20, 6);
            return b;
        }

        public static RectTransform Chip(Transform parent, string text, Color bg, int size = 26)
        {
            var img = MakeImage(parent, bg, true, "Chip");
            img.raycastTarget = false;
            var h = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(22, 22, 8, 8);
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var t = MakeText(img.transform, text, size, Theme.On(bg), FontStyle.Bold, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return img.rectTransform;
        }

        public static RectTransform MakeScroll(Transform parent, out ScrollRect sr, float spacing = 24, int pad = 32)
        {
            var root = NewRect("Scroll", parent);
            sr = root.gameObject.AddComponent<ScrollRect>();
            var viewport = NewRect("Viewport", root);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0, 0, 0, 0);
            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VStack(content, spacing, pad);
            var csf = content.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = viewport;
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40;
            sr.inertia = true;
            return content;
        }

        public static InputField MakeInput(Transform parent, string placeholder, InputField.ContentType type,
            float height = 110, int fontSize = 38)
        {
            var img = MakeImage(parent, Theme.CardLight, true, "Input");
            LE(img, height, height);
            // typed text: a plain Text (no translation or reshaping of what the user types)
            var trt = NewRect("Text", img.transform);
            var text = trt.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = fontSize;
            text.color = Theme.Text;
            text.alignment = TextAnchor.MiddleLeft;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            Stretch(text.rectTransform, 30, 6, 30, 6);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = MakeText(img.transform, placeholder, fontSize - 4, Theme.SubText, FontStyle.Normal, TextAnchor.MiddleLeft);
            Stretch(ph.rectTransform, 30, 6, 30, 6);
            var input = img.gameObject.AddComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = text;
            input.placeholder = ph;
            input.contentType = type;
            input.lineType = InputField.LineType.SingleLine;
            input.customCaretColor = true;
            input.caretColor = Theme.Text;
            var sel = Theme.Primary; sel.a = 0.35f;
            input.selectionColor = sel;
            InputArabicView.Attach(input);      // shaped Arabic while the box is not being edited
            return input;
        }

        /// <summary>
        /// Slider with a thin pill track and a round knob of a fixed size. The handle slide area is exactly
        /// one knob high, so the knob stays a circle even though Slider stretches the handle over the full
        /// height of that area. mirrorRTL: fills from the right while Arabic is on.
        /// </summary>
        public static Slider MakeSlider(Transform parent, float min, float max, float value, Action<float> onChange, float height = 96,
            bool mirrorRTL = false, float knob = 52f, float track = 12f)
        {
            var root = NewRect("Slider", parent);
            LE(root, height, height);
            var hit = root.gameObject.AddComponent<Image>();        // the whole row takes the touch, not only the thin track
            hit.color = new Color(0, 0, 0, 0);
            float hk = knob * 0.5f, ht = track * 0.5f;
            var bg = MakeImage(root, Theme.Neutral, true, "Background");
            bg.sprite = Circle; bg.raycastTarget = false;
            Anchor(bg.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -ht), new Vector2(0, ht));
            var fillArea = NewRect("Fill Area", root);
            Anchor(fillArea, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(hk, -ht), new Vector2(-hk, ht));
            var fill = MakeImage(fillArea, Theme.Primary, true, "Fill");
            fill.sprite = Circle; fill.raycastTarget = false;
            fill.rectTransform.anchorMin = new Vector2(0, 0);
            fill.rectTransform.anchorMax = new Vector2(0, 1);
            // reaches the end of the track on the start side and hides under the knob on the other
            fill.rectTransform.offsetMin = new Vector2(-hk, 0);
            fill.rectTransform.offsetMax = new Vector2(hk, 0);
            var handleArea = NewRect("Handle Slide Area", root);
            Anchor(handleArea, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(hk, -hk), new Vector2(-hk, hk));
            var handle = MakeImage(handleArea, Color.white, false, "Handle");
            handle.sprite = Circle; handle.type = Image.Type.Simple; handle.preserveAspect = true;
            handle.rectTransform.anchorMin = new Vector2(0, 0);
            handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.sizeDelta = new Vector2(knob, 0);
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = mirrorRTL && L10n.IsRTL ? Slider.Direction.RightToLeft : Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max; s.value = value;
            var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
            if (onChange != null) s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        // ---------- world-space text ----------
        const float WorldPPU = 2000f;

        public static Text WorldText(Transform parent, string text, Vector3 localPos, Vector2 worldSize, float letterHeight,
            Color color, bool billboard = false, Color? bg = null, Quaternion? rot = null, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("WorldText", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.localPosition = localPos;
            rt.localRotation = rot ?? Quaternion.identity;
            rt.sizeDelta = worldSize * WorldPPU;
            rt.localScale = Vector3.one / WorldPPU;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            if (bg.HasValue)
            {
                var b = MakeImage(rt, bg.Value, true, "Bg");
                Stretch(b.rectTransform);
                b.raycastTarget = false;
            }
            var t = MakeText(rt, text, Mathf.Max(8, Mathf.RoundToInt(letterHeight * WorldPPU)), color, FontStyle.Bold, align);
            Stretch(t.rectTransform, 16, 6, 16, 6);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.lineSpacing = 1f;
            if (bg.HasValue)
            {
                // a soft dark edge keeps white letters readable on the lighter label colours
                var sh = t.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
                sh.effectDistance = new Vector2(2f, -2f);
            }
            if (billboard)
            {
                go.AddComponent<Billboard>();
                go.AddComponent<WorldLabelScale>();      // floating labels: never smaller than a caption on screen
            }
            return t;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        // ---------- pointer helpers ----------
        static readonly List<RaycastResult> hits = new List<RaycastResult>();
        public static bool OverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var ped = new PointerEventData(es) { position = screenPos };
            hits.Clear();
            es.RaycastAll(ped, hits);
            return hits.Count > 0;
        }
    }

    /// <summary>
    /// Keeps the corners of a sliced rounded sprite round. uGUI shrinks the borders of a sliced sprite
    /// separately per axis when the rect is smaller than the corners, which turns a thin bar or a small
    /// tile into a stretched oval. This raises pixelsPerUnitMultiplier just enough for the corner radius
    /// to fit half of the shorter side (a true pill), and otherwise keeps the radius set from outside.
    /// </summary>
    [DisallowMultipleComponent]
    public class RoundFit : UIBehaviour
    {
        Image img;
        float baseMul = -1f, applied = -1f;

        protected override void OnEnable() { base.OnEnable(); Fit(); }
        protected override void OnRectTransformDimensionsChange() { base.OnRectTransformDimensionsChange(); Fit(); }

        public void Fit()
        {
            if (img == null) img = GetComponent<Image>();
            if (img == null || img.sprite == null || img.type != Image.Type.Sliced) return;
            float cur = img.pixelsPerUnitMultiplier;
            if (baseMul < 0f || Mathf.Abs(cur - applied) > 0.0001f) baseMul = cur;     // changed from outside: new base radius
            var b = img.sprite.border;
            float border = Mathf.Max(Mathf.Max(b.x, b.y), Mathf.Max(b.z, b.w));
            var r = ((RectTransform)transform).rect;
            float half = Mathf.Min(r.width, r.height) * 0.5f;
            float mul = baseMul;
            if (border > 0f && half > 0.5f)
            {
                float refPpu = img.canvas != null ? img.canvas.referencePixelsPerUnit : 100f;
                // corner size in UI units = border * refPpu / (spritePpu * multiplier)
                float need = border * refPpu / (Mathf.Max(0.01f, img.sprite.pixelsPerUnit) * half);
                if (need > mul) mul = need;
            }
            applied = mul;
            if (Mathf.Abs(cur - mul) > 0.0001f) img.pixelsPerUnitMultiplier = mul;
        }
    }

    /// <summary>
    /// Floating world label (UIKit.WorldText with billboard): grows when the camera is far away so its
    /// letters stay at least MinLetter (a fraction of the screen height) tall, up to MaxScale times the
    /// built size. It grows upwards from its bottom edge, away from the object it names (and from the
    /// patient under the name label). Close up it keeps its built size.
    /// </summary>
    public class WorldLabelScale : MonoBehaviour
    {
        public float MinLetter = 0.0125f;    // about 24 px on a 1920 px tall screen
        public float MaxScale = 2.6f;
        Vector3 baseScale, basePos;
        float factor = 1f;
        Text text;
        RectTransform rt;
        bool init;

        void LateUpdate()
        {
            if (!init)
            {
                baseScale = transform.localScale; basePos = transform.localPosition;
                text = GetComponentInChildren<Text>(true); rt = transform as RectTransform;
                init = true;
            }
            var cam = CamRef.Get();
            if (cam == null || text == null || baseScale.y <= 0f) return;
            float pxPerUnit;
            if (cam.orthographic) pxPerUnit = cam.pixelHeight / Mathf.Max(0.0001f, 2f * cam.orthographicSize);
            else
            {
                float d = Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward);
                if (d < 0.01f) return;
                pxPerUnit = cam.pixelHeight / (2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            }
            float unit = transform.lossyScale.y / factor;          // world size of one canvas unit at the built size
            float px = text.fontSize * unit * pxPerUnit;           // letter height on screen at the built size
            if (px <= 0.0001f) return;
            float k = Mathf.Clamp(MinLetter * cam.pixelHeight / px, 1f, MaxScale);
            if (Mathf.Abs(k - factor) >= 0.01f)
            {
                factor = k;
                transform.localScale = baseScale * k;
            }
            if (rt != null && transform.parent != null)
            {
                Vector3 lift = transform.up * (rt.rect.height * 0.5f * unit * (factor - 1f));
                transform.localPosition = basePos + transform.parent.InverseTransformVector(lift);
            }
        }
    }

    public class SafeArea : MonoBehaviour
    {
        RectTransform rt;
        Rect last;
        Vector2Int lastSize;

        void Awake() { rt = GetComponent<RectTransform>(); Apply(); }
        void Update()
        {
            if (Screen.safeArea != last || lastSize.x != Screen.width || lastSize.y != Screen.height) Apply();
        }
        void Apply()
        {
            last = Screen.safeArea;
            lastSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var min = last.position;
            var max = last.position + last.size;
            rt.anchorMin = new Vector2(min.x / Screen.width, min.y / Screen.height);
            rt.anchorMax = new Vector2(max.x / Screen.width, max.y / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    public static class CamRef
    {
        public static Camera Active;
        public static Camera Get() => Active != null && Active.isActiveAndEnabled ? Active : Camera.main;
    }

    public class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = CamRef.Get();
            if (cam == null) return;
            var dir = transform.position - cam.transform.position;
            if (dir.sqrMagnitude < 1e-8f) return;
            transform.rotation = Quaternion.LookRotation(dir, cam.transform.up);
        }
    }
}
#endif
