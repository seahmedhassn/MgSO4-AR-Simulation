#if MGSO4_READY
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// The app's typefaces, in one place: IBM Plex Sans for English and IBM Plex Sans Arabic for Arabic
    /// (both SIL Open Font License, files in Assets/Resources/Fonts). To change a typeface, replace the
    /// files there or the names below. Text labels get them through UIKit (Latin) and LText (Arabic).
    /// </summary>
    public static class AppFonts
    {
        const string Latin = "Fonts/IBMPlexSans-", Arabic = "Fonts/IBMPlexSansArabic-";

        static Font regular, semi, bold, arRegular, arSemi, arBold;

        public static Font Regular => Load(ref regular, Latin + "Regular");
        public static Font SemiBold => Load(ref semi, Latin + "SemiBold");
        public static Font Bold => Load(ref bold, Latin + "Bold");

        public static Font ArabicRegular => Load(ref arRegular, Arabic + "Regular");
        public static Font ArabicSemiBold => Load(ref arSemi, Arabic + "SemiBold");
        public static Font ArabicBold => Load(ref arBold, Arabic + "Bold");

        /// <summary>True when the bundled Arabic font is in the build.</summary>
        public static bool HasArabic => ArabicRegular != null;

        /// <summary>The Arabic face with the same weight as a Latin face (null when not bundled).</summary>
        public static Font ArabicFor(Font latin)
        {
            if (!HasArabic) return null;
            if (latin != null && latin == Bold) return ArabicBold ?? ArabicRegular;
            if (latin != null && latin == SemiBold) return ArabicSemiBold ?? ArabicRegular;
            return ArabicRegular;
        }

        public static bool IsArabicFace(Font f) =>
            f != null && (f == arRegular || f == arSemi || f == arBold);

        static Font Load(ref Font slot, string path)
        {
            if (slot == null) slot = Resources.Load<Font>(path);
            return slot;
        }
    }
}
#endif
