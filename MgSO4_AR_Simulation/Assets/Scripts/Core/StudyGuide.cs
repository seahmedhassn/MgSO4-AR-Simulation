#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MgSO4AR
{
    /// <summary>
    /// Study guide: an offline search over the app's own reviewed text. It never writes an answer:
    /// every result is a passage copied from the Learn topics (ClinicalContent.Cards), the scenario
    /// feedback (ScenarioStep.Rationale) or the How to use entries below, always with its source.
    /// When nothing matches well enough, Ask returns an empty list and the page says so.
    ///
    /// Cost: the index is built once, on the first question, for the current language (about 120
    /// passages), and rebuilt only when the language changes. A question is scored with BM25 over
    /// that index, which takes well under a millisecond. Arabic passages are the Arabic of the English
    /// source (L10n.T), so both languages search the same reviewed content.
    ///
    /// Page: MenuController.Guide.cs. Scenario hints: StepHints.cs. Arabic UI text: Localization/guide.json.
    /// </summary>
    public static class StudyGuide
    {
        public enum Kind { Learn, Scenario, HowTo }

        /// <summary>One searchable passage. Title and Source are English keys (translate when shown);
        /// Text is already in the language of the index.</summary>
        public class Passage
        {
            public Kind Kind;
            public string Title, Text, Source;
            public int Topic = -1;                 // Learn topic to open, -1 = none
            internal Dictionary<string, int> Tf;
            internal int Len;
        }

        /// <summary>Source line of the How to use entries (translated by ClinicalContent.SourceLine).</summary>
        public const string AppHelp = "This app: How to use";

        /// <summary>
        /// "How to use the app" entries: title and text. The first group repeats the How to use page
        /// (MenuController.Help.cs) word for word, so their Arabic comes from menu.json; keep them in
        /// step with that page. The rest describe what the app does; their Arabic is in guide.json.
        /// Do not put the researcher PIN here.
        /// </summary>
        public static readonly (string Title, string Text)[] HowTo =
        {
            ("Recommended order", "1. Learn\n2. Dose calculations\n3. Knowledge test\n4. AR Clinical simulation\n5. My results"),
            ("AR on a table or floor", "On phones with ARCore the simulation uses Surface mode. Move the phone slowly over a table or the floor until the ring appears, then tap to place the bed. Pinch with two fingers, or use + and -, to resize it. Tap Recenter to pick the bed up and place it again. Step back or walk around the bed to see the whole bedside."),
            ("Printed marker", "If Surface mode does not work on your phone, use the marker. Print it 18 cm wide (the file MgSO4_AR_Marker_A4.pdf in Documents/App Guide), or show it full screen on a second phone, tablet or laptop. Put it flat on a table and point this phone at it. Pinch to resize the bed and tap Recenter to place it again."),
            ("Phones without AR", "On phones without AR the simulation opens in 3D view. Drag with one finger to turn the ward and pinch to zoom. The steps and questions are the same."),
            ("Full screen in the AR view", "Tap the full screen button in the AR view to hide the panel and see more of the scene. Tap it again to bring the panel back."),
            ("In the simulation", "Read the panel and answer, then tap the highlighted objects in the scene: the knee for the reflex, the chest for breathing, the urine bag, the pump, the vials, the oxygen mask and the antidote."),
            ("Tips", "• Use the app in good light. AR needs to see the table or floor clearly.\n• Allow camera access when the phone asks. Without it the simulation opens in 3D view.\n• Sounds, haptics, language and appearance are in Settings."),

            ("Pages of the app", "Home lists the parts of the app: Learn, Dose calculations, Knowledge test, Study questionnaires, AR Clinical simulation and My results. Tap one to open it. To go back, tap the back arrow or use the phone's back button. You can also swipe the page back."),
            ("Settings", "Open Settings with the gear button at the top of the screen. There you choose the language (English or Arabic), the appearance (light, dark or auto), the text size, sounds and haptics, the simulation speed, the AR mode, labels on equipment, hints in the scenario, reduce motion and keep screen on. Reset settings puts them back to their defaults and does not delete your results."),
            ("Labels in the scene", "Labels show the names of the pump, the vials and the other equipment in the scene. Turn them on or off with the tag button at the top of the AR view, or with Show labels on equipment in Settings."),
            ("Moving through the scenario", "The scenario waits for you: tap Next step when you are ready. Replay step plays the step again. If you want more time to watch each step, choose Speed: Slow in Settings."),
            ("Toxicity explorer", "In the AR view, open the Toxicity explorer tab and move the serum magnesium slider to see which signs appear at each level."),
            ("Hints in the scenario", "In the AR scenario, Show a hint gives the principle behind the current step without the answer. Each hint you open is saved with your results. You can hide the hint button in Settings with Hints in the scenario. The knowledge test has no hints."),
            ("Knowledge test", "The pre-test and post-test count for the study: the questions come in a fixed order and you see your score only at the end. Practice shuffles the questions and shows the answer after each one."),
            ("My results", "My results shows your latest score in each test and in the AR simulation, the pass mark and the time you took. Results are saved on this phone."),
            ("Participant ID and group", "Tap Edit next to your name on Home to type your participant ID. The research team gives you your ID and tells you your group. Without an ID you practise as a guest."),
            ("Researcher tools", "Researcher tools at the bottom of My results are for the research team only and need a PIN. Students do not need them. If something asks you for a PIN, ask the research team."),
            ("Study guide", "The Study guide looks for your question in the app's lessons, scenario feedback and help, and shows the passages it finds with their source. If the app does not cover your question, it tells you to ask your instructor. It is off during the pre-test and post-test."),
        };

        public static string KindLabel(Kind k) =>
            k == Kind.Learn ? "From Learn" : k == Kind.Scenario ? "From the scenario feedback" : "From How to use";

        // ------------------------------------------------------------------ index
        class Index
        {
            public string Lang;
            public readonly List<Passage> P = new List<Passage>();
            public readonly Dictionary<string, int> Df = new Dictionary<string, int>();
            public float AvgLen = 1f;
        }

        static Index index;

        static Index Current()
        {
            string lang = L10n.Code;
            if (index == null || index.Lang != lang) index = Build(lang);
            return index;
        }

        static Index Build(string lang)
        {
            var ix = new Index { Lang = lang };
            var cards = ClinicalContent.Cards;
            for (int i = 0; i < cards.Length; i++)
            {
                // one passage per paragraph, so the result shows the part that answers the question
                foreach (var para in L10n.T(cards[i].Body).Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                    Add(ix, Kind.Learn, cards[i].Title, para.Trim(), cards[i].Source, i);
            }
            try
            {
                foreach (var s in ScenarioData.Build())
                    if (!string.IsNullOrEmpty(s.Rationale))
                        Add(ix, Kind.Scenario, s.Title, L10n.T(s.Rationale), s.Source, StepHints.TopicFor(s.Id));
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[StudyGuide] scenario: " + e.Message); }
            foreach (var h in HowTo) Add(ix, Kind.HowTo, h.Title, L10n.T(h.Text), AppHelp, -1);

            long total = 0;
            foreach (var p in ix.P)
            {
                total += p.Len;
                foreach (var t in p.Tf.Keys) ix.Df[t] = ix.Df.TryGetValue(t, out var n) ? n + 1 : 1;
            }
            ix.AvgLen = ix.P.Count > 0 ? Math.Max(1f, (float)total / ix.P.Count) : 1f;
            return ix;
        }

        static void Add(Index ix, Kind kind, string title, string text, string source, int topic)
        {
            if (string.IsNullOrEmpty(text)) return;
            var tokens = new List<string>();
            Tokenize(text, tokens);
            Tokenize(L10n.T(title), tokens);     // the title words count once more
            if (tokens.Count == 0) return;
            var tf = new Dictionary<string, int>();
            foreach (var t in tokens) tf[t] = tf.TryGetValue(t, out var n) ? n + 1 : 1;
            ix.P.Add(new Passage { Kind = kind, Title = title, Text = text, Source = source, Topic = topic, Tf = tf, Len = tokens.Count });
        }

        // ------------------------------------------------------------------ search
        const float K1 = 1.2f, B = 0.75f;
        /// <summary>Share of the question (weighted by how rare each word is) that a passage must contain.</summary>
        const float MinCoverage = 0.5f;
        /// <summary>Results scoring below this share of the best result are left out.</summary>
        const float MinRelative = 0.35f;
        /// <summary>How to use entries rank a little below clinical passages that match as well.</summary>
        const float HowToWeight = 0.7f;

        /// <summary>Up to max passages for the question, best first. Empty when the app's text does not
        /// cover it. howToOnly limits the search to the How to use entries (control group).</summary>
        public static List<Passage> Ask(string question, bool howToOnly, int max = 3)
        {
            var result = new List<Passage>();
            if (string.IsNullOrWhiteSpace(question)) return result;
            var q = new List<string>();
            Tokenize(question, q);
            var terms = new HashSet<string>(q);
            if (terms.Count == 0) return result;

            var ix = Current();
            int n = ix.P.Count;
            var idf = new Dictionary<string, float>();
            float idfSum = 0f;
            foreach (var t in terms)
            {
                ix.Df.TryGetValue(t, out var df);
                float w = (float)Math.Log(1.0 + (n - df + 0.5) / (df + 0.5));
                idf[t] = w; idfSum += w;
            }
            if (idfSum <= 0f) return result;

            var scored = new List<(Passage p, float s)>();
            foreach (var p in ix.P)
            {
                if (howToOnly && p.Kind != Kind.HowTo) continue;
                float score = 0f, covered = 0f;
                foreach (var t in terms)
                {
                    if (!p.Tf.TryGetValue(t, out var f)) continue;
                    covered += idf[t];
                    score += idf[t] * f * (K1 + 1f) / (f + K1 * (1f - B + B * p.Len / ix.AvgLen));
                }
                if (p.Kind == Kind.HowTo) score *= HowToWeight;
                if (score > 0f && covered / idfSum >= MinCoverage) scored.Add((p, score));
            }
            if (scored.Count == 0) return result;
            scored.Sort((a, b) => b.s.CompareTo(a.s));
            float top = scored[0].s;
            foreach (var x in scored)
            {
                if (result.Count >= max || x.s < top * MinRelative) break;
                result.Add(x.p);
            }
            return result;
        }

        // ------------------------------------------------------------------ text processing
        static readonly Regex Tags = new Regex(@"</?(b|i|color|size)(=[^>]*)?>", RegexOptions.IgnoreCase);

        /// <summary>Lower case, no rich-text tags, no Arabic diacritics or tatweel, one form of alef,
        /// yaa and taa marbuta, Western digits; everything that is not a letter or digit becomes a space.</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Tags.Replace(s, " ");
            var sb = new StringBuilder(s.Length);
            foreach (char c0 in s)
            {
                char c = c0;
                if ((c >= 'ً' && c <= 'ٟ') || c == 'ٰ' || c == 'ـ') continue;   // harakat, dagger alef, tatweel
                switch (c)
                {
                    case 'أ': case 'إ': case 'آ': case 'ٱ': c = 'ا'; break;   // أ إ آ ٱ -> ا
                    case 'ى': c = 'ي'; break;      // ى -> ي
                    case 'ة': c = 'ه'; break;      // ة -> ه
                    case 'ؤ': c = 'و'; break;      // ؤ -> و
                    case 'ئ': c = 'ي'; break;      // ئ -> ي
                }
                if (c >= '٠' && c <= '٩') c = (char)('0' + (c - '٠'));
                else if (c >= '۰' && c <= '۹') c = (char)('0' + (c - '۰'));
                sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
            }
            return sb.ToString();
        }

        /// <summary>Adds the search terms of a text: normalized words without stop words, lightly stemmed
        /// and mapped to one concept word through the synonym list.</summary>
        public static void Tokenize(string text, List<string> into)
        {
            foreach (var w in Normalize(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Stop.Contains(w)) continue;
                if (w.Length < 2 && !char.IsDigit(w[0])) continue;
                if (Syn.TryGetValue(w, out var c)) { into.Add(c); continue; }
                string st = Stem(w);
                if (Stop.Contains(st)) continue;
                into.Add(Syn.TryGetValue(st, out c) ? c : st);
            }
        }

        static bool IsArabic(char c) => c >= '؀' && c <= 'ۿ';

        static readonly string[] ArPrefixes = { "وال", "بال", "كال", "فال", "لل", "ال" };
        static readonly string[] ArSuffixes = { "ات", "ون", "ين", "ها" };

        static string Stem(string w)
        {
            if (IsArabic(w[0]))
            {
                foreach (var p in ArPrefixes)
                    if (w.StartsWith(p, StringComparison.Ordinal) && w.Length - p.Length >= 3) { w = w.Substring(p.Length); break; }
                foreach (var s in ArSuffixes)
                    if (w.EndsWith(s, StringComparison.Ordinal) && w.Length - s.Length >= 3) { w = w.Substring(0, w.Length - s.Length); break; }
                return w;
            }
            if (w.Length > 4 && w.EndsWith("ies", StringComparison.Ordinal)) return w.Substring(0, w.Length - 3) + "y";
            if (w.Length > 4 && (w.EndsWith("xes", StringComparison.Ordinal) || w.EndsWith("ches", StringComparison.Ordinal) || w.EndsWith("shes", StringComparison.Ordinal)))
                return w.Substring(0, w.Length - 2);
            if (w.Length > 3 && w.EndsWith("s", StringComparison.Ordinal) && !w.EndsWith("ss", StringComparison.Ordinal) && !w.EndsWith("us", StringComparison.Ordinal))
                return w.Substring(0, w.Length - 1);
            return w;
        }

        // normalized forms (see Normalize): ة is written ه, أ/إ/آ are written ا, ى is written ي
        static readonly HashSet<string> Stop = new HashSet<string>(StringComparer.Ordinal)
        {
            // English
            "a", "an", "the", "is", "are", "was", "were", "be", "been", "being", "am", "of", "to", "in", "on", "at", "for",
            "by", "with", "and", "or", "do", "does", "did", "done", "doing", "i", "you", "we", "she", "he", "her", "his", "my",
            "your", "me", "it", "its", "this", "that", "these", "those", "there", "here", "if", "then", "than", "so", "as",
            "about", "into", "from", "what", "when", "where", "which", "who", "whom", "why", "how", "can", "could", "should",
            "would", "will", "shall", "may", "might", "must", "use", "using", "used", "tell", "explain", "please", "much",
            "many", "some", "any", "all", "also", "just", "very", "more", "most", "other", "get", "app", "want", "know",
            "need", "mean", "means", "thing", "way", "have", "has", "had", "not", "no", "yes", "make", "change",
            "set", "after", "before", "again", "during", "while", "until", "happen", "happens", "should", "ok",
            // Arabic
            "من", "في", "على", "الى", "عن", "ما", "ماذا", "هل", "كيف", "متي", "اين", "لماذا", "هو", "هي", "هذا", "هذه",
            "ذلك", "تلك", "التي", "الذي", "الذين", "ان", "او", "و", "ثم", "لا", "لم", "لن", "قد", "كل", "بعض", "مع", "عند",
            "بين", "اذا", "كان", "كانت", "يكون", "تكون", "انا", "نحن", "انت", "انتي", "لي", "لك", "به", "بها", "له", "لها",
            "هناك", "هنا", "يجب", "ايضا", "استخدم", "استخدام", "استخدمي", "اريد", "اعرف", "يعني", "التطبيق", "تطبيق",
            "افعل", "افعلي", "اعمل", "اعملي", "اغير", "اغيري", "تغيير", "اضبط", "بعد", "قبل", "اثناء", "مره", "اخري", "ب", "ل", "ف", "ك", "ام", "اي", "غير", "عليه", "عليها", "فيه", "فيها", "منها",
        };

        /// <summary>Words that mean the same thing in a question, mapped to one concept word.
        /// Keys are normalized (and, for Arabic, without the "ال" prefix).</summary>
        static readonly Dictionary<string, string> Syn = BuildSyn(new[]
        {
            "mg: magnesium mgso4 mag sulfate sulphate ماغنسيوم مغنيسيوم مغنسيوم ماغنيسيوم كبريتات",
            "toxic: toxicity toxic overdose poisoning سميه سمي تسمم",
            "reflex: reflex reflexe patellar knee tendon منعكس رضفه ركبه",
            "antidote: antidote calcium gluconate ترياق جلوكونات كالسيوم",
            "breath: rr respiratory respiration breathing breath breathe apnoea apnea تنفس تنفسي تنفسيه",
            "urine: urine urinary output oliguria بول بولي بوليه اخراج",
            "loading: loading load bolus تحميل",
            "maintenance: maintenance maintain صيانه",
            "dose: dose dosage dosing regimen جرعه جرع",
            "seizure: seizure convulsion convulsing fit تشنج نوبه اختلاج",
            "eclampsia: eclampsia eclamptic ارتعاج",
            "absent: absent loss lost missing gone غياب غاب غابت غائب غائبه فقدان اختفاء",
            "least: minimum least lowest min ادني اقل",
            "prepare: prepare preparing preparation mix dilute dilution تحضير حضر احضر تحضر احضري تحضري تخفيف",
            "pump: pump infusion drip مضخه تسريب",
            "fullscreen: fullscreen screen ملء شاشه",
            "label: label tag ملصق اسماء",
            "hint: hint clue تلميح",
            "settings: settings setting اعدادات اعداد",
            "language: language arabic english لغه عربيه عربي انجليزيه انجليزي",
            "marker: marker علامه",
            "result: result score نتائج نتيجه درجه",
            "bp: bp hypertension antihypertensive ضغط",
            "pin: pin password رمز",
        });

        static Dictionary<string, string> BuildSyn(string[] lines)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var line in lines)
            {
                int colon = line.IndexOf(':');
                string concept = line.Substring(0, colon);
                foreach (var w in line.Substring(colon + 1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    d[Normalize(w).Trim()] = concept;
            }
            return d;
        }
    }
}
#endif
