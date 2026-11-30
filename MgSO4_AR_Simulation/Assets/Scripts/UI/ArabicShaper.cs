#if MGSO4_READY
using System.Collections.Generic;
using System.Text;

namespace MgSO4AR
{
    /// <summary>
    /// Arabic support for legacy uGUI Text, which renders neither joined letters nor right-to-left order.
    /// Shape() replaces letters with their contextual presentation forms (U+FE70..U+FEFF, lam-alef
    /// ligatures U+FEF5..U+FEFC) in logical order. ToVisual() reorders one already-wrapped line for
    /// left-to-right rendering: Arabic runs are reversed, Latin and number runs (MgSO4, 4.5, mg/dL, 98%)
    /// keep their order, brackets in Arabic runs are mirrored and rich-text tags stay well formed.
    /// </summary>
    public static class ArabicShaper
    {
        // isolated form for U+0621..U+064A (0 = not shaped); joining type: 0 none, 1 right-joining, 2 dual
        static readonly int[] isoForm = new int[0x64B - 0x621];
        static readonly byte[] joinType = new byte[0x64B - 0x621];

        static ArabicShaper()
        {
            void Set(int ch, int iso, byte jt) { isoForm[ch - 0x621] = iso; joinType[ch - 0x621] = jt; }
            Set(0x621, 0xFE80, 0);
            Set(0x622, 0xFE81, 1); Set(0x623, 0xFE83, 1); Set(0x624, 0xFE85, 1); Set(0x625, 0xFE87, 1);
            Set(0x626, 0xFE89, 2); Set(0x627, 0xFE8D, 1); Set(0x628, 0xFE8F, 2); Set(0x629, 0xFE93, 1);
            Set(0x62A, 0xFE95, 2); Set(0x62B, 0xFE99, 2); Set(0x62C, 0xFE9D, 2); Set(0x62D, 0xFEA1, 2);
            Set(0x62E, 0xFEA5, 2); Set(0x62F, 0xFEA9, 1); Set(0x630, 0xFEAB, 1); Set(0x631, 0xFEAD, 1);
            Set(0x632, 0xFEAF, 1); Set(0x633, 0xFEB1, 2); Set(0x634, 0xFEB5, 2); Set(0x635, 0xFEB9, 2);
            Set(0x636, 0xFEBD, 2); Set(0x637, 0xFEC1, 2); Set(0x638, 0xFEC5, 2); Set(0x639, 0xFEC9, 2);
            Set(0x63A, 0xFECD, 2);
            Set(0x641, 0xFED1, 2); Set(0x642, 0xFED5, 2); Set(0x643, 0xFED9, 2); Set(0x644, 0xFEDD, 2);
            Set(0x645, 0xFEE1, 2); Set(0x646, 0xFEE5, 2); Set(0x647, 0xFEE9, 2); Set(0x648, 0xFEED, 1);
            Set(0x649, 0xFEEF, 1); Set(0x64A, 0xFEF1, 2);
        }

        const char Tatweel = '\u0640', Lam = '\u0644';

        public static bool IsArabicChar(char c) =>
            (c >= '\u0600' && c <= '\u06FF') || (c >= '\u0750' && c <= '\u077F') ||
            (c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF');

        public static bool ContainsArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var c in s) if (IsArabicChar(c) && c != '\uFEFF') return true;
            return false;
        }

        /// <summary>Harakat and other combining marks: they do not break or take part in joining.</summary>
        static bool IsTransparent(char c) =>
            (c >= '\u064B' && c <= '\u065F') || c == '\u0670' || (c >= '\u06D6' && c <= '\u06ED');

        /// <summary>0 = does not join, 1 = joins only to the previous letter, 2 = joins both sides.</summary>
        static int Join(char c)
        {
            if (c == Tatweel) return 2;
            if (c >= '\u0621' && c <= '\u064A') return joinType[c - 0x621];
            return 0;
        }

        static bool IsAlefForLigature(char c) => c == '\u0622' || c == '\u0623' || c == '\u0625' || c == '\u0627';

        static char LamAlef(char alef, bool final)
        {
            int b = alef == '\u0622' ? 0xFEF5 : alef == '\u0623' ? 0xFEF7 : alef == '\u0625' ? 0xFEF9 : 0xFEFB;
            return (char)(final ? b + 1 : b);
        }

