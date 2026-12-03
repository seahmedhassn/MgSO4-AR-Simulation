#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using UnityEngine;

namespace MgSO4AR.Tests
{
    /// <summary>
    /// Points ResultsStore at a new empty temporary folder for one test and deletes it afterwards,
    /// so the tests never touch the real results in Application.persistentDataPath.
    /// </summary>
    sealed class TempResultsFolder : IDisposable
    {
        public readonly string Path;

        public TempResultsFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MgSO4AR_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
            ResultsStore.FolderOverride = Path;
        }

        public string File(string name) => System.IO.Path.Combine(Path, name);

        public void Dispose()
        {
            ResultsStore.FolderOverride = null;
            try { if (Directory.Exists(Path)) Directory.Delete(Path, true); } catch (IOException) { }
        }
    }

    /// <summary>Saves PlayerPrefs string keys and puts them back (or deletes them) afterwards.</summary>
    sealed class PrefsSnapshot : IDisposable
    {
        readonly Dictionary<string, string> saved = new Dictionary<string, string>();

        public PrefsSnapshot(params string[] keys)
        {
            foreach (var k in keys) saved[k] = PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null;
        }

        public void Dispose()
        {
            foreach (var kv in saved)
            {
                if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
                else PlayerPrefs.SetString(kv.Key, kv.Value);
            }
            PlayerPrefs.Save();
        }
    }

    /// <summary>Switches the app language for one test and switches back afterwards.</summary>
    sealed class LanguageScope : IDisposable
    {
        readonly string before;
        readonly PrefsSnapshot prefs = new PrefsSnapshot(L10n.PrefKey);

        public LanguageScope(string code)
        {
            before = L10n.Code;
            L10n.SetLanguage(code);
        }

        public void Dispose()
        {
            L10n.SetLanguage(before);
            prefs.Dispose();
        }
    }

    /// <summary>Runs one test under another culture (for example a decimal comma or a Hijri calendar).</summary>
    sealed class CultureScope : IDisposable
    {
        readonly CultureInfo culture, ui;

        public CultureScope(string name)
        {
            culture = Thread.CurrentThread.CurrentCulture;
            ui = Thread.CurrentThread.CurrentUICulture;
            var c = new CultureInfo(name);
            Thread.CurrentThread.CurrentCulture = c;
            Thread.CurrentThread.CurrentUICulture = c;
        }

        public void Dispose()
        {
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = ui;
        }
    }

    static class Csv
    {
        /// <summary>Current file headers (ResultsStore version 2). Kept here on purpose: changing them breaks SPSS syntax files.</summary>
        public const string SessionHeader = "timestamp,session_id,participant_id,group,study_phase,activity,mode,score,max_score,percent,duration_sec,details";
        public const string SessionHeaderV1 = "timestamp,session_id,participant_id,group,activity,mode,score,max_score,percent,duration_sec,details";
        public const string StepHeader = "timestamp,session_id,participant_id,group,study_phase,step_id,phase,title,points,max_points,attempts,first_try_correct,seconds";

        /// <summary>One sessions row in the version 2 column order; participant and group are guarded like ResultsStore.Save does.</summary>
        public static string SessionRow(string time, string sid, string pid, string group, string phase, string activity,
            float score, float max, float durationSec, string details)
        {
            var ci = CultureInfo.InvariantCulture;
            float pct = max > 0 ? 100f * score / max : 0f;
            return string.Join(",",
                ResultsStore.Esc(time), ResultsStore.Esc(sid), ResultsStore.EscTyped(pid), ResultsStore.EscTyped(group), ResultsStore.Esc(phase),
                ResultsStore.Esc(activity), "-", score.ToString("0.##", ci), max.ToString("0.##", ci), pct.ToString("0.#", ci),
                durationSec.ToString("0", ci), ResultsStore.Esc(details));
        }

        public static void Write(string path, string header, params string[] rows)
        {
            var lines = new List<string> { header };
            lines.AddRange(rows);
            System.IO.File.WriteAllText(path, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));
        }

        /// <summary>Rows of a CSV file as column name -> value maps (no line breaks inside cells).</summary>
        public static List<Dictionary<string, string>> Read(string path)
        {
            var lines = System.IO.File.ReadAllLines(path);
            var head = ResultsStore.ParseCsvLine(lines[0].TrimStart('﻿'));
            var rows = new List<Dictionary<string, string>>();
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                var f = ResultsStore.ParseCsvLine(lines[i]);
                var row = new Dictionary<string, string>();
                for (int k = 0; k < head.Count; k++) row[head[k]] = k < f.Count ? f[k] : "";
                rows.Add(row);
            }
            return rows;
        }
    }
}
#endif
