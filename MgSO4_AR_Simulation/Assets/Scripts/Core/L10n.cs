#if MGSO4_READY
using System;
using System.Collections.Generic;
using UnityEngine;
#if L10N_PKG
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

namespace MgSO4AR
{
    /// <summary>
    /// Localization facade (English / Arabic). CONTRACT used by every script - keep these signatures.
    /// The source language is English: the English text itself is the lookup key.
    ///
    /// - L10n.T(english)        -> translated text for the current language (unshaped, logical order);
    ///                             returns the input unchanged when no translation exists.
    /// - L10n.IsArabic / IsRTL  -> true while Arabic is selected.
    /// - L10n.Code              -> "en" or "ar".
    /// - L10n.SetLanguage(code) -> switch language; remembered between launches.
    /// - L10n.Changed           -> raised after the language changed (LText components refresh themselves).
    ///
    /// Text shown through UIKit.MakeText / WorldText (LText) is translated automatically when the
    /// whole string matches a key, so plain literals need no wrapping. Only strings composed at
    /// runtime (numbers, interpolation) need L10n.T around their constant parts.
    ///
    /// Backends: with the Unity Localization package (define L10N_PKG) the "UI" string table of the
    /// selected locale is read synchronously and cached; the table is generated at build time from
    /// Resources/Localization/*.json. Without the package (or if it fails to start) the same JSON files
    /// are read directly from Resources. The language choice is stored in PlayerPrefs "app_language"
    /// (default English) in both cases.
    /// </summary>
    public static partial class L10n
    {
        public static event Action Changed;
        static void RaiseChanged() => Changed?.Invoke();

        public const string PrefKey = "app_language";
        static string code;                                   // "en" | "ar"
        static Dictionary<string, string> jsonAr;             // Resources fallback (Arabic)
        static readonly Dictionary<string, Dictionary<string, string>> cache = new Dictionary<string, Dictionary<string, string>>();

        public static string Code
        {
            get
            {
                if (code == null) Init();
                return code;
            }
        }

        public static bool IsArabic => Code == "ar";
        public static bool IsRTL => IsArabic;

        /// <summary>Translation of an English string for the current language (exact, then trimmed match).</summary>
        public static string T(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            if (Code == "en") return en;
            var map = Table();
            if (map == null || map.Count == 0) return en;
            if (map.TryGetValue(en, out var tr) && !string.IsNullOrEmpty(tr)) return tr;
            string trimmed = en.Trim();
            if (trimmed.Length == 0 || trimmed.Length == en.Length) return en;
            if (map.TryGetValue(trimmed, out tr) && !string.IsNullOrEmpty(tr))
            {
                int lead = en.IndexOf(trimmed, StringComparison.Ordinal);
                return en.Substring(0, lead) + tr + en.Substring(lead + trimmed.Length);
            }
            return en;
        }

        /// <summary>True when a translation exists for this exact (or trimmed) English text.</summary>
        public static bool Has(string en)
        {
            if (string.IsNullOrEmpty(en)) return false;
            var map = Code == "en" ? null : Table();
            if (map == null) return false;
            return map.ContainsKey(en) || map.ContainsKey(en.Trim());
        }

        /// <summary>Switches the language ("en" or "ar"); remembered between launches.</summary>
        public static void SetLanguage(string newCode)
        {
            newCode = Normalize(newCode);
            if (code == null) Init();
            PlayerPrefs.SetString(PrefKey, newCode);
            PlayerPrefs.Save();
            if (newCode == code) return;
            code = newCode;
#if L10N_PKG
            if (PkgReady())
            {
                bool raised = false;
                try
                {
                    var loc = FindLocale(newCode);
                    if (loc != null && LocalizationSettings.SelectedLocale != loc)
                    {
                        suppressPkgEvent = false;
                        LocalizationSettings.SelectedLocale = loc;   // raises SelectedLocaleChanged -> Changed
                        raised = pkgEventRaised;
                        pkgEventRaised = false;
                    }
                }
                catch (Exception e) { Debug.LogWarning("[L10n] SetLanguage: " + e.Message); }
                if (!raised) RaiseChanged();
                return;
            }
#endif
            RaiseChanged();
        }

        static string Normalize(string c)
        {
            c = (c ?? "en").Trim().ToLowerInvariant();
            return c.StartsWith("ar") ? "ar" : "en";
        }