        /// <summary>Contextual shaping in logical order. Text inside rich-text tags is left unchanged.</summary>
        public static string Shape(string s)
        {
            if (!ContainsArabic(s)) return s;
            int n = s.Length;
            var skip = new bool[n];                 // characters that are part of a rich-text tag
            for (int i = 0; i < n; i++)
                if (s[i] == '<') { int len = TagLength(s, i); for (int k = 0; k < len; k++) skip[i + k] = true; if (len > 0) i += len - 1; }

            var sb = new StringBuilder(n);
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (skip[i] || Join(c) == 0 || c == Tatweel) { sb.Append(c); continue; }
                if (c < '\u0621' || c > '\u064A' || isoForm[c - 0x621] == 0) { sb.Append(c); continue; }

                int prev = Neighbour(s, skip, i, -1), next = Neighbour(s, skip, i, +1);
                bool joinPrev = prev >= 0 && Join(s[prev]) == 2;

                if (c == Lam && next >= 0 && IsAlefForLigature(s[next]))
                {
                    sb.Append(LamAlef(s[next], joinPrev));
                    for (int k = i + 1; k < next; k++) sb.Append(s[k]);   // harakat between lam and alef
                    i = next;
                    continue;
                }

                bool joinNext = Join(c) == 2 && next >= 0 && Join(s[next]) > 0;
                int iso = isoForm[c - 0x621];
                int form;
                if (Join(c) == 1 || (Join(c) == 0)) form = joinPrev ? iso + 1 : iso;
                else if (joinPrev && joinNext) form = iso + 3;
                else if (joinPrev) form = iso + 1;
                else if (joinNext) form = iso + 2;
                else form = iso;
                if (c == '\u0621') form = iso;      // hamza never joins
                sb.Append((char)form);
            }
            return sb.ToString();
        }

        /// <summary>Index of the nearest joining-relevant character in direction dir, skipping harakat; -1 if none.</summary>
        static int Neighbour(string s, bool[] skip, int i, int dir)
        {
            for (int k = i + dir; k >= 0 && k < s.Length; k += dir)
            {
                if (skip[k]) return -1;            // a tag breaks the join
                if (IsTransparent(s[k])) continue;
                return Join(s[k]) > 0 ? k : -1;
            }
            return -1;
        }

        // ------------------------------------------------------------------ rich-text tags
        static readonly string[] TagNames = { "b", "i", "size", "color", "material", "quad" };

        /// <summary>Length of a uGUI rich-text tag starting at s[i] == '&lt;', or 0 when it is not a tag.</summary>
        public static int TagLength(string s, int i)
        {
            if (i >= s.Length || s[i] != '<') return 0;
            int close = s.IndexOf('>', i + 1);
            if (close < 0 || close - i > 64) return 0;
            int p = i + 1;
            if (p < close && s[p] == '/') p++;
            foreach (var name in TagNames)
            {
                if (close - p < name.Length || string.CompareOrdinal(s, p, name, 0, name.Length) != 0) continue;
                int q = p + name.Length;
                if (q == close || s[q] == '=' || s[q] == ' ') return close - i + 1;
            }
            return 0;
        }

        static string TagName(string tag)
        {
            int p = tag[1] == '/' ? 2 : 1;
            int e = p;
            while (e < tag.Length && char.IsLetter(tag[e])) e++;
            return tag.Substring(p, e - p);
        }

        /// <summary>The open rich-text tags carried from one line to the next (outermost first).</summary>
        public class TagState
        {
            public readonly List<string> Open = new List<string>();
        }

        // ------------------------------------------------------------------ visual reordering
        enum Dir : byte { R, L, N }

        static Dir Classify(char c)
        {
            if (c >= '0' && c <= '9') return Dir.L;
            if ((c >= '\u0660' && c <= '\u0669') || (c >= '\u06F0' && c <= '\u06F9')) return Dir.L;   // digits read left to right
            if (IsArabicChar(c)) return Dir.R;
            if (char.IsLetter(c)) return Dir.L;
            return Dir.N;
        }

        static bool IsDigit(char c) => (c >= '0' && c <= '9') || (c >= '\u0660' && c <= '\u0669') || (c >= '\u06F0' && c <= '\u06F9');

        static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')'; case ')': return '(';
                case '[': return ']'; case ']': return '[';
                case '{': return '}'; case '}': return '{';
                case '<': return '>'; case '>': return '<';
                case '\u00AB': return '\u00BB'; case '\u00BB': return '\u00AB';
                default: return c;
            }
        }

        struct Unit
        {
            public string Text;        // a single character, an LTR run, or a self-closing tag
            public List<string> Tags;  // open tags that apply to it
        }

        /// <summary>
        /// Reorders one line (logical order, already shaped) into left-to-right visual order with an
        /// RTL base direction. state carries open rich-text tags across lines; pass the same instance
        /// for every line of a text, starting with a new one.
        /// </summary>
        public static string ToVisual(string line, TagState state)
        {
            if (state == null) state = new TagState();
            if (string.IsNullOrEmpty(line)) return line;

            // 1) split into characters with their tag stacks
            var chars = new List<char>(line.Length);
            var stacks = new List<List<string>>(line.Length);
            var selfTags = new Dictionary<int, string>();   // index in chars -> <quad .../> placeholder
            var cur = new List<string>(state.Open);
            for (int i = 0; i < line.Length; i++)
            {
                int len = line[i] == '<' ? TagLength(line, i) : 0;
                if (len > 0)
                {
                    string tag = line.Substring(i, len);
                    string name = TagName(tag);
                    i += len - 1;
                    if (name == "quad") { selfTags[chars.Count] = tag; chars.Add('\uFFFC'); stacks.Add(cur); continue; }
                    if (tag[1] == '/')
                    {
                        int k = cur.Count - 1;
                        while (k >= 0 && TagName(cur[k]) != name) k--;
                        if (k >= 0) { cur = new List<string>(cur); cur.RemoveRange(k, cur.Count - k); }
                    }
                    else { cur = new List<string>(cur) { tag }; }
                    continue;
                }
                chars.Add(line[i]);
                stacks.Add(cur);
            }
            state.Open.Clear();
            state.Open.AddRange(cur);
            int n = chars.Count;
            if (n == 0) return "";

            // 2) resolve directions
            var dir = new Dir[n];
            for (int i = 0; i < n; i++) dir[i] = chars[i] == '\uFFFC' ? Dir.N : Classify(chars[i]);

            // number affixes: 98% 37\u00B0C +5 -2
            for (int i = 0; i < n; i++)
            {
                char c = chars[i];
                if ((c == '%' || c == '\u00B0' || c == '\u2030') && i > 0 && IsDigit(chars[i - 1])) dir[i] = Dir.L;
                else if ((c == '+' || c == '-' || c == '\u2212' || c == '\u00B1') && i + 1 < n && IsDigit(chars[i + 1])) dir[i] = Dir.L;
            }

            // bracket pairs whose content is only Latin/numbers stay with that content
            var open = new Stack<int>();
            for (int i = 0; i < n; i++)
            {
                char c = chars[i];
                if (c == '(' || c == '[' || c == '{') open.Push(i);
                else if ((c == ')' || c == ']' || c == '}') && open.Count > 0)
                {
                    int o = open.Pop();
                    bool hasL = false, hasR = false;
                    for (int k = o + 1; k < i; k++) { if (dir[k] == Dir.L) hasL = true; else if (dir[k] == Dir.R) hasR = true; }
                    if (hasL && !hasR) { dir[o] = Dir.L; dir[i] = Dir.L; }
                }
            }

            // neutrals between two left-to-right characters join them; all other neutrals follow the RTL base
            for (int i = 0; i < n; i++)
            {
                if (dir[i] != Dir.N) continue;
                int j = i;
                while (j < n && dir[j] == Dir.N) j++;
                bool l = i > 0 && dir[i - 1] == Dir.L && j < n && dir[j] == Dir.L;
                for (int k = i; k < j; k++) dir[k] = l ? Dir.L : Dir.R;
                i = j - 1;
            }

            // 3) segments in logical order: one RTL character each, or a whole LTR run (list of pieces)
            var segments = new List<List<Unit>>(n);
            for (int i = 0; i < n; i++)
            {
                if (dir[i] == Dir.L)
                {
                    // an LTR run may span tag changes: split it into tag-homogeneous pieces kept in order
                    int j = i;
                    while (j < n && dir[j] == Dir.L) j++;
                    var pieces = new List<Unit>();
                    int s0 = i;
                    for (int k = i + 1; k <= j; k++)
                        if (k == j || !ReferenceEquals(stacks[k], stacks[s0]))
                        {
                            pieces.Add(new Unit { Text = Slice(chars, selfTags, s0, k), Tags = stacks[s0] });
                            s0 = k;
                        }
                    segments.Add(pieces);
                    i = j - 1;
                }
                else
                {
                    string t = selfTags.TryGetValue(i, out var q) ? q : Mirror(chars[i]).ToString();
                    segments.Add(new List<Unit>(1) { new Unit { Text = t, Tags = stacks[i] } });
                }
            }

            // reverse the segments; LTR runs keep their internal order
            var visual = new List<Unit>(n);
            for (int i = segments.Count - 1; i >= 0; i--) visual.AddRange(segments[i]);

            // 4) emit with minimal tag transitions
            var sb = new StringBuilder(line.Length + 16);
            var active = new List<string>();
            foreach (var u in visual)
            {
                var want = u.Tags;
                int common = 0;
                while (common < active.Count && common < want.Count && active[common] == want[common]) common++;
                for (int k = active.Count - 1; k >= common; k--) sb.Append("</").Append(TagName(active[k])).Append('>');
                for (int k = common; k < want.Count; k++) sb.Append(want[k]);
                active = want;
                sb.Append(u.Text);
            }
            for (int k = active.Count - 1; k >= 0; k--) sb.Append("</").Append(TagName(active[k])).Append('>');
            return sb.ToString();
        }

        static string Slice(List<char> chars, Dictionary<int, string> selfTags, int from, int to)
        {
            var sb = new StringBuilder(to - from);
            for (int i = from; i < to; i++) sb.Append(selfTags.TryGetValue(i, out var q) ? q : chars[i].ToString());
            return sb.ToString();
        }
    }
}
#endif
