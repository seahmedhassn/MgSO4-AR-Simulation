#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MgSO4AR
{
    /// <summary>
    /// My progress, data side: the saved attempts of the current participant and the parts of the
    /// details column that the analysis reads. The rules that turn them into feedback are in
    /// ProgressAnalysis.cs.
    ///
    /// Details formats (English, ";"-separated, old rows without a field still load):
    ///  knowledge test: "answers=ABCB-...; Basics 3/3; Dose 2/3; ..." (one letter per question in
    ///                  ClinicalContent.Quiz order, "-" = not answered)
    ///  dose practice:  "items=0:1,3:2,5:0,..." (question type : 1 = right on the first try,
    ///                  2 = right on the second try, 0 = not solved), saved from version 2.0.0 on
    ///  AR scenario:    "Noticing 30/40; Interpreting 20/30; ..." plus one row per step in the steps file
    /// </summary>
    public static class ProgressHistory
    {
        public const string PreTest = "Knowledge Pre-test", PostTest = "Knowledge Post-test", Practice = "Knowledge Practice",
            Dose = "Dose Practice", Scenario = "AR Scenario";

        /// <summary>Activities shown on My progress, with their English labels (translation keys), in page order.</summary>
        public static readonly (string Label, string Activity)[] Activities =
        {
            ("Pre-test", PreTest), ("Post-test", PostTest), ("Practice quiz", Practice),
            ("Dose practice", Dose), ("AR simulation", Scenario),
        };

        public static string LabelOf(string activity)
        {
            foreach (var a in Activities) if (a.Activity == activity) return a.Label;
            return activity ?? "";
        }

        public static bool IsQuiz(string activity) => activity == PreTest || activity == PostTest || activity == Practice;

        /// <summary>Only this participant's rows; a guest (no ID) sees only rows saved without an ID. Oldest first.</summary>
        public static List<SessionRecord> Mine()
        {
            string id = Participant.Id ?? "";
            return ResultsStore.LoadSessions().Where(r => (r.ParticipantId ?? "") == id).ToList();
        }

        public static List<SessionRecord> Attempts(List<SessionRecord> mine, string activity) =>
            mine.Where(r => r.Activity == activity).ToList();

        /// <summary>Same saved row (records are read again on every page build, so compare the values).</summary>
        public static bool Same(SessionRecord a, SessionRecord b) =>
            a != null && b != null && a.SessionId == b.SessionId && a.Timestamp == b.Timestamp && a.Activity == b.Activity;

        /// <summary>The attempt of the same activity saved just before r (null for the first one).</summary>
        public static SessionRecord Previous(List<SessionRecord> mine, SessionRecord r)
        {
            SessionRecord prev = null;
            foreach (var x in mine)
            {
                if (x.Activity != r.Activity) continue;
                if (Same(x, r)) return prev;
                prev = x;
            }
            return null;
        }

        public static SessionRecord Latest(List<SessionRecord> mine, string activity) =>
            mine.LastOrDefault(r => r.Activity == activity);

        public static DateTime? When(SessionRecord r)
        {
            if (r != null && DateTime.TryParseExact(r.Timestamp, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return t;
            return null;
        }

        /// <summary>"2026-11-28 14:05:31" becomes "28/11/2026 14:05" (Western digits in every language).</summary>
        public static string WhenText(SessionRecord r)
        {
            var t = When(r);
            return t.HasValue ? t.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : r?.Timestamp ?? "";
        }

        // ------------------------------------------------------------------ details
        static IEnumerable<string> Fields(string details) =>
            (details ?? "").Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);

        /// <summary>Value of a "key=value" field, or null.</summary>
        public static string Field(string details, string key)
        {
            foreach (var p in Fields(details))
                if (p.StartsWith(key + "=", StringComparison.Ordinal)) return p.Substring(key.Length + 1).Trim();
            return null;
        }

        /// <summary>Knowledge test: the chosen option per question (-1 = none), or null when not saved.</summary>
        public static int[] QuizAnswers(string details)
        {
            var s = Field(details, "answers");
            if (string.IsNullOrEmpty(s)) return null;
            var a = new int[s.Length];
            for (int i = 0; i < s.Length; i++) a[i] = s[i] >= 'A' && s[i] <= 'Z' ? s[i] - 'A' : -1;
            return a;
        }

        /// <summary>Dose practice: (question type, result) per question, or null for rows saved before 2.0.0.</summary>
        public static List<(int Type, int Result)> DoseItems(string details)
        {
            var s = Field(details, "items");
            if (string.IsNullOrEmpty(s)) return null;
            var list = new List<(int, int)>();
            foreach (var p in s.Split(','))
            {
                var kv = p.Split(':');
                if (kv.Length != 2) continue;
                if (!int.TryParse(kv[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t)) continue;
                if (!int.TryParse(kv[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var res)) continue;   // "-" = not reached
                list.Add((t, res));
            }
            return list.Count > 0 ? list : null;
        }

        /// <summary>"Name 3/4" fields (scenario phases, quiz topics) in saved order.</summary>
        public static List<(string Name, float Score, float Max)> Scores(string details)
        {
            var list = new List<(string, float, float)>();
            var ci = CultureInfo.InvariantCulture;
            foreach (var p in Fields(details))
            {
                if (p.Contains("=")) continue;
                int sp = p.LastIndexOf(' ');
                if (sp <= 0) continue;
                var frac = p.Substring(sp + 1).Split('/');
                if (frac.Length != 2) continue;
                if (!float.TryParse(frac[0], NumberStyles.Float, ci, out var s) || !float.TryParse(frac[1], NumberStyles.Float, ci, out var m)) continue;
                list.Add((p.Substring(0, sp).Trim(), s, m));
            }
            return list;
        }
    }
}
#endif
