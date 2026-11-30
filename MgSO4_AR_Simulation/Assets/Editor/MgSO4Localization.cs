#if MGSO4_READY && L10N_PKG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MgSO4AR;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// Builds the Unity Localization setup from the JSON files in Assets/Resources/Localization before every
/// build: LocalizationSettings, the "en" and "ar" locales, the "UI" string table collection
/// (key = English, en = English, ar = Arabic), startup selectors, then the Addressables content.
/// Menu: MgSO4 AR/Localization/Rebuild tables. Called from MgSO4Builder.SetupProject.
/// </summary>
public static class MgSO4Localization
{
    const string Root = "Assets/Localization";
    const string LocalesDir = Root + "/Locales";
    const string TablesDir = Root + "/Tables";
    const string SettingsPath = Root + "/LocalizationSettings.asset";
    const string JsonDir = "Assets/Resources/Localization";
    const string TableName = "UI";
    static readonly (string code, string name)[] Codes = { ("en", "English (en)"), ("ar", "Arabic (ar)") };

    [MenuItem("MgSO4 AR/Localization/Rebuild tables")]
    public static void Setup()
    {
        Directory.CreateDirectory(LocalesDir);
        Directory.CreateDirectory(TablesDir);
        AssetDatabase.Refresh();

        // Addressables settings must exist before tables are created (tables are Addressable assets)
        var aas = AddressableAssetSettingsDefaultObject.GetSettings(true);
        if (aas == null) Debug.LogWarning("[MgSO4] Addressables settings could not be created");

        var settings = EnsureSettings();
        var locales = EnsureLocales();
        ConfigureSelectors(settings, locales);

        var data = ReadJson(out int files);
        var col = EnsureCollection(locales);
        Fill(col, data);

        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MgSO4] Localization: {data.Count} keys from {files} JSON file(s) -> table '{TableName}'");
        Debug.Log("[MgSO4] Localization check: " + CompletenessCheck());

