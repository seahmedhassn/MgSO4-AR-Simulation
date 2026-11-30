#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MgSO4AR
{
    // ---------------------------------------------------------------------------------------------
    // Study questionnaires (Tool II L-SES, Tool III CRS) and the pilot feedback form.
    // The wording lives in Assets/Resources/Study/instruments.json so the research team can change it
    // without touching code. Field names below must match the JSON keys (Unity JsonUtility).
    // ---------------------------------------------------------------------------------------------

    [Serializable]
    public class InstrumentSubscale
    {
        public string id, en, ar;
    }

    [Serializable]
    public class InstrumentItem
    {
        public int n;
        public string subscale, en, ar, published, source;
        public bool verified;
    }

    [Serializable]
    public class Instrument
    {
        public string id, activity, short_en, title_en, title_ar, instructions_en, instructions_ar;
        public string citation, adaptation, arabic_status;
        public int scale_min = 1, scale_max = 5;
        public bool has_pre_post = true, pilot_only;
        public string[] anchors_en, anchors_ar;
        public InstrumentSubscale[] subscales;
        public InstrumentItem[] items;

        public string Title => L10n.IsArabic && !string.IsNullOrEmpty(title_ar) ? title_ar : title_en;
        public string Instructions => L10n.IsArabic && !string.IsNullOrEmpty(instructions_ar) ? instructions_ar : instructions_en;
        public int ItemCount => items?.Length ?? 0;
        public int MaxTotal => ItemCount * scale_max;
        public int MinTotal => ItemCount * scale_min;
        public int Unverified => items?.Count(i => !i.verified) ?? 0;

        public string Anchor(int value)
        {
            int k = value - scale_min;
            var a = L10n.IsArabic && anchors_ar != null && anchors_ar.Length > k ? anchors_ar : anchors_en;
            return a != null && k >= 0 && k < a.Length ? a[k] : value.ToString(CultureInfo.InvariantCulture);
        }

        public static string ItemText(InstrumentItem it) => L10n.IsArabic && !string.IsNullOrEmpty(it.ar) ? it.ar : it.en;

        /// <summary>Session activity name: "Self-efficacy Pre", "Clinical reasoning Post", or "Pilot feedback".</summary>
        public string ActivityFor(string timing) => has_pre_post ? activity + " " + timing : activity;
    }

    [Serializable]
    public class InstrumentFile
    {
        public string version;
        public Instrument[] instruments;
    }

    public static class StudyInstruments
    {
        public const string SelfEfficacy = "lses", Reasoning = "crs", PilotForm = "pilot";
        public const string Pre = "Pre", Post = "Post";
        static InstrumentFile file;
        static string loadError;

        public static string Version { get { Load(); return file?.version ?? ""; } }
        public static string LoadError { get { Load(); return loadError; } }

        static void Load()
        {
            if (file != null || loadError != null) return;
            try
            {
                var ta = Resources.Load<TextAsset>("Study/instruments");
                if (ta == null) { loadError = "Resources/Study/instruments.json is missing"; return; }
                file = JsonUtility.FromJson<InstrumentFile>(ta.text);
                if (file == null || file.instruments == null) { loadError = "instruments.json has no instruments"; file = null; }
            }
            catch (Exception e) { loadError = "instruments.json: " + e.Message; file = null; }
            if (loadError != null) Debug.LogWarning("[MgSO4] " + loadError);
        }

        public static Instrument Get(string id)
        {
            Load();
            return file?.instruments?.FirstOrDefault(i => i != null && i.id == id && i.ItemCount > 0);
        }

        /// <summary>
        /// Details text for the sessions file: "i1=4;i2=5;...;cognitive=15;...;unverified=0;form=2026-11-30".
        /// Subscale totals are added for every subscale the instrument lists.
        /// </summary>
        public static string Details(Instrument ins, int[] answers, out int total)
        {
            var ci = CultureInfo.InvariantCulture;
            var parts = new List<string>();
            total = 0;
            var subs = new Dictionary<string, int>();
            for (int k = 0; k < ins.items.Length; k++)
            {
                var it = ins.items[k];
                int v = k < answers.Length ? answers[k] : 0;
                parts.Add("i" + it.n.ToString(ci) + "=" + (v > 0 ? v.ToString(ci) : ""));
                if (v <= 0) continue;
                total += v;
                if (!string.IsNullOrEmpty(it.subscale))
                {
                    subs.TryGetValue(it.subscale, out var s);
                    subs[it.subscale] = s + v;
                }
            }
            if (ins.subscales != null)
                foreach (var s in ins.subscales)
                    parts.Add(s.id + "=" + (subs.TryGetValue(s.id, out var t) ? t : 0).ToString(ci));
            parts.Add("unverified=" + ins.Unverified.ToString(ci));
            parts.Add("form=" + (file?.version ?? ""));
            return string.Join(";", parts);
        }

        /// <summary>Reads "key=value" from a details string (null when absent).</summary>
        public static string DetailValue(string details, string key)
        {
            if (string.IsNullOrEmpty(details)) return null;
            foreach (var p in details.Split(';'))
            {
                int eq = p.IndexOf('=');
                if (eq > 0 && p.Substring(0, eq).Trim() == key) return p.Substring(eq + 1).Trim();
            }
            return null;
        }
    }

    /// <summary>
    /// One row per participant for SPSS (MgSO4AR_spss_wide.csv) and a plain-text codebook.
    /// Pre and post values come from the FIRST saved attempt of each test, so a repeated test does not
    /// replace the baseline. Empty cell = missing (SPSS reads it as system-missing).
    /// </summary>
    public static class SpssExport
    {
        static readonly string[] Columns =
        {
            "participant_id", "group", "study_phase",
            "know_pre_pct", "know_post_pct",
            "lses_pre_total", "lses_pre_cog", "lses_pre_aff", "lses_pre_psy",
            "lses_post_total", "lses_post_cog", "lses_post_aff", "lses_post_psy",
            "crs_pre_total", "crs_post_total",
            "ar_best_pct", "ar_sessions", "total_time_min", "n_sessions",
            "first_session", "last_session",
        };

        public static int GroupCode(string g)
        {
            switch ((g ?? "").TrimStart('\'').Trim())
            {
                case "AR Intervention": return 1;
                case "Control": return 2;
                case "Training": return 3;
                default: return 9;
            }
        }

        public static int PhaseCode(string p)
        {
            switch ((p ?? "").Trim())
            {
                case Participant.PhasePilot: return 1;
                case Participant.PhaseMain: return 2;
                default: return 9;
            }
        }

        /// <summary>Writes both files; returns the number of participant rows. Throws on an I/O error.</summary>
        public static int Write()
        {
            var ci = CultureInfo.InvariantCulture;
            var all = ResultsStore.LoadSessions();
            var people = all.Where(r => !string.IsNullOrEmpty(r.ParticipantId)).GroupBy(r => r.ParticipantId).ToList();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Columns));
            foreach (var p in people)
            {
                var rows = p.ToList();          // file order = time order
                var last = rows[rows.Count - 1];
                string lastPhase = rows.LastOrDefault(r => !string.IsNullOrEmpty(r.StudyPhase))?.StudyPhase;
                SessionRecord First(string activity) => rows.FirstOrDefault(r => r.Activity == activity);
                string Pct(SessionRecord r) => r == null || r.MaxScore <= 0 ? "" : r.Percent.ToString("0.#", ci);
                string Tot(SessionRecord r) => r == null ? "" : r.Score.ToString("0", ci);
                string Sub(SessionRecord r, string key) => r == null ? "" : Num(StudyInstruments.DetailValue(r.Details, key));
                var sePre = First("Self-efficacy Pre"); var sePost = First("Self-efficacy Post");
                var ar = rows.Where(r => r.Activity == "AR Scenario" && r.MaxScore > 0).ToList();
                var cells = new List<string>
                {
                    ResultsStore.EscTyped(p.Key),
                    GroupCode(last.Group).ToString(ci),
                    PhaseCode(lastPhase).ToString(ci),
                    Pct(First("Knowledge Pre-test")), Pct(First("Knowledge Post-test")),
                    Tot(sePre), Sub(sePre, "cognitive"), Sub(sePre, "affective"), Sub(sePre, "psychomotor"),
                    Tot(sePost), Sub(sePost, "cognitive"), Sub(sePost, "affective"), Sub(sePost, "psychomotor"),
                    Tot(First("Clinical reasoning Pre")), Tot(First("Clinical reasoning Post")),
                    ar.Count > 0 ? ar.Max(r => r.Percent).ToString("0.#", ci) : "",
                    ar.Count.ToString(ci),
                    (rows.Sum(r => r.DurationSec) / 60f).ToString("0.0", ci),
                    rows.Count.ToString(ci),
                    ResultsStore.Esc(rows[0].Timestamp), ResultsStore.Esc(last.Timestamp),
                };
                sb.AppendLine(string.Join(",", cells));
            }
            File.WriteAllText(ResultsStore.SpssCsv, sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(ResultsStore.CodebookTxt, Codebook(people.Count), new UTF8Encoding(false));
            return people.Count;
        }

        static string Num(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v.ToString("0.##", CultureInfo.InvariantCulture) : "";
        }

        static string Codebook(int n)
        {
            var ci = CultureInfo.InvariantCulture;
            var lses = StudyInstruments.Get(StudyInstruments.SelfEfficacy);
            var crs = StudyInstruments.Get(StudyInstruments.Reasoning);
            string lsesUnv = lses != null ? lses.Unverified.ToString(ci) : "?";
            string crsUnv = crs != null ? crs.Unverified.ToString(ci) : "?";
            var sb = new StringBuilder();
            sb.AppendLine("MgSO4 AR Sim: codebook for MgSO4AR_spss_wide.csv");
            sb.AppendLine("Written " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", ci) + ", " + n.ToString(ci) + " participants, questionnaire file version " + StudyInstruments.Version + ".");
            sb.AppendLine();
            sb.AppendLine("File format: UTF-8 CSV, comma separated, first row = variable names, decimal point '.' (invariant culture).");
            sb.AppendLine("Open in SPSS 27 with File > Import Data > CSV Data. An empty cell is a missing value (system-missing).");
            sb.AppendLine("One row per participant_id. Sessions saved without an ID (guest practice) are left out.");
            sb.AppendLine("Pre and post values are taken from the FIRST saved attempt of each test, so a repeated test does not replace the first score.");
            sb.AppendLine("A participant ID that starts with = + - or @ is written with a leading apostrophe so Excel does not run it as a formula.");
            sb.AppendLine();
            sb.AppendLine("Variable          Type     Description and coding");
            sb.AppendLine("participant_id    string   Participant or student ID typed in the app (Participant page).");
            sb.AppendLine("group             numeric  Study group of the latest session: 1 = AR Intervention, 2 = Control, 3 = Training (practice, not study data), 9 = other or unknown.");
            sb.AppendLine("study_phase       numeric  1 = Pilot, 2 = Main study, 9 = not recorded (rows saved before the app recorded the phase). Pilot students are not part of the main study: filter on study_phase = 2 for the main analysis.");
            sb.AppendLine("know_pre_pct      numeric  Tool I knowledge questionnaire, pre-test, percent correct (0-100). Activity 'Knowledge Pre-test'.");
            sb.AppendLine("know_post_pct     numeric  Tool I knowledge questionnaire, post-test, percent correct (0-100). Activity 'Knowledge Post-test'.");
            sb.AppendLine("lses_pre_total    numeric  Tool II Learning Self-Efficacy Scale (L-SES), pre, total of 12 items, range 12-60. Activity 'Self-efficacy Pre'.");
            sb.AppendLine("lses_pre_cog      numeric  L-SES pre, cognitive subscale (items 1-4), range 4-20.");
            sb.AppendLine("lses_pre_aff      numeric  L-SES pre, affective subscale (items 5-8), range 4-20.");
            sb.AppendLine("lses_pre_psy      numeric  L-SES pre, psychomotor subscale (items 9-12), range 4-20.");
            sb.AppendLine("lses_post_total   numeric  L-SES post, total, range 12-60. Activity 'Self-efficacy Post'.");
            sb.AppendLine("lses_post_cog     numeric  L-SES post, cognitive subscale, range 4-20.");
            sb.AppendLine("lses_post_aff     numeric  L-SES post, affective subscale, range 4-20.");
            sb.AppendLine("lses_post_psy     numeric  L-SES post, psychomotor subscale, range 4-20.");
            sb.AppendLine("crs_pre_total     numeric  Tool III Clinical Reasoning Scale (CRS), pre, total of 16 items, range 16-80. Activity 'Clinical reasoning Pre'.");
            sb.AppendLine("crs_post_total    numeric  CRS post, total, range 16-80. Activity 'Clinical reasoning Post'.");
            sb.AppendLine("ar_best_pct       numeric  Best AR clinical scenario score, percent (0-100). Empty when the AR scenario was not done (expected for the control group).");
            sb.AppendLine("ar_sessions       numeric  Number of saved AR scenario sessions.");
            sb.AppendLine("total_time_min    numeric  Sum of the measured duration of all saved sessions of this participant, minutes.");
            sb.AppendLine("n_sessions        numeric  Number of saved sessions of this participant (all activities).");
            sb.AppendLine("first_session     string   Date and time of the first saved session (yyyy-MM-dd HH:mm:ss, phone clock).");
            sb.AppendLine("last_session      string   Date and time of the last saved session.");
            sb.AppendLine();
            sb.AppendLine("Likert items (L-SES and CRS): 1 = strongly disagree, 2 = disagree, 3 = neutral, 4 = agree, 5 = strongly agree.");
            sb.AppendLine("Single item answers are in MgSO4AR_sessions.csv, column details: i1=4;i2=5;... plus subscale totals,");
            sb.AppendLine("'unverified' (items whose wording the research team has not confirmed yet) and 'form' (questionnaire file version).");
            sb.AppendLine("Items in the current questionnaire file still marked unverified: L-SES " + lsesUnv + ", CRS " + crsUnv + ".");
            sb.AppendLine("Do not use totals collected while unverified > 0 for the main analysis.");
            sb.AppendLine();
            sb.AppendLine("AR scenario sessions (activity 'AR Scenario'): details also holds hints_on (1 = the hint button was shown),");
            sb.AppendLine("hints (number of steps whose Study guide hint was opened) and hint_steps (their step ids, separated by |).");
            sb.AppendLine("Rows saved before version 2.0.0 have no hint values. In MgSO4AR_scenario_steps.csv a title that ends in");
            sb.AppendLine("';hint=1' marks a step whose hint was opened before it was answered.");
            sb.AppendLine();
            sb.AppendLine("Pilot feedback (activity 'Pilot feedback', pilot students only) stays in MgSO4AR_sessions.csv: item answers i1..i7,");
            sb.AppendLine("perceived_min (minutes the student thinks all activities took), measured_span_min (minutes from the first to the last");
            sb.AppendLine("saved activity before the feedback), first_saved, last_saved and an optional comment.");
            sb.AppendLine();
            sb.AppendLine("Suggested tests (proposal): paired t-test pre vs post within each group; independent t-test AR Intervention vs Control; p <= 0.05.");
            sb.AppendLine("Older rows written before study_phase was recorded are kept in MgSO4AR_sessions_v1.csv and MgSO4AR_scenario_steps_v1.csv and are included here with study_phase = 9.");
            return sb.ToString();
        }
    }
}
#endif
