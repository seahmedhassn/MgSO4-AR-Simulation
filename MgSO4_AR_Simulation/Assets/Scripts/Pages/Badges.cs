#if MGSO4_READY
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// "New" and "Beta" badges, shared by every page and both designs (Bedside and Classic).
    /// Change the look of all badges here.
    /// </summary>
    public static class Badges
    {
        static bool Classic => AppSettings.ClassicDesign;
        static Color NewColor => Classic ? Theme.Primary : Pal.Teal;
        static Color BetaColor => Classic ? Theme.AccentText : Pal.Amber;

        static string Word(bool beta) => L10n.T(beta ? "Beta" : "New");

        /// <summary>Inline tag for a line of rich text, e.g. a row title.</summary>
        public static string Tag(bool beta) =>
            $"<size=20><color={Theme.Html(beta ? BetaColor : NewColor)}><b>{Word(beta)}</b></color></size>";

        /// <summary>Bold title followed by its badge, as one rich-text string.</summary>
        public static string Title(string title, bool beta) =>
            "<b>" + L10n.T(title) + "</b>  " + Tag(beta);

        /// <summary>Small pill in the top corner of a Classic home tile.</summary>
        public static void OnTile(Button tile, bool beta)
        {
            var pill = UIKit.MakeImage(tile.transform, beta ? Theme.Accent : Theme.Primary, true, "Badge");
            pill.raycastTarget = false;
            var rt = pill.rectTransform;
            float x = L10n.IsRTL ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(x, 1f);
            rt.pivot = new Vector2(x, 1f);
            rt.sizeDelta = new Vector2(120, 46);
            rt.anchoredPosition = new Vector2(L10n.IsRTL ? -18 : 18, -18);
            var t = UIKit.MakeText(pill.transform, beta ? "Beta" : "New", 22, Theme.On(pill.color), FontStyle.Bold, TextAnchor.MiddleCenter);
            UIKit.Stretch(t.rectTransform, 4, 0, 4, 0);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
    }
}
#endif