        BuildAddressables();
    }

    static LocalizationSettings EnsureSettings()
    {
        var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
        if (settings == null || !AssetDatabase.GetAssetPath(settings).StartsWith("Assets/"))
        {
            settings = null;
            var guids = AssetDatabase.FindAssets("t:LocalizationSettings", new[] { "Assets" });
            if (guids.Length > 0) settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "LocalizationSettings";
                AssetDatabase.CreateAsset(settings, SettingsPath);
                Debug.Log("[MgSO4] created " + SettingsPath);
            }
        }
        LocalizationEditorSettings.ActiveLocalizationSettings = settings;
        return settings;
    }

    static Dictionary<string, Locale> EnsureLocales()
    {
        var result = new Dictionary<string, Locale>();
        foreach (var (code, name) in Codes)
        {
            Locale loc = LocalizationEditorSettings.GetLocales().FirstOrDefault(l => l != null && l.Identifier.Code == code);
            if (loc == null)
            {
                foreach (var g in AssetDatabase.FindAssets("t:Locale", new[] { "Assets" }))
                {
                    var l = AssetDatabase.LoadAssetAtPath<Locale>(AssetDatabase.GUIDToAssetPath(g));
                    if (l != null && l.Identifier.Code == code) { loc = l; break; }
                }
            }
            if (loc == null)
            {
                loc = Locale.CreateLocale(code);
                loc.name = name;
                AssetDatabase.CreateAsset(loc, $"{LocalesDir}/{name}.asset");
                Debug.Log("[MgSO4] created locale " + code);
            }
            if (!LocalizationEditorSettings.GetLocales().Contains(loc)) LocalizationEditorSettings.AddLocale(loc);
            result[code] = loc;
        }
        return result;
    }

    static void ConfigureSelectors(LocalizationSettings settings, Dictionary<string, Locale> locales)
    {
        var sel = settings.GetStartupLocaleSelectors();
        sel.Clear();
        sel.Add(new PlayerPrefLocaleSelector());
        sel.Add(new SystemLocaleSelector());
        sel.Add(new SpecificLocaleSelector { LocaleId = new LocaleIdentifier("en") });
        EditorUtility.SetDirty(settings);
    }

    static Dictionary<string, string> ReadJson(out int files)
    {
        var map = new Dictionary<string, string>();
        files = 0;
        if (!Directory.Exists(JsonDir)) { Debug.LogWarning("[MgSO4] no " + JsonDir); return map; }
        foreach (var path in Directory.GetFiles(JsonDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            var errors = new List<string>();
            var part = FlatJson.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8), errors);
            foreach (var e in errors) Debug.LogWarning($"[MgSO4] {Path.GetFileName(path)}: {e}");
            int dup = 0;
            foreach (var kv in part)
            {
                if (string.IsNullOrEmpty(kv.Key)) continue;
                if (map.ContainsKey(kv.Key)) dup++;
                map[kv.Key] = kv.Value;
            }
            files++;
            Debug.Log($"[MgSO4] {Path.GetFileName(path)}: {part.Count} strings" + (dup > 0 ? $" ({dup} already defined in an earlier file)" : ""));
        }
        return map;
    }

    static StringTableCollection EnsureCollection(Dictionary<string, Locale> locales)
    {
        var col = LocalizationEditorSettings.GetStringTableCollection(TableName);
        if (col == null)
        {
            col = LocalizationEditorSettings.CreateStringTableCollection(TableName, TablesDir);
            Debug.Log("[MgSO4] created string table collection " + TableName);
        }
        foreach (var loc in locales.Values)
            if (col.GetTable(loc.Identifier) == null) col.AddNewTable(loc.Identifier);
        return col;
    }

    static void Fill(StringTableCollection col, Dictionary<string, string> data)
    {
        var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
        var ar = col.GetTable(new LocaleIdentifier("ar")) as StringTable;
        if (en == null || ar == null) { Debug.LogError("[MgSO4] UI table for en/ar missing"); return; }
        foreach (var kv in data)
        {
            if (col.SharedData.GetEntry(kv.Key) == null) col.SharedData.AddKey(kv.Key);
            en.AddEntry(kv.Key, kv.Key);
            ar.AddEntry(kv.Key, string.IsNullOrEmpty(kv.Value) ? kv.Key : kv.Value);
        }
        foreach (var t in col.StringTables)
        {
            LocalizationEditorSettings.SetPreloadTableFlag(t, true);
            EditorUtility.SetDirty(t);
        }
        EditorUtility.SetDirty(col);
        EditorUtility.SetDirty(col.SharedData);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(null, col);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Every key must have a non-empty value in every locale table.</summary>
    public static string CompletenessCheck()
    {
        var gaps = new List<string>();
        int checkedCount = 0;
        foreach (var col in LocalizationEditorSettings.GetStringTableCollections())
            foreach (var key in col.SharedData.Entries)
                foreach (var table in col.StringTables)
                {
                    checkedCount++;
                    var entry = table.GetEntry(key.Id);
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Value))
                        gaps.Add($"{col.TableCollectionName} / {table.LocaleIdentifier.Code} / {Short(key.Key)}");
                }
        if (checkedCount == 0) return "INCONCLUSIVE: no table entries found";
        return gaps.Count == 0
            ? $"COMPLETE: {checkedCount} entries checked, no gaps"
            : $"GAPS ({gaps.Count} of {checkedCount} checked):\n  " + string.Join("\n  ", gaps.Take(200));
    }

    static string Short(string s) => s == null ? "" : (s.Length > 60 ? s.Substring(0, 60).Replace("\n", " ") + "..." : s.Replace("\n", " "));

    static void BuildAddressables()
    {
        try
        {
            if (AddressableAssetSettingsDefaultObject.Settings == null) AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetSettings.BuildPlayerContent(out UnityEditor.AddressableAssets.Build.AddressablesPlayerBuildResult result);
            if (result != null && !string.IsNullOrEmpty(result.Error)) Debug.LogError("[MgSO4] Addressables build: " + result.Error);
            else Debug.Log("[MgSO4] Addressables content built for " + EditorUserBuildSettings.activeBuildTarget);
        }
        catch (Exception e) { Debug.LogError("[MgSO4] Addressables build failed: " + e); }
    }
}
#endif
