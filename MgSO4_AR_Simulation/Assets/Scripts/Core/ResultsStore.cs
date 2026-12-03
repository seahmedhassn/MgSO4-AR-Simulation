#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]   // EditMode tests (Assets/Tests/Editor)

namespace MgSO4AR
{
    /// <summary>Participant identity used to tag research data (stored on the device).</summary>
    public static class Participant
    {
        public static string Id
        {
            get => PlayerPrefs.GetString("participant_id", "");
            set { PlayerPrefs.SetString("participant_id", value ?? ""); PlayerPrefs.Save(); }
        }
        public static string Group
        {
            get => PlayerPrefs.GetString("participant_group", "Training");
            set { PlayerPrefs.SetString("participant_group", value ?? "Training"); PlayerPrefs.Save(); }
        }
        public static string Display => string.IsNullOrEmpty(Id) ? L10n.T("Guest, no ID set") : Id;

        /// <summary>Study phase set by the researcher: "Pilot" or "Main study" (pilot students are not in the main study).</summary>
        public const string PhasePilot = "Pilot", PhaseMain = "Main study";
        public static string Phase
        {
            get => PlayerPrefs.GetString("study_phase", PhaseMain);
            set { PlayerPrefs.SetString("study_phase", value == PhasePilot ? PhasePilot : PhaseMain); PlayerPrefs.Save(); }
        }
        public static bool IsPilot => Phase == PhasePilot;

        /// <summary>Control group: traditional teaching only, so the AR simulation, lessons and practice are locked.</summary>
        public static bool IsControl => Group == "Control";
    }

    public class SessionRecord
    {
        public string Timestamp, SessionId, ParticipantId, Group, StudyPhase, Activity, Mode, Details;
        public float Score, MaxScore, DurationSec;
        public float Percent => MaxScore > 0 ? 100f * Score / MaxScore : 0f;
    }

    public class StepRecord
    {
        public string StepId, Phase, Title;
        public float Points, MaxPoints, Seconds;
        public int Attempts;
        public bool FirstTryCorrect;
        /// <summary>The Study guide hint was opened for this step (saved as ";hint=1" after the title).</summary>
        public bool Hint;
    }

    /// <summary>
    /// Appends results to CSV files in Application.persistentDataPath
    /// (Android: /Android/data/&lt;package&gt;/files/), ready for SPSS import.
    /// </summary>
    public static class ResultsStore
    {
        /// <summary>EditMode tests point this at a temporary folder; null = Application.persistentDataPath.</summary>
        internal static string FolderOverride;
        public static string Folder => FolderOverride ?? Application.persistentDataPath;
        public static string SessionsCsv => Path.Combine(Folder, "MgSO4AR_sessions.csv");
        public static string StepsCsv => Path.Combine(Folder, "MgSO4AR_scenario_steps.csv");

        // version 2 added study_phase after group. Files written with the version 1 header are renamed to
        // *_v1.csv the first time a new row is saved (never deleted) and are still read by LoadSessions.
        const string SessionHeader = "timestamp,session_id,participant_id,group,study_phase,activity,mode,score,max_score,percent,duration_sec,details";
        const string StepHeader = "timestamp,session_id,participant_id,group,study_phase,step_id,phase,title,points,max_points,attempts,first_try_correct,seconds";
        public static string SpssCsv => Path.Combine(Folder, "MgSO4AR_spss_wide.csv");
        public static string CodebookTxt => Path.Combine(Folder, "MgSO4AR_codebook.txt");

        // invariant culture: an ar-SA phone would otherwise write Hijri dates and break sorting and SPSS import
        public static string NewSessionId() => DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
            UnityEngine.Random.Range(1000, 9999).ToString(CultureInfo.InvariantCulture);

