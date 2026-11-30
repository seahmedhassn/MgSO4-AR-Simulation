#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>My Results (a lab report of the latest score per test) and the PIN-locked researcher tools.</summary>
    public partial class MenuController
    {
        const float PassPercent = ProgressAnalysis.PassPercent;
        const string DefaultResearcherPin = "2026";
        const string PinHashKey = "researcher_pin_hash", PinSalt = "MgSO4AR-researcher-pin-v1";
        bool researcherOpen, researcherUnlocked, confirmClear, changingPin;
        // wrong-PIN lockout: 5 wrong tries lock the PIN box for 30 seconds
        int pinFails; float pinLockUntil;
        bool keepResearcherState;      // true only for an in-page redraw of the results page

        /// <summary>Only this participant's rows; a guest (no ID) sees only rows saved without an ID.</summary>
        static List<SessionRecord> MySessions() => ProgressHistory.Mine();

        /// <summary>Checklist: My Results counts as done once the participant has actually opened it with results.</summary>
        void MarkResultsDone()
        {
            if (MySessions().Count > 0) StudyProgress.MarkDone(StudyProgress.Results);
        }

        static string PinHash(string pin)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(PinSalt + ":" + pin));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static bool PinMatches(string pin)
        {
            string stored = PlayerPrefs.GetString(PinHashKey, "");
            return stored.Length > 0 ? PinHash(pin) == stored : pin == DefaultResearcherPin;
        }

        static bool ValidPin(string pin)
        {
            if (pin.Length < 4 || pin.Length > 8) return false;
            foreach (var ch in pin) if (ch < '0' || ch > '9') return false;
            return true;
        }

        /// <summary>Redraws the results page and keeps the researcher tools open and unlocked.</summary>
        void RefreshResearcher()
        {
            keepResearcherState = true;
            RefreshInPlace();
        }

        /// <summary>One line of the report: the latest saved session of an activity (null when not done yet).</summary>
        class ReportRow { public string Test; public SessionRecord Latest; public int Attempts; }

        static List<ReportRow> Report(List<SessionRecord> mine)
        {
            var tests = new[]
            {
                ("Pre-test", ModePre), ("Post-test", ModePost), ("Practice quiz", ModePractice),
                ("Dose practice", "Dose Practice"), ("AR simulation", "AR Scenario"),
            };
            var rows = new List<ReportRow>();
            foreach (var (name, activity) in tests)
            {
                var list = mine.Where(r => r.Activity == activity).ToList();
                rows.Add(new ReportRow { Test = name, Latest = list.Count > 0 ? list[list.Count - 1] : null, Attempts = list.Count });
            }
            return rows;
        }

        static string ResultText(SessionRecord r) =>
            string.Format(L10n.T("{0}/{1} ({2}%)"), r.Score.ToString("0.#", CultureInfo.InvariantCulture),
                r.MaxScore.ToString("0.#", CultureInfo.InvariantCulture), r.Percent.ToString("0", CultureInfo.InvariantCulture));

        /// <summary>"2026-11-28 14:05:31" becomes "28/11/2026 14:05".</summary>
        static string WhenText(SessionRecord r) => ProgressHistory.WhenText(r);

        void ResultsPage()
        {
            SetTitle("My Results");
            // built by navigation (or a rebuild), not by an in-page toggle: lock the researcher tools again
            if (!keepResearcherState) { researcherUnlocked = false; confirmClear = false; changingPin = false; }
            keepResearcherState = false;
            var mine = MySessions();
            if (!buildingPreview) MarkResultsDone();     // not while a swipe only previews this page
            var rows = Report(mine);

            UIKit.MakeText(body, string.Format(L10n.T("{0}, group: {1}"), Participant.Display, L10n.T(Participant.Group)), 26, Sub);
            if (mine.Count == 0)
            {
                var e = Card(body);
                UIKit.MakeText(e, "No results yet. Finish the knowledge test or the AR simulation and your scores will appear here.", 30, Sub);
            }
            else if (C) ClassicReport(rows);
            else LabReport(rows);

            if (mine.Count > 0)
                UIKit.MakeText(body, string.Format(L10n.T("Pass mark {0}%. Each row shows your latest attempt."), PassPercent.ToString("0", CultureInfo.InvariantCulture)), 24, Sub);
            if (mine.Count > 0) ProgressButton(body);      // MenuController.Progress.cs

            ResearcherTools(mine);
        }

        void ClassicReport(List<ReportRow> rows)
        {
            foreach (var row in rows)
            {
                var card = UIKit.Card(body, Theme.Surface, 28, 8);
                if (row.Latest == null)
                {
                    UIKit.MakeText(card, "<b>" + L10n.T(row.Test) + "</b>   " + L10n.T("Not done yet"), 32, Theme.Text);
                    continue;
                }
                var r = row.Latest;
                bool low = r.Percent < PassPercent;
                string flag = low ? $"   <color={Theme.Html(Theme.Danger)}><b>{L10n.T("L")}</b></color>" : "";
                UIKit.MakeText(card, "<b>" + L10n.T(row.Test) + "</b>   " + ResultText(r) + flag, 32, Theme.Text);
                ProgressBar.Make(card, r.Percent / 100f, r.Percent >= 75 ? Theme.Success : r.Percent >= 50 ? Theme.Accent : Theme.Danger, 10);
                UIKit.MakeText(card, string.Format(L10n.T("{0}  |  pass mark {1}%  |  {2} min"), WhenText(r),
                    PassPercent.ToString("0", CultureInfo.InvariantCulture), (r.DurationSec / 60f).ToString("0.0", CultureInfo.InvariantCulture)), 24, Theme.SubText);
            }
        }

        /// <summary>Bedside: the results as a lab report. Test | Result | Pass mark | Flag, date and time under each test.</summary>
        void LabReport(List<ReportRow> rows)
        {
            var sheet = MenuUI.Sheet(body, 0, 0, 0);
            var head = ReportLine(sheet, 72);
            ReportCell(head, "Test", 24, Pal.Sub, FontStyle.Bold, -1, 1);
            ReportCell(head, "Result", 24, Pal.Sub, FontStyle.Bold, 210);
            ReportCell(head, "Pass mark", 24, Pal.Sub, FontStyle.Bold, 150);
            ReportCell(head, "Flag", 24, Pal.Sub, FontStyle.Bold, 112);     // wide enough for the Arabic word
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                MenuUI.Hair(sheet, 0);
                var holder = UIKit.NewRect("ReportRow", sheet);
                UIKit.LE(holder, 128, 128);
                var inner = UIKit.NewRect("Inner", holder);
                UIKit.Stretch(inner);
                var line = inner.gameObject.AddComponent<HorizontalLayoutGroup>();
                SetupReportLine(line);
                var testCol = MenuUI.Column(inner, 2);
                UIKit.MakeText(testCol, row.Test, 30, Pal.Ink, FontStyle.Bold);
                UIKit.MakeText(testCol, row.Latest != null ? WhenText(row.Latest) : L10n.T("Not done yet"), 22, Pal.Sub);
                if (row.Latest != null)
                {
                    var r = row.Latest;
                    bool low = r.Percent < PassPercent;
                    ReportCell(line, ResultText(r), 28, low ? Pal.Red : Pal.Ink, low ? FontStyle.Bold : FontStyle.Normal, 210);
                    ReportCell(line, PassPercent.ToString("0", CultureInfo.InvariantCulture) + "%", 26, Pal.Sub, FontStyle.Normal, 150);
                    var flag = ReportCell(line, low ? L10n.T("L") : "", 28, Pal.Red, FontStyle.Bold, 112);
                    if (low && Moving) MenuMotion.FadeIn(flag, 0.25f + 0.05f * i, 0.25f);
                }
                else
                {
                    ReportCell(line, "", 28, Pal.Sub, FontStyle.Normal, 210);
                    ReportCell(line, PassPercent.ToString("0", CultureInfo.InvariantCulture) + "%", 26, Pal.Sub, FontStyle.Normal, 150);
                    ReportCell(line, "", 28, Pal.Sub, FontStyle.Normal, 112);
                }
                if (Moving) MenuMotion.FadeRise(inner, 0.05f + 0.05f * i, 0.22f, 14f);
            }
            UIKit.MakeText(body, "L = below the pass mark", 22, Pal.Sub);
        }

        static void SetupReportLine(HorizontalLayoutGroup h)
        {
            h.padding = new RectOffset(MenuUI.Inset, MenuUI.Inset, 0, 0); h.spacing = 12;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            MenuUI.Mirror(h);
        }

        static HorizontalLayoutGroup ReportLine(Transform parent, float height)
        {
            var rt = UIKit.NewRect("ReportHead", parent);
            UIKit.LE(rt, height, height);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            SetupReportLine(h);
            return h;
        }

        static Text ReportCell(HorizontalLayoutGroup line, string text, int size, Color color, FontStyle style, float width, float flex = -1)
        {
            var t = UIKit.MakeText(line.transform, text, size, color, style, TextAnchor.MiddleLeft);     // LText mirrors it in Arabic
            UIKit.LE(t, -1, -1, -1, width, flex, width > 0 ? width : -1);
            return t;
        }

        // ------------------------------------------------------------------ researcher tools
        void ResearcherTools(List<SessionRecord> mine)
        {
            var c = Card(body, 30, 16);
            var head = MenuUI.HRow(c, 16);
            var ht = UIKit.MakeText(head.transform, "Researcher tools", 30, Ink, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(ht, 70, 70, -1, -1, 1);
            var chev = UIKit.MakeIcon(head.transform, "chevron", Sub, 30);
            chev.rectTransform.localRotation = Quaternion.Euler(0, 0, researcherOpen ? -90f : (L10n.IsRTL ? 180f : 0f));
            MenuUI.Tappable(head.gameObject, () => { researcherOpen = !researcherOpen; confirmClear = false; changingPin = false; RefreshResearcher(); });
            if (!researcherOpen) return;

            if (!researcherUnlocked)
            {
                UIKit.MakeText(c, "For the research team. Type the PIN to see the data files.", 26, Sub);
                var pin = UIKit.MakeInput(c, L10n.T("PIN"), InputField.ContentType.Pin, 100, 36);
                pin.textComponent.color = Ink;
                pin.characterLimit = 8;
                var msg = UIKit.MakeText(c, "", 26, Bad);
                msg.gameObject.SetActive(false);
                Action tryPin = () =>
                {
                    var p = (pin.text ?? "").Trim();
                    if (p.Length == 0) return;
                    if (Time.realtimeSinceStartup < pinLockUntil)
                    {
                        msg.text = L10n.T("Too many tries. Wait 30 seconds.");
                        msg.gameObject.SetActive(true);
                        pin.text = "";
                        return;
                    }
                    if (PinMatches(p))
                    {
                        pinFails = 0;
                        researcherUnlocked = true;
                        // the default PIN is printed in the guide, so ask for a new one on first unlock
                        if (!PlayerPrefs.HasKey(PinHashKey)) changingPin = true;
                        RefreshResearcher();
                        return;
                    }
                    if (++pinFails >= 5) { pinFails = 0; pinLockUntil = Time.realtimeSinceStartup + 30f; }
                    Haptics.Error();
                    msg.text = L10n.T("That PIN is not correct. Ask the research team for it.");
                    msg.gameObject.SetActive(true);
                    pin.text = "";
                };
                pin.onEndEdit.AddListener(_ => { if (!string.IsNullOrEmpty(pin.text)) tryPin(); });
                Btn(c, "Unlock", tryPin, Bk.Primary, Theme.Navy, 32, 100);
                return;
            }

            var all = ResultsStore.LoadSessions();
            UIKit.MakeText(c, string.Format(L10n.T("{0} sessions on this phone, {1} for {2}"), all.Count, mine.Count, Participant.Display), 28, Ink);
            UIKit.MakeText(c, L10n.T("Data files (CSV, open in Excel or SPSS):") + "\n" + ResultsStore.SessionsCsv + "\n" + ResultsStore.StepsCsv +
                "\n<i>" + L10n.T("Copy them over USB from Android/data/<app>/files/") + "</i>", 24, Sub);
            Btn(c, "Copy file locations", () =>
            {
                GUIUtility.systemCopyBuffer = ResultsStore.SessionsCsv + "\n" + ResultsStore.StepsCsv;
                Toast("File locations copied");
            }, Bk.Secondary, Theme.Neutral, 30, 100);
            SpssExportTools(c);      // MenuController.Research.cs

            if (all.Count > 0)
            {
                UIKit.MakeText(c, "<b>" + L10n.T("All sessions on this phone") + "</b>", 28, Ink);
                foreach (var r in all.AsEnumerable().Reverse().Take(60))
                {
                    string mode = string.IsNullOrEmpty(r.Mode) || r.Mode == "-" ? "" : "  |  " + r.Mode;
                    string line = $"<b>{r.Activity}</b>  {ResultText(r)}\n<size=22>{WhenText(r)}  |  {r.ParticipantId} ({r.Group})  |  {(r.DurationSec / 60f).ToString("0.0", CultureInfo.InvariantCulture)} min{mode}</size>";
                    UIKit.MakeText(c, line, 24, Sub);
                    if (!string.IsNullOrEmpty(r.Details) && !r.Details.StartsWith("answers")) UIKit.MakeText(c, "<size=22>" + r.Details + "</size>", 22, Sub);
                }
            }

            Button clear = null;
            clear = Btn(c, confirmClear ? "Tap again to delete all results" : "Delete all results on this phone", () =>
            {
                if (!confirmClear) { confirmClear = true; ArmDanger(clear, "Tap again to delete all results"); return; }
                confirmClear = false;
                ResultsStore.ClearAll();
                RefreshResearcher();
                Toast("Results deleted. A backup copy stays on this phone.");
            }, Bk.Danger, Theme.DangerBg, 30, 100);
            if (confirmClear) ArmDanger(clear, "Tap again to delete all results");
            ChangePinTools(c);
            Btn(c, "Lock researcher tools", () => { researcherUnlocked = false; researcherOpen = false; confirmClear = false; changingPin = false; RefreshInPlace(); }, Bk.Secondary, Theme.Neutral, 30, 100);
        }

        /// <summary>Change PIN: the new 4 to 8 digit PIN typed twice, stored only as a salted SHA-256 hash.</summary>
        void ChangePinTools(Transform c)
        {
            if (!changingPin)
            {
                Btn(c, "Change PIN", () => { changingPin = true; confirmClear = false; RefreshResearcher(); }, Bk.Secondary, Theme.Neutral, 30, 100);
                return;
            }
            UIKit.MakeText(c, "<b>" + L10n.T("Change PIN") + "</b>", 28, Ink);
            UIKit.MakeText(c, "Type a new PIN of 4 to 8 digits, then type it again.", 26, Sub);
            var p1 = UIKit.MakeInput(c, L10n.T("New PIN"), InputField.ContentType.Pin, 100, 36);
            p1.textComponent.color = Ink;
            p1.characterLimit = 8;
            var p2 = UIKit.MakeInput(c, L10n.T("New PIN again"), InputField.ContentType.Pin, 100, 36);
            p2.textComponent.color = Ink;
            p2.characterLimit = 8;
            var msg = UIKit.MakeText(c, "", 26, Bad);
            msg.gameObject.SetActive(false);
            Btn(c, "Save new PIN", () =>
            {
                string a = (p1.text ?? "").Trim(), b = (p2.text ?? "").Trim();
                string err = !ValidPin(a) ? "The PIN must be 4 to 8 digits." : a != b ? "The two PINs are not the same." : null;
                if (err != null)
                {
                    Haptics.Error();
                    msg.text = L10n.T(err);
                    msg.gameObject.SetActive(true);
                    p1.text = ""; p2.text = "";
                    return;
                }
                PlayerPrefs.SetString(PinHashKey, PinHash(a));
                PlayerPrefs.Save();
                changingPin = false;
                RefreshResearcher();
                Toast("PIN changed");
            }, Bk.Primary, Theme.Navy, 30, 100);
            Btn(c, "Cancel", () => { changingPin = false; RefreshResearcher(); }, Bk.Secondary, Theme.Neutral, 30, 100);
        }
    }
}
#endif