        static void Init()
        {
            string stored = "en";
            try { stored = PlayerPrefs.GetString(PrefKey, "en"); } catch { }
            code = Normalize(stored);
#if L10N_PKG
            if (PkgReady())
            {
                try
                {
                    var loc = FindLocale(code);
                    if (loc != null && LocalizationSettings.SelectedLocale != loc)
                    {
                        suppressPkgEvent = true;
                        LocalizationSettings.SelectedLocale = loc;
                        suppressPkgEvent = false;
                    }
                }
                catch (Exception e) { suppressPkgEvent = false; Debug.LogWarning("[L10n] init locale: " + e.Message); }
            }
#endif
        }

        static Dictionary<string, string> Table()
        {
            if (cache.TryGetValue(code, out var m)) return m;
            Dictionary<string, string> map = null;
#if L10N_PKG
            if (PkgReady()) map = LoadPkgTable(code);
#endif
            if (map == null || map.Count == 0) map = code == "ar" ? JsonArabic() : new Dictionary<string, string>();
            cache[code] = map;
            return map;
        }

        /// <summary>All Arabic strings from every JSON file in Resources/Localization.</summary>
        static Dictionary<string, string> JsonArabic()
        {
            if (jsonAr != null) return jsonAr;
            jsonAr = new Dictionary<string, string>();
            try
            {
                foreach (var ta in Resources.LoadAll<TextAsset>("Localization"))
                {
                    var txt = ta.text;
                    if (string.IsNullOrEmpty(txt) || txt.TrimStart('\uFEFF', ' ', '\r', '\n', '\t').Length == 0
                        || txt.TrimStart('\uFEFF', ' ', '\r', '\n', '\t')[0] != '{') continue;   // README.txt etc.
                    foreach (var kv in FlatJson.Parse(txt)) if (!string.IsNullOrEmpty(kv.Value)) jsonAr[kv.Key] = kv.Value;
                }
            }
            catch (Exception e) { Debug.LogWarning("[L10n] loading Resources/Localization: " + e.Message); }
            return jsonAr;
        }

#if L10N_PKG
        public const string TableName = "UI";
        static bool pkgTried, pkgOk, suppressPkgEvent, pkgEventRaised;

        /// <summary>Starts the Localization package once (synchronously). False when it is unusable.</summary>
        static bool PkgReady()
        {
            if (pkgTried) return pkgOk;
            if (!Application.isPlaying) return false;      // editor tooling: use the JSON files
            pkgTried = true;
            try
            {
                if (!LocalizationSettings.HasSettings) { Debug.LogWarning("[L10n] no LocalizationSettings; using JSON files"); return pkgOk = false; }
                var op = LocalizationSettings.InitializationOperation;
                op.WaitForCompletion();
                pkgOk = op.Status == AsyncOperationStatus.Succeeded && LocalizationSettings.AvailableLocales != null
                        && LocalizationSettings.AvailableLocales.Locales.Count > 0;
                if (pkgOk) LocalizationSettings.SelectedLocaleChanged += OnPkgLocaleChanged;
                else Debug.LogWarning("[L10n] Localization package did not initialise; using JSON files");
            }
            catch (Exception e) { Debug.LogWarning("[L10n] Localization package: " + e.Message); pkgOk = false; }
            return pkgOk;
        }

        static Locale FindLocale(string c)
        {
            var locales = LocalizationSettings.AvailableLocales;
            if (locales == null) return null;
            foreach (var l in locales.Locales)
                if (l != null && Normalize(l.Identifier.Code) == c && (c != "en" || l.Identifier.Code.StartsWith("en"))) return l;
            return null;
        }

        static Dictionary<string, string> LoadPkgTable(string c)
        {
            var map = new Dictionary<string, string>();
            try
            {
                var loc = FindLocale(c);
                if (loc == null) return map;
                var table = LocalizationSettings.StringDatabase.GetTableAsync(TableName, loc).WaitForCompletion();
                if (table == null || table.SharedData == null) return map;
                foreach (var se in table.SharedData.Entries)
                {
                    var e = table.GetEntry(se.Id);
                    if (e != null && !string.IsNullOrEmpty(e.Value) && se.Key != null) map[se.Key] = e.Value;
                }
            }
            catch (Exception e) { Debug.LogWarning("[L10n] reading table " + TableName + "/" + c + ": " + e.Message); }
            return map;
        }

        static void OnPkgLocaleChanged(Locale l)
        {
            if (suppressPkgEvent || l == null) return;
            string c = Normalize(l.Identifier.Code);
            pkgEventRaised = true;
            if (c != code)
            {
                // changed from outside L10n (e.g. a LocaleSelector): follow it and remember it
                code = c;
                PlayerPrefs.SetString(PrefKey, c);
                PlayerPrefs.Save();
            }
            RaiseChanged();
        }
#endif
    }
}
#endif