        public static void Save(SessionRecord r, List<StepRecord> steps = null)
        {
            try
            {
                r.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                r.ParticipantId = Participant.Id;
                r.Group = Participant.Group;
                r.StudyPhase = Participant.Phase;
                if (string.IsNullOrEmpty(r.SessionId)) r.SessionId = NewSessionId();
                var ci = CultureInfo.InvariantCulture;
                AppendLine(SessionsCsv, SessionHeader, string.Join(",",
                    Esc(r.Timestamp), Esc(r.SessionId), EscTyped(r.ParticipantId), EscTyped(r.Group), Esc(r.StudyPhase), Esc(r.Activity), Esc(r.Mode),
                    r.Score.ToString("0.##", ci), r.MaxScore.ToString("0.##", ci), r.Percent.ToString("0.#", ci),
                    r.DurationSec.ToString("0", ci), Esc(r.Details)));
                if (steps != null)
                    foreach (var s in steps)
                        AppendLine(StepsCsv, StepHeader, string.Join(",",
                            Esc(r.Timestamp), Esc(r.SessionId), EscTyped(r.ParticipantId), EscTyped(r.Group), Esc(r.StudyPhase), Esc(s.StepId), Esc(s.Phase), Esc(s.Hint ? s.Title + ";hint=1" : s.Title),
                            s.Points.ToString("0.##", ci), s.MaxPoints.ToString("0.##", ci), s.Attempts.ToString(ci),
                            s.FirstTryCorrect ? "1" : "0", s.Seconds.ToString("0", ci)));
                var task = StudyProgress.TaskFor(r.Activity);
                if (task != null) StudyProgress.MarkDone(task);
                StudyProgress.CheckQuestionnaires();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MgSO4] could not save results: " + e.Message);
            }
        }

        /// <summary>Removes the apostrophe that the formula-injection guard adds when saving.</summary>
        static string Unguard(string v) =>
            v.Length > 1 && v[0] == '\'' && "=+-@\t\r".IndexOf(v[1]) >= 0 ? v.Substring(1) : v;

        static void AppendLine(string path, string header, string line)
        {
            MoveOldVersion(path, header);
            bool exists = File.Exists(path) && new FileInfo(path).Length > 0;
            using (var w = new StreamWriter(path, true, new UTF8Encoding(false)))
            {
                if (!exists) w.WriteLine(header);
                w.WriteLine(line);
            }
        }

        /// <summary>The same file name with "_v1" before ".csv" (version 1 header, before study_phase was added).</summary>
        static string V1Path(string path) => Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_v1.csv");

        /// <summary>A file whose header is not the current one is renamed to *_v1.csv (or *_v1-2.csv, ...) so its rows stay intact.</summary>
        static void MoveOldVersion(string path, string header)
        {
            if (!File.Exists(path)) return;
            string first;
            using (var rd = new StreamReader(path, Encoding.UTF8)) first = rd.ReadLine() ?? "";
            if (first.TrimStart('\uFEFF').Trim() == header) return;
            string target = V1Path(path);
            string stem = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_v1");
            for (int n = 2; File.Exists(target); n++) target = stem + "-" + n.ToString(CultureInfo.InvariantCulture) + ".csv";
            File.Move(path, target);
            Debug.Log("[MgSO4] kept the old results file as " + target);
        }

