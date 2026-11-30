#if MGSO4_READY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Research study pages: study questionnaires (L-SES, CRS, pre and post), pilot feedback,
    /// the control group lock, the SPSS export button for the researcher tools and the What's new page.
    /// Works in both designs (Classic and Bedside) through the shared Card / Btn helpers.
    /// </summary>
    public partial class MenuController
    {
        // ------------------------------------------------------------------ control group lock
        /// <summary>
        /// Control group: draws a short note instead of the page and returns true. The control group gets
        /// traditional teaching, so the AR simulation, lessons and practice stay closed to avoid contamination.
        /// </summary>
        bool LockedForControl(string title)
        {
            if (!Participant.IsControl) return false;
            SetTitle(title);
            var c = Card(body);
            UIKit.MakeText(c, "<b>" + L10n.T("Not available for the control group") + "</b>", 32, Ink);
            UIKit.MakeText(c, "Students in the control group learn this part in class with traditional teaching. In the app you only do the pre-test, the post-test and the study questionnaires.", 28, Ink);
            UIKit.MakeText(c, "If you think your group is wrong, ask the research team. Do not change it yourself.", 26, Sub);
            Btn(body, "Study questionnaires", () => Go(QuestionnairesPage), Bk.Primary, Theme.Primary, 34, 110);
            Btn(body, "Back to home", GoHome, Bk.Secondary, Theme.Neutral, 34, 110);
            return true;
        }

        void ControlLockedPage() => LockedForControl("AR Clinical simulation");

        // ------------------------------------------------------------------ questionnaire list
        void QuestionnairesPage()
        {
            SetTitle("Study questionnaires");
            if (StudyInstruments.LoadError != null)
            {
                var e = Card(body);
                UIKit.MakeText(e, "The questionnaire file could not be read. Ask the research team.", 28, Bad);
                UIKit.MakeText(e, "<size=22>" + StudyInstruments.LoadError + "</size>", 22, Sub);
                return;
            }
            var intro = Card(body);
            UIKit.MakeText(intro, "Fill in each questionnaire twice: once before you start (pre) and once at the end (post). Each takes about 5 minutes.", 28, Ink);
            UIKit.MakeText(intro, "<i>" + L10n.T("Beta: the research team is still checking the wording.") + "</i>", 24, Warn);

            foreach (var id in new[] { StudyInstruments.SelfEfficacy, StudyInstruments.Reasoning })
            {
                var ins = StudyInstruments.Get(id);
                if (ins == null) continue;
                var c = Card(body, 30, 14);
                UIKit.MakeText(c, Badges.Title(ins.Title, true), 32, Ink);
                UIKit.MakeText(c, string.Format(L10n.T("{0} statements, answer 1 to {1}"), ins.ItemCount, ins.scale_max), 24, Sub);
                FormButton(c, ins, StudyInstruments.Pre, "Before (pre)", Theme.Blue);
                FormButton(c, ins, StudyInstruments.Post, "After (post)", Theme.Orange);
            }

            if (Participant.IsPilot)
            {
                var ins = StudyInstruments.Get(StudyInstruments.PilotForm);
                if (ins != null)
                {
                    var c = Card(body, 30, 14);
                    UIKit.MakeText(c, Badges.Title(ins.Title, true), 32, Ink);
                    UIKit.MakeText(c, "Pilot group only. Fill it in at the very end, after the post-test.", 24, Sub);
                    FormButton(c, ins, null, "Give pilot feedback", Theme.Purple);
                }
            }
        }

        void FormButton(Transform parent, Instrument ins, string timing, string label, Color classicColor)
        {
            Btn(parent, label, () => StartForm(ins, timing), Bk.Primary, classicColor, 32, 104);
            var task = StudyProgress.TaskFor(ins.ActivityFor(timing));
            var done = task != null ? StudyProgress.DoneAt(task) : null;
            if (done.HasValue)
                UIKit.MakeText(parent, string.Format(L10n.T("{0} done {1}"), L10n.T(label), StudyProgress.TimeLabel(done.Value)), 24, Ok, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ Likert form
        Instrument formIns;
        string formTiming;
        int[] formAnswers;
        float formStart;
        bool formSaved;
        string formMinutes = "", formComment = "";

        void StartForm(Instrument ins, string timing)
        {
            formIns = ins; formTiming = timing;
            formAnswers = new int[ins.ItemCount];
            formStart = Time.time; formSaved = false;
            formMinutes = ""; formComment = "";
            Go(FormPage);
        }

        bool IsPilotForm => formIns != null && formIns.id == StudyInstruments.PilotForm;

        void FormPage()
        {
            if (formIns == null) { QuestionnairesPage(); return; }
            var ins = formIns;
            SetTitle(ins.has_pre_post ? ins.Title + ": " + L10n.T(formTiming == StudyInstruments.Pre ? "Pre" : "Post") : ins.Title);
            if (formSaved) { FormSaved(); return; }

            var head = Card(body);
            UIKit.MakeText(head, ins.Instructions, 28, Ink);
            var legend = new List<string>();
            for (int v = ins.scale_min; v <= ins.scale_max; v++) legend.Add(v.ToString(CultureInfo.InvariantCulture) + " = " + ins.Anchor(v));
            UIKit.MakeText(head, string.Join("\n", legend), 24, Sub);
            if (ins.Unverified > 0)
            {
                var w = Card(body, 30, 10, Theme.WarnBg, Pal.AmberSoft);
                UIKit.MakeText(w, string.Format(L10n.T("{0} statements are placeholders. The research team must add the validated wording before data collection."), ins.Unverified), 26, Warn, FontStyle.Bold);
            }

            Text progress = null;
            Action updateProgress = () =>
            {
                int left = formAnswers.Count(a => a <= 0);
                if (progress != null) progress.text = left == 0 ? L10n.T("All statements answered") : string.Format(L10n.T("{0} of {1} answered"), formAnswers.Length - left, formAnswers.Length);
            };
            for (int k = 0; k < ins.items.Length; k++) LikertItem(ins, k, updateProgress);

            if (IsPilotForm) PilotExtras();

            progress = UIKit.MakeText(body, "", 26, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
            updateProgress();
            Btn(body, "Save answers", SubmitForm, Bk.Primary, Theme.Navy, 36, 120);
        }

        /// <summary>One statement with a row of 1..5 buttons. Taps recolour the row in place (no page rebuild).</summary>
        void LikertItem(Instrument ins, int k, Action changed)
        {
            var it = ins.items[k];
            var c = Card(body, 30, 14);
            UIKit.MakeText(c, it.n.ToString(CultureInfo.InvariantCulture) + ". " + Instrument.ItemText(it), 30, it.verified ? Ink : Sub, FontStyle.Bold);
            var rowRt = UIKit.NewRect("Likert", c);
            UIKit.LE(rowRt, 96, 96);
            var h = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
            MenuUI.Mirror(h);
            var cells = new List<Image>();
            var labels = new List<Text>();
            var chosen = UIKit.MakeText(c, "", 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
            Action paint = () =>
            {
                int sel = formAnswers[k];
                for (int i = 0; i < cells.Count; i++)
                {
                    bool on = sel == ins.scale_min + i;
                    cells[i].color = on ? Accent : (C ? Theme.CardLight : Pal.Track);
                    labels[i].color = on ? (C ? Theme.On(Theme.Primary) : Pal.OnAccent) : Ink;
                }
                chosen.text = sel > 0 ? ins.Anchor(sel) : "";
            };
            for (int v = ins.scale_min; v <= ins.scale_max; v++)
            {
                int value = v;
                var cell = C ? UIKit.MakeImage(rowRt, Theme.CardLight, true, "Option") : MenuUI.Rounded(rowRt, Pal.Track, MenuUI.RadiusSmall, "Option");
                var t = UIKit.MakeText(cell.transform, value.ToString(CultureInfo.InvariantCulture), 34, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
                UIKit.Stretch(t.rectTransform);
                cells.Add(cell); labels.Add(t);
                MenuUI.Tappable(cell.gameObject, () =>
                {
                    Haptics.Click();
                    formAnswers[k] = value;
                    paint();
                    changed?.Invoke();
                });
            }
            paint();
        }

        /// <summary>Pilot only: how long the student thinks it all took, and an optional comment.</summary>
        void PilotExtras()
        {
            var c = Card(body, 30, 14);
            UIKit.MakeText(c, "<b>" + L10n.T("About how many minutes did all the activities take you?") + "</b>", 30, Ink);
            var mins = UIKit.MakeInput(c, L10n.T("Minutes, for example 45"), InputField.ContentType.IntegerNumber);
            mins.textComponent.color = Ink;
            mins.characterLimit = 4;
            mins.text = formMinutes;
            mins.onValueChanged.AddListener(v => formMinutes = v);
            UIKit.MakeText(c, "<b>" + L10n.T("Anything that was hard to read, unclear or too slow? (optional)") + "</b>", 30, Ink);
            var note = UIKit.MakeInput(c, L10n.T("Your comment"), InputField.ContentType.Standard);
            note.textComponent.color = Ink;
            note.characterLimit = 200;
            note.text = formComment;
            note.onValueChanged.AddListener(v => formComment = v);
        }

        void SubmitForm()
        {
            if (formSaved || formIns == null) return;
            int left = formAnswers.Count(a => a <= 0);
            if (left > 0)
            {
                Haptics.Error();
                Toast(string.Format(L10n.T("Answer every statement first ({0} left)"), left));
                return;
            }
            var ins = formIns;
            string details = StudyInstruments.Details(ins, formAnswers, out int total);
            if (IsPilotForm) details += PilotDetails();
            ResultsStore.Save(new SessionRecord
            {
                Activity = ins.ActivityFor(formTiming), Mode = "-", Score = total, MaxScore = ins.MaxTotal,
                DurationSec = Time.time - formStart, Details = details
            });
            formSaved = true;
            Haptics.Success();
            RefreshInPlace();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>";perceived_min=..;measured_span_min=..;first_saved=..;last_saved=..;comment=.." (saved before this row).</summary>
        string PilotDetails()
        {
            var ci = CultureInfo.InvariantCulture;
            var parts = new List<string>();
            int.TryParse((formMinutes ?? "").Trim(), NumberStyles.Integer, ci, out int perceived);
            parts.Add("perceived_min=" + (perceived > 0 ? perceived.ToString(ci) : ""));
            var times = new List<DateTime>();
            foreach (var r in MySessions())
            {
                if (r.Activity == "Pilot feedback") continue;
                if (DateTime.TryParseExact(r.Timestamp, "yyyy-MM-dd HH:mm:ss", ci, DateTimeStyles.None, out var t)) times.Add(t);
            }
            if (times.Count > 0)
            {
                var first = times.Min(); var last = times.Max();
                parts.Add("measured_span_min=" + (last - first).TotalMinutes.ToString("0.#", ci));
                parts.Add("first_saved=" + first.ToString("yyyy-MM-dd HH:mm:ss", ci));
                parts.Add("last_saved=" + last.ToString("yyyy-MM-dd HH:mm:ss", ci));
            }
            else parts.Add("measured_span_min=");
            // typed text: no separators or line breaks inside the details cell, and never a formula start
            var clean = new string((formComment ?? "").Where(ch => ch != ';' && ch != '=' && ch != '\n' && ch != '\r' && ch != '\t').ToArray()).Trim();
            clean = clean.TrimStart('+', '-', '@');
            if (clean.Length > 0) parts.Add("comment=" + clean);
            return ";" + string.Join(";", parts);
        }

        void FormSaved()
        {
            var c = Card(body, 36, 18, Theme.SuccessBg, Pal.GreenSoft);
            UIKit.MakeText(c, "Your answers are saved", 34, Ok, FontStyle.Bold);
            UIKit.MakeText(c, "Thank you. The research team will see them in the study data.", 28, Ink);
            Btn(body, "Study questionnaires", () => { history.Clear(); forward.Clear(); current = null; Go(Home, false); Go(QuestionnairesPage); }, Bk.Primary, Theme.Primary, 34, 110);
            Btn(body, "Back to home", GoHome, Bk.Secondary, Theme.Neutral, 34, 110);
        }

        // ------------------------------------------------------------------ SPSS export (researcher tools)
        void SpssExportTools(Transform c)
        {
            UIKit.MakeText(c, Badges.Title("SPSS export", false), 28, Ink);
            UIKit.MakeText(c, "One row per participant with group, study phase, pre and post scores, best AR score and total time, plus a codebook.", 24, Sub);
            Btn(c, "Write SPSS file and codebook", () =>
            {
                try
                {
                    int n = SpssExport.Write();
                    GUIUtility.systemCopyBuffer = ResultsStore.SpssCsv + "\n" + ResultsStore.CodebookTxt;
                    Toast(string.Format(L10n.T("SPSS file written: {0} participants"), n));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[MgSO4] SPSS export: " + e.Message);
                    Haptics.Error();
                    Toast("Could not write the SPSS file");
                }
            }, Bk.Secondary, Theme.Neutral, 30, 100);
            UIKit.MakeText(c, "<size=22>" + ResultsStore.SpssCsv + "\n" + ResultsStore.CodebookTxt + "</size>", 22, Sub);
        }

        // ------------------------------------------------------------------ What's new
        class NewFeature { public string Title, What, Why, Value; public bool Beta, BedsideOnly; }

        static readonly NewFeature[] Features =
        {
            new NewFeature { Title = "Study phase: pilot or main study", Beta = false,
                What = "On the Participant page the researcher marks each phone user as Pilot or Main study. Every saved row in both data files now has a study_phase column. Files from older versions of the app are kept as MgSO4AR_sessions_v1.csv and MgSO4AR_scenario_steps_v1.csv, and their rows still show in My Results.",
                Why = "The proposal tests the tools on 20 pilot students who then stay out of the main study. Without a tag, their rows would mix with the main data.",
                Value = "The main analysis can filter on study_phase = 2 in one step, so no pilot data ends up in the paper's results." },
            new NewFeature { Title = "Self-efficacy and clinical reasoning questionnaires", Beta = true,
                What = "Tool II (Learning Self-Efficacy Scale, 12 statements) and Tool III (Clinical Reasoning Scale, 16 statements) are now forms in the app, each with a pre and a post version. Answers go from 1 (strongly disagree) to 5 (strongly agree). The app saves the total, the three L-SES subscale totals and every single answer. The wording is in a file the research team can edit without a new app version.",
                Why = "The trial measures self-efficacy and clinical reasoning before and after teaching, with the same tools for both groups. Paper forms take time to type in and can be lost.",
                Value = "Gives the data for H2 (self-efficacy) and H3 (clinical reasoning) next to the knowledge scores for H1, and nobody has to type answers in from paper. It stays Beta until the team confirms the item wording and the Arabic translation: the clinical reasoning statements are still placeholders." },
            new NewFeature { Title = "Pilot feedback", Beta = true,
                What = "Pilot students get a short form at the end: seven statements on clarity, applicability, how easy the screen is to read and whether the time was acceptable, how many minutes they think it took, and an optional comment. The app also measures the time from their first to their last saved activity.",
                Why = "The pilot study checks applicability, clarity, visibility and the time the tools need.",
                Value = "The pilot objectives can be reported with numbers, and the measured time can be compared with the time students report. Beta until the team reviews the statements." },
            new NewFeature { Title = "Control group protection", Beta = false,
                What = "When the group is Control, the AR simulation, the Learn topics, dose practice and the practice quiz are closed with a short note. Control students can still do the pre-test, the post-test and the questionnaires.",
                Why = "Control students get traditional teaching. If they could open the AR material, the two groups would no longer differ only in the teaching method.",
                Value = "Keeps contamination between groups low, which protects the comparison behind all three hypotheses." },
            new NewFeature { Title = "SPSS export with codebook", Beta = false,
                What = "In My Results, behind the researcher PIN, one button writes MgSO4AR_spss_wide.csv: one row per participant with group, study phase, knowledge pre and post percent, L-SES pre and post totals and subscales, CRS pre and post totals, best AR score and total time. It also writes MgSO4AR_codebook.txt with every variable and its coding (group 1 = AR Intervention, 2 = Control, 3 = Training).",
                Why = "The proposal analyses the data in SPSS 27 with paired and independent t-tests. The raw files have one row per session and need reshaping first.",
                Value = "The file opens in SPSS as it is, with a dot as decimal point on every phone, and the codebook gives the variable list for the methods section. A participant ID that starts like a formula is written safely." },
            new NewFeature { Title = "Screenshot and share", Beta = false, BedsideOnly = true,
                What = "A camera button at the top of every page and in the AR simulation saves a picture of the screen. On a phone it goes to the gallery in Pictures/MgSO4 AR and the share menu opens, so the student can send it by WhatsApp, email or any other app.",
                Why = "The research team asked for an easy way to keep and send what is on the screen, such as a result, a feedback message or a moment in the simulation.",
                Value = "Students can send their results or a debrief to the instructor, and the team can collect screens for the paper's figures and for reporting problems during the pilot." },
            new NewFeature { Title = "This page", Beta = false,
                What = "A list of what changed in the app, reachable from How to use and from Settings.",
                Why = "Students, instructors and the research team should know what the app now records.",
                Value = "Helps the team describe the app version used for the data in the paper." },
        };

        void WhatsNewPage()
        {
            SetTitle("What's new");
            UIKit.MakeText(body, "Features added for the randomized controlled trial. Beta means the research team still has to check the wording.", 26, Sub);
            foreach (var f in Features)
            {
                if (f.BedsideOnly && !ScreenShare.Available) continue;
                var c = Card(body, 30, 12);
                UIKit.MakeText(c, Badges.Title(f.Title, f.Beta), 32, Ink);
                UIKit.MakeText(c, f.What, 27, Ink);
                UIKit.MakeText(c, "<b>" + L10n.T("Why:") + "</b> " + L10n.T(f.Why), 26, Ink);
                UIKit.MakeText(c, "<b>" + L10n.T("For the study:") + "</b> " + L10n.T(f.Value), 26, Sub);
            }
        }

        // ------------------------------------------------------------------ one-time "new in this version" panel
        const string SeenVersionKey = "whatsnew_seen_version";

        /// <summary>Once per app version, on the first start after an update: a short panel with the
        /// titles of the new features, a link to the full What's new page and a close button.</summary>
        void MaybeShowVersionPanel()
        {
            string ver = Application.version;
            if (PlayerPrefs.GetString(SeenVersionKey, "") == ver) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0 || SelfTest.Running) return;
            if (overlay != null) return;

            Action close = () =>
            {
                PlayerPrefs.SetString(SeenVersionKey, ver);
                PlayerPrefs.Save();
                CloseOverlay();
            };

            var dim = UIKit.MakeImage(canvas.transform, new Color(0f, 0f, 0f, 0.55f), false, "VersionPanel");
            overlay = dim.gameObject;
            UIKit.Stretch(dim.rectTransform);
            dim.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;     // blocks taps behind the panel

            var holder = UIKit.NewRect("Holder", dim.rectTransform);
            holder.anchorMin = new Vector2(0.06f, 0.5f); holder.anchorMax = new Vector2(0.94f, 0.5f);
            holder.pivot = new Vector2(0.5f, 0.5f); holder.sizeDelta = Vector2.zero;
            UIKit.VStack(holder, 0, 0);
            holder.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var c = Card(holder, 36, 16);
            UIKit.MakeText(c, "<b>" + string.Format(L10n.T("New in version {0}"), ver) + "</b>", 36, Ink);
            UIKit.MakeText(c, "This version adds tools for the research study. You see this once.", 26, Sub);
            var rel = ReleaseNotes.Current;      // Core/ReleaseNotes.cs: the same list as Settings > Update history
            if (rel != null)
                foreach (var n in rel.Notes)
                    if (n.Kind == ReleaseNotes.Kind.Added && n.Visible) UIKit.MakeText(c, "•  " + L10n.T(n.Text), 26, Ink);
            Btn(c, "See the update history", () => { close(); Go(UpdateHistoryPage); }, Bk.Secondary, Theme.Neutral, 30, 100);
            Btn(c, "Got it", close, Bk.Primary, Theme.Primary, 32, 104);
            MenuMotion.FadeIn(holder, 0.1f, 0.25f);
        }

        /// <summary>Button that opens What's new (Settings, How to use, Home).</summary>
        void WhatsNewButton(Transform parent) =>
            Btn(parent, "What's new", () => Go(WhatsNewPage), Bk.Secondary, Theme.Neutral, 32, 100);
    }
}
#endif
