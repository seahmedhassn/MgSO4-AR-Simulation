#if MGSO4_READY
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Colour tokens of the menu pages, taken from DESIGN.md. Read them each time a page is built:
    /// they follow Theme.IsDark, and every page is rebuilt when the theme changes.
    /// </summary>
    public static class Pal
    {
        static Color H(string h) => Theme.Hex(h);
        static bool D => Theme.IsDark;

        public static Color Bg => D ? H("0C1922") : H("EEF4F5");          // saline
        public static Color Surface => D ? H("13242F") : H("FFFFFF");     // chart paper
        public static Color Raised => D ? H("1A303D") : H("FFFFFF");
        public static Color Ink => D ? H("E2EDF1") : H("13324A");
        public static Color Sub => D ? H("93A8B5") : H("5B7285");
        public static Color Teal => D ? H("2DB5A9") : H("0C8A80");
        public static Color Green => D ? H("3CCB84") : H("23A866");
        public static Color Amber => D ? H("F0A13C") : H("E0851C");
        public static Color Red => D ? H("EE6A63") : H("D2453F");
        public static Color Hairline => D ? H("24404F") : H("D8E3E7");
        public static Color Divider => D ? H("1F3846") : H("E6EEF1");
        public static Color Track => D ? H("0F1E28") : H("EEF4F5");       // segmented control track
        public static Color SwitchOff => D ? H("35505F") : H("C9D6DB");
        public static Color BoxOpen => D ? H("4A6676") : H("B9CBD2");
        public static Color OnAccent => D ? H("06141B") : Color.white;   // text on teal / green fills

        public static Color TealSoft => Color.Lerp(Surface, Teal, D ? 0.22f : 0.10f);
        public static Color AmberSoft => Color.Lerp(Surface, Amber, D ? 0.20f : 0.12f);
        public static Color RedSoft => Color.Lerp(Surface, Red, D ? 0.20f : 0.10f);
        public static Color GreenSoft => Color.Lerp(Surface, Green, D ? 0.20f : 0.12f);

        // The bedside monitor is dark in both themes.
        public static readonly Color MonitorBg = new Color32(0x0C, 0x19, 0x22, 0xFF);
        public static readonly Color MonitorText = new Color32(0xE2, 0xED, 0xF1, 0xFF);
        public static readonly Color MonitorSub = new Color32(0x93, 0xA8, 0xB5, 0xFF);
        public static readonly Color MonitorGrid = new Color32(0x16, 0x2A, 0x36, 0xFF);
        public static readonly Color MonitorGreen = new Color32(0x3C, 0xCB, 0x84, 0xFF);
        public static readonly Color MonitorAmber = new Color32(0xF0, 0xA1, 0x3C, 0xFF);
        public static readonly Color MonitorCyan = new Color32(0x5F, 0xD4, 0xE8, 0xFF);
    }

    /// <summary>Small layout helpers shared by the menu pages (radii, hairlines, right-to-left rows).</summary>
    public static class MenuUI
    {
        public const float RadiusCard = 24f, RadiusSmall = 16f;

        /// <summary>Inner padding of every Bedside sheet: labels, subtitles and controls start this far
        /// from the card edge (the right edge in Arabic), and group titles line up with them.</summary>
        public const int Inset = 32;

        /// <summary>Rounded rectangle with a given corner radius (UIKit.Rounded has a 30 px radius).</summary>
        public static Image Rounded(Transform parent, Color c, float radius, string name = "Panel")
        {
            var img = UIKit.MakeImage(parent, c, true, name);
            img.pixelsPerUnitMultiplier = 30f / Mathf.Max(1f, radius);
            return img;
        }

        /// <summary>Pill shape (fully rounded ends) at any size.</summary>
        public static Image Pill(Transform parent, Color c, string name = "Pill")
        {
            var img = UIKit.MakeImage(parent, c, false, name);
            img.sprite = UIKit.Circle; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;
            // round ends at any height (without it a short pill gets oval, stretched ends)
            if (img.GetComponent<RoundFit>() == null) img.gameObject.AddComponent<RoundFit>();
            return img;
        }

        /// <summary>Card surface: radius 24, hairline border, soft shadow on the light theme only.</summary>
        public static RectTransform Sheet(Transform parent, int padX = 0, int padY = 0, float spacing = 0)
        {
            var img = Rounded(parent, Pal.Surface, RadiusCard, "Sheet");
            img.raycastTarget = false;
            var v = UIKit.VStack(img.rectTransform, spacing, 0);
            v.padding = new RectOffset(padX, padX, padY, padY);
            var b = Widgets.Border(img.transform, Pal.Hairline);
            b.pixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
            if (!Theme.IsDark) UIKit.WithShadow(img.rectTransform, 0.05f, 18, 6);
            return img.rectTransform;
        }

        /// <summary>One-pixel-high divider line between rows of a sheet.</summary>
        public static Image Hair(Transform parent, float indent = 0)
        {
            var holder = UIKit.NewRect("Hairline", parent);
            UIKit.LE(holder, 2, 2);
            var img = UIKit.MakeImage(holder, Pal.Divider, false, "Line");
            // the indent is at the start of the line: on the right in Arabic
            UIKit.Stretch(img.rectTransform, L10n.IsRTL ? 0 : indent, 0, L10n.IsRTL ? indent : 0, 0);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Horizontal row that grows with its content, mirrored when Arabic is on.</summary>
        public static HorizontalLayoutGroup HRow(Transform parent, float spacing, int padL = 0, int padT = 0, int padR = 0, int padB = 0, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rt = UIKit.NewRect("Row", parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padL, padR, padT, padB);
            h.childAlignment = align;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            Mirror(h);
            return h;
        }

        /// <summary>Right to left in Arabic: reverses the children, packs them against the right edge and
        /// swaps the left and right padding (call once, after padding and alignment are set), so the start
        /// edge keeps the same inset in both languages.</summary>
        public static void Mirror(HorizontalLayoutGroup h)
        {
            if (h == null) return;
            h.reverseArrangement = L10n.IsRTL;
            if (!L10n.IsRTL) return;
            h.childAlignment = LText.MirrorAlign(h.childAlignment);
            if (h.padding.left != h.padding.right)
                h.padding = new RectOffset(h.padding.right, h.padding.left, h.padding.top, h.padding.bottom);
        }

        /// <summary>Vertical column that takes the remaining width of a row.</summary>
        public static RectTransform Column(Transform parent, float spacing = 4)
        {
            var c = UIKit.NewRect("Column", parent);
            UIKit.VStack(c, spacing, 0);
            UIKit.LE(c, -1, -1, -1, -1, 1);
            return c;
        }

        /// <summary>Plain tappable area (no visible background) with press feedback.</summary>
        public static Button Tappable(GameObject go, System.Action onClick)
        {
            var img = go.GetComponent<Image>();
            if (img == null) { img = go.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0); }
            img.raycastTarget = true;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            go.AddComponent<PressFx>();
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>Text button without a fill (like "Edit"), in teal.</summary>
        public static Button TextButton(Transform parent, string label, System.Action onClick, int size = 30, Color? color = null)
        {
            var rt = UIKit.NewRect("TextButton", parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 24, 0, 0); h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            UIKit.LE(rt, 96, 96);
            var t = UIKit.MakeText(rt, label, size, color ?? Pal.Teal, FontStyle.Bold, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return Tappable(rt.gameObject, onClick);
        }

        /// <summary>Full-width outlined button on a surface (secondary action).</summary>
        public static Button Outlined(Transform parent, string label, Color textColor, System.Action onClick, float height = 112)
        {
            var img = Rounded(parent, Pal.Surface, RadiusSmall, "Outlined");
            UIKit.LE(img, height, height);
            var bd = Widgets.Border(img.transform, Pal.Hairline);
            bd.pixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
            var t = UIKit.MakeText(img.transform, label, 30, textColor, FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(t.rectTransform, 24, 4, 24, 4);
            return Tappable(img.gameObject, onClick);
        }

        /// <summary>Filled primary button (teal) with radius 16.</summary>
        public static Button Primary(Transform parent, string label, System.Action onClick, float height = 112)
        {
            var img = Rounded(parent, Pal.Teal, RadiusSmall, "Primary");
            UIKit.LE(img, height, height);
            var t = UIKit.MakeText(img.transform, label, 32, Pal.OnAccent, FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(t.rectTransform, 24, 4, 24, 4);
            return Tappable(img.gameObject, onClick);
        }

        /// <summary>Section title above a grouped list (secondary colour, sentence case).</summary>
        public static Text GroupTitle(Transform parent, string title)
        {
            // indented like the rows of the sheet below it, so title, labels and controls share one edge
            var holder = UIKit.NewRect("GroupTitle", parent);
            var v = UIKit.VStack(holder, 0, 0, TextAnchor.LowerLeft);
            v.padding = new RectOffset(Inset, Inset, 0, 6);
            UIKit.LE(holder, 62, 62);
            var t = UIKit.MakeText(holder, title, 26, Pal.Sub, FontStyle.Bold);
            t.alignment = TextAnchor.LowerLeft;
            return t;
        }

        /// <summary>"Help" (question mark in a circle). Uses the "help" icon when the project has one.</summary>
        public static Image HelpGlyph(Transform parent, Color color, float size)
        {
            var sp = UIKit.Icon("help");
            if (sp != null) return UIKit.MakeIcon(parent, "help", color, size);
            var holder = UIKit.NewRect("HelpGlyph", parent);
            holder.sizeDelta = new Vector2(size, size);
            var ring = holder.gameObject.AddComponent<Image>();
            ring.sprite = Widgets.Ring; ring.color = color; ring.raycastTarget = false;
            var q = UIKit.MakeText(holder, "?", Mathf.RoundToInt(size * 0.62f), color, FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(q.rectTransform);
            q.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.LE(ring, size, size, -1, size, -1, size);
            return ring;
        }

        /// <summary>Settings gear. Uses the "settings" icon when the project has one, else draws a ring with eight teeth.</summary>
        public static Image GearGlyph(Transform parent, Color color, float size, Color? hole = null)
        {
            var sp = UIKit.Icon("settings");
            if (sp != null) return UIKit.MakeIcon(parent, "settings", color, size);
            var holder = UIKit.NewRect("GearGlyph", parent);
            holder.sizeDelta = new Vector2(size, size);
            var hit = holder.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = false;
            for (int i = 0; i < 4; i++)
            {
                var tooth = UIKit.MakeImage(holder, color, true, "Tooth");
                tooth.raycastTarget = false;
                tooth.pixelsPerUnitMultiplier = 30f / (size * 0.05f);
                var r = tooth.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(size * 0.2f, size * 0.98f);
                r.localRotation = Quaternion.Euler(0, 0, i * 45f);
            }
            var body = UIKit.MakeImage(holder, color, false, "Body");
            body.sprite = UIKit.Circle; body.raycastTarget = false;
            body.rectTransform.anchorMin = body.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            body.rectTransform.sizeDelta = new Vector2(size * 0.74f, size * 0.74f);
            var holeImg = UIKit.MakeImage(holder, hole ?? Pal.Surface, false, "Hole");
            holeImg.sprite = UIKit.Circle; holeImg.raycastTarget = false;
            holeImg.rectTransform.anchorMin = holeImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            holeImg.rectTransform.sizeDelta = new Vector2(size * 0.34f, size * 0.34f);
            UIKit.LE(hit, size, size, -1, size, -1, size);
            return hit;
        }
    }
}
#endif
