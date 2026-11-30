#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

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
    }

    public class SessionRecord
    {
        public string Timestamp, SessionId, ParticipantId, Group, Activity, Mode, Details;
        public float Score, MaxScore, DurationSec;
        public float Percent => MaxScore > 0 ? 100f * Score / MaxScore : 0f;
    }

    public class StepRecord
    {
        public string StepId, Phase, Title;
        public float Points, MaxPoints, Seconds;
        public int Attempts;
        public bool FirstTryCorrect;
    }

    /// <summary>
    /// Appends results to CSV files in Application.persistentDataPath
    /// (Android: /Android/data/&lt;package&gt;/files/), ready for SPSS import.
    /// </summary>
    public static class ResultsStore
    {
        public static string Folder => Application.persistentDataPath;
        public static string SessionsCsv => Path.Combine(Folder, "MgSO4AR_sessions.csv");
        public static string StepsCsv => Path.Combine(Folder, "MgSO4AR_scenario_steps.csv");

        const string SessionHeader = "timestamp,session_id,participant_id,group,activity,mode,score,max_score,percent,duration_sec,details";
        const string StepHeader = "timestamp,session_id,participant_id,group,step_id,phase,title,points,max_points,attempts,first_try_correct,seconds";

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
                if (string.IsNullOrEmpty(r.SessionId)) r.SessionId = NewSessionId();
                var ci = CultureInfo.InvariantCulture;
                AppendLine(SessionsCsv, SessionHeader, string.Join(",",
                    Esc(r.Timestamp), Esc(r.SessionId), EscTyped(r.ParticipantId), EscTyped(r.Group), Esc(r.Activity), Esc(r.Mode),
                    r.Score.ToString("0.##", ci), r.MaxScore.ToString("0.##", ci), r.Percent.ToString("0.#", ci),
                    r.DurationSec.ToString("0", ci), Esc(r.Details)));
                if (steps != null)
                    foreach (var s in steps)
                        AppendLine(StepsCsv, StepHeader, string.Join(",",
                            Esc(r.Timestamp), Esc(r.SessionId), EscTyped(r.ParticipantId), EscTyped(r.Group), Esc(s.StepId), Esc(s.Phase), Esc(s.Title),
                            s.Points.ToString("0.##", ci), s.MaxPoints.ToString("0.##", ci), s.Attempts.ToString(ci),
                            s.FirstTryCorrect ? "1" : "0", s.Seconds.ToString("0", ci)));
                var task = StudyProgress.TaskFor(r.Activity);
                if (task != null) StudyProgress.MarkDone(task);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MgSO4] could not save results: " + e.Message);
            }
        }

        static void AppendLine(string path, string header, string line)
        {
            bool exists = File.Exists(path);
            using (var w = new StreamWriter(path, true, new UTF8Encoding(false)))
            {
                if (!exists) w.WriteLine(header);
                w.WriteLine(line);
            }
        }

        /// <summary>
        /// For text the user typed (participant ID, group): it must not run as a formula when the CSV is
        /// opened in Excel (CSV injection), so a cell that starts like a formula gets a leading apostrophe.
        /// App-written values such as Mode "-" or numbers never go through this.
        /// </summary>
        static string EscTyped(string s)
        {
            s = s ?? "";
            if (s.Length > 0 && "=+-@\t\r".IndexOf(s[0]) >= 0) s = "'" + s;
            return Esc(s);
        }

        static string Esc(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public static List<SessionRecord> LoadSessions()
        {
            var list = new List<SessionRecord>();
            try
            {
                if (!File.Exists(SessionsCsv)) return list;
                var lines = File.ReadAllLines(SessionsCsv);
                var ci = CultureInfo.InvariantCulture;
                for (int i = 1; i < lines.Length; i++)
                {
                    var f = ParseCsvLine(lines[i]);
                    if (f.Count < 11) continue;
                    var r = new SessionRecord
                    {
                        Timestamp = f[0], SessionId = f[1], ParticipantId = f[2], Group = f[3], Activity = f[4], Mode = f[5],
                        Details = f[10]
                    };
                    float.TryParse(f[6], NumberStyles.Float, ci, out r.Score);
                    float.TryParse(f[7], NumberStyles.Float, ci, out r.MaxScore);
                    float.TryParse(f[9], NumberStyles.Float, ci, out r.DurationSec);
                    list.Add(r);
                }
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            return list;
        }

        public static void ClearAll()
        {
            try
            {
                // research data is never destroyed by a tap: the files are renamed to <name>.bak-<time>
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                Backup(SessionsCsv, stamp);
                Backup(StepsCsv, stamp);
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

        static List<string> ParseCsvLine(string line)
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
            Practice = "practice", AR = "ar", Results = "results";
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