        /// <summary>The current file and any renamed version 1 files, oldest first.</summary>
        static List<string> SessionFiles()
        {
            var files = new List<string>();
            try
            {
                string stem = Path.GetFileNameWithoutExtension(SessionsCsv) + "_v1";
                var old = new List<string>();
                foreach (var f in Directory.GetFiles(Folder, stem + "*.csv"))
                    if (f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) old.Add(f);
                old.Sort((x, y) => File.GetLastWriteTimeUtc(x).CompareTo(File.GetLastWriteTimeUtc(y)));
                files.AddRange(old);
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            if (File.Exists(SessionsCsv)) files.Add(SessionsCsv);
            return files;
        }

        /// <summary>
        /// For text the user typed (participant ID, group): it must not run as a formula when the CSV is
        /// opened in Excel (CSV injection), so a cell that starts like a formula gets a leading apostrophe.
        /// App-written values such as Mode "-" or numbers never go through this.
        /// </summary>
        public static string EscTyped(string s)
        {
            s = s ?? "";
            if (s.Length > 0 && "=+-@\t\r".IndexOf(s[0]) >= 0) s = "'" + s;
            return Esc(s);
        }

        public static string Esc(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public static List<SessionRecord> LoadSessions()
        {
            var list = new List<SessionRecord>();
            foreach (var file in SessionFiles())
            {
                try { ReadSessions(file, list); }
                catch (Exception e) { Debug.LogWarning(e.Message); }
            }
            return list;
        }

        /// <summary>Reads one sessions file by its header names, so version 1 files (no study_phase) still load.</summary>
        static void ReadSessions(string file, List<SessionRecord> list)
        {
            var lines = File.ReadAllLines(file);
            if (lines.Length == 0) return;
            var head = ParseCsvLine(lines[0].TrimStart('\uFEFF'));
            var col = new Dictionary<string, int>();
            for (int i = 0; i < head.Count; i++) col[head[i].Trim()] = i;
            if (!col.ContainsKey("activity") || !col.ContainsKey("details")) return;
            int need = col["details"] + 1;
            var ci = CultureInfo.InvariantCulture;
            for (int i = 1; i < lines.Length; i++)
            {
                var f = ParseCsvLine(lines[i]);
                if (f.Count < need) continue;
                string Get(string name) => col.TryGetValue(name, out var k) && k < f.Count ? f[k] : "";
                var r = new SessionRecord
                {
                    Timestamp = Get("timestamp"), SessionId = Get("session_id"), ParticipantId = Unguard(Get("participant_id")), Group = Unguard(Get("group")),
                    StudyPhase = Get("study_phase"), Activity = Get("activity"), Mode = Get("mode"), Details = Get("details")
                };
                float.TryParse(Get("score"), NumberStyles.Float, ci, out r.Score);
                float.TryParse(Get("max_score"), NumberStyles.Float, ci, out r.MaxScore);
                float.TryParse(Get("duration_sec"), NumberStyles.Float, ci, out r.DurationSec);
                list.Add(r);
            }
        }

        /// <summary>
        /// Saved scenario steps of every session (current and version 1 step files), by session_id.
        /// Read by column name like LoadSessions. Used by My progress (ProgressAnalysis).
        /// </summary>
        public static Dictionary<string, List<StepRecord>> LoadSteps()
        {
            var map = new Dictionary<string, List<StepRecord>>();
            var files = new List<string>();
            try
            {
                string stem = Path.GetFileNameWithoutExtension(StepsCsv) + "_v1";
                foreach (var f in Directory.GetFiles(Folder, stem + "*.csv"))
                    if (f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) files.Add(f);
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            if (File.Exists(StepsCsv)) files.Add(StepsCsv);
            var ci = CultureInfo.InvariantCulture;
            foreach (var file in files)
            {
                try
                {
                    var lines = File.ReadAllLines(file);
                    if (lines.Length == 0) continue;
                    var head = ParseCsvLine(lines[0].TrimStart('﻿'));
                    var col = new Dictionary<string, int>();
                    for (int i = 0; i < head.Count; i++) col[head[i].Trim()] = i;
                    if (!col.ContainsKey("session_id") || !col.ContainsKey("step_id")) continue;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        var f = ParseCsvLine(lines[i]);
                        string Get(string name) => col.TryGetValue(name, out var k) && k < f.Count ? f[k] : "";
                        string sid = Get("session_id");
                        if (sid.Length == 0) continue;
                        var s = new StepRecord { StepId = Get("step_id"), Phase = Get("phase"), Title = Get("title"), FirstTryCorrect = Get("first_try_correct") == "1" };
                        float.TryParse(Get("points"), NumberStyles.Float, ci, out s.Points);
                        float.TryParse(Get("max_points"), NumberStyles.Float, ci, out s.MaxPoints);
                        float.TryParse(Get("seconds"), NumberStyles.Float, ci, out s.Seconds);
                        int.TryParse(Get("attempts"), NumberStyles.Integer, ci, out s.Attempts);
                        if (!map.TryGetValue(sid, out var list)) map[sid] = list = new List<StepRecord>();
                        list.Add(s);
                    }
                }
                catch (Exception e) { Debug.LogWarning(e.Message); }
            }
            return map;
        }

        public static void ClearAll()
        {
            try
            {
                // research data is never destroyed by a tap: the files are renamed to <name>.bak-<time>
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                foreach (var f in SessionFiles()) Backup(f, stamp);
                Backup(StepsCsv, stamp);
                string stepStem = Path.GetFileNameWithoutExtension(StepsCsv) + "_v1";
                foreach (var f in Directory.GetFiles(Folder, stepStem + "*.csv")) Backup(f, stamp);
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            StudyProgress.ClearAll();
        }

        static void Backup(string path, string stamp)
        {
            if (!File.Exists(path)) return;
            string target = path + ".bak-" + stamp;
            for (int n = 2; File.Exists(target); n++) target = path + ".bak-" + stamp + "-" + n.ToString(CultureInfo.InvariantCulture);
            File.Move(path, target);
        }

        public static List<string> ParseCsvLine(string line)
        {
            var res = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else q = false;
                    }
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { res.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(c);
            }
            res.Add(sb.ToString());
            return res;
        }
    }

    /// <summary>
    /// Study checklist on Home: when each task was first completed, per participant ID, and which
    /// Learn topics were opened. Stored in PlayerPrefs on this phone.
    /// </summary>
    public static class StudyProgress
    {
        public const string Learn = "learn", Dose = "dose", PreTest = "pretest", Quiz = "quiz",
            Practice = "practice", AR = "ar", Results = "results",
            SelfEffPre = "lses_pre", SelfEffPost = "lses_post", ReasonPre = "crs_pre", ReasonPost = "crs_post",
            Questionnaires = "questionnaires", Pilot = "pilot";
        const string Registry = "progress_keys";

        static string Who => string.IsNullOrEmpty(Participant.Id) ? "guest" : Participant.Id;
        static string DoneKey(string task) => "done_" + task + "_" + Who;
        static string ReadKey => "learn_read_" + Who;

        /// <summary>Checklist task completed by a saved session of this activity (null = none).</summary>
        public static string TaskFor(string activity)
        {
            switch (activity)
            {
                case "AR Scenario": return AR;
                case "Dose Practice": return Dose;
                case "Knowledge Pre-test": return PreTest;
                case "Knowledge Post-test": return Quiz;
                case "Knowledge Practice": return Practice;
                case "Self-efficacy Pre": return SelfEffPre;
                case "Self-efficacy Post": return SelfEffPost;
                case "Clinical reasoning Pre": return ReasonPre;
                case "Clinical reasoning Post": return ReasonPost;
                case "Pilot feedback": return Pilot;
                default: return null;
            }
        }

        /// <summary>Records the first completion time of a task (later completions keep the first time).</summary>
        public static void MarkDone(string task)
        {
            if (DoneAt(task).HasValue) return;
            Remember(DoneKey(task));
            PlayerPrefs.SetString(DoneKey(task), DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        public static DateTime? DoneAt(string task)
        {
            var s = PlayerPrefs.GetString(DoneKey(task), "");
            if (s.Length == 0) return null;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)) return t;
            return null;
        }

        public static bool IsDone(string task) => DoneAt(task).HasValue;

        /// <summary>The questionnaires checklist step is done once all four forms (L-SES and CRS, pre and post) are saved.</summary>
        public static void CheckQuestionnaires()
        {
            if (IsDone(SelfEffPre) && IsDone(SelfEffPost) && IsDone(ReasonPre) && IsDone(ReasonPost)) MarkDone(Questionnaires);
        }

        /// <summary>"14:05" for today, otherwise "28/11 14:05" (Western digits).</summary>
        public static string TimeLabel(DateTime t)
        {
            var ci = CultureInfo.InvariantCulture;
            return t.Date == DateTime.Now.Date ? t.ToString("HH:mm", ci) : t.ToString("dd/MM HH:mm", ci);
        }

        static HashSet<int> ReadSet()
        {
            var set = new HashSet<int>();
            foreach (var p in PlayerPrefs.GetString(ReadKey, "").Split(','))
                if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) set.Add(i);
            return set;
        }

        public static int ReadCount(int total)
        {
            int n = 0;
            foreach (var i in ReadSet()) if (i >= 0 && i < total) n++;
            return n;
        }

        /// <summary>Marks a Learn topic as opened; all topics opened completes the Learn task.</summary>
        public static void MarkRead(int index, int total)
        {
            var set = ReadSet();
            if (set.Add(index))
            {
                Remember(ReadKey);
                var parts = new List<string>();
                foreach (var i in set) parts.Add(i.ToString(CultureInfo.InvariantCulture));
                PlayerPrefs.SetString(ReadKey, string.Join(",", parts));
                PlayerPrefs.Save();
            }
            if (ReadCount(total) >= total) MarkDone(Learn);
        }

        static void Remember(string key)
        {
            var all = PlayerPrefs.GetString(Registry, "");
            if (("\n" + all + "\n").Contains("\n" + key + "\n")) return;
            PlayerPrefs.SetString(Registry, all.Length == 0 ? key : all + "\n" + key);
        }

        /// <summary>Forgets every completion time and read topic (used when all results are deleted).</summary>
        public static void ClearAll()
        {
            foreach (var k in PlayerPrefs.GetString(Registry, "").Split('\n'))
                if (k.Length > 0) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.DeleteKey(Registry);
            PlayerPrefs.Save();
        }
    }
}
#endif
