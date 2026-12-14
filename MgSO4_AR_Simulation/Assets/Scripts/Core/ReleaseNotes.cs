#if MGSO4_READY
namespace MgSO4AR
{
    /// <summary>
    /// Update history of the app: one list for the Settings page "Update history", the one-time panel
    /// after an update and the release notes. Add a new Release at the top for each version, and its
    /// Arabic text in Assets/Resources/Localization/updates.json. The newest entry must match
    /// MgSO4Builder.AppVersion (Application.version).
    /// </summary>
    public static class ReleaseNotes
    {
        public enum Kind { Added, Changed, Fixed, Removed }

        /// <summary>Who sees a note: everyone, only the new app (not the Classic app), or only the Bedside design.</summary>
        public enum Only { None, NewApp, Bedside }

        public class Note
        {
            public readonly Kind Kind; public readonly string Text; public readonly Only Only;
            public Note(Kind kind, string text, Only only = Only.None) { Kind = kind; Text = text; Only = only; }
            public bool Visible => Only == Only.None || (Only == Only.NewApp ? AppSettings.CanSwitchDesign : ScreenShare.Available);
        }

        public class Release
        {
            public readonly string Version, Date; public readonly Note[] Notes;
            public Release(string version, string date, Note[] notes) { Version = version; Date = date; Notes = notes; }
        }

        /// <summary>Newest first.</summary>
        public static readonly Release[] All =
        {
            new Release("2.0.2", "2026-12-14", new[]
            {
                new Note(Kind.Changed, "The Knowledge test is hidden from the Home screen of the new-design app. The Classic app still shows it.", Only.None),
            }),
            new Release("2.0.1", "2026-12-03", new[]
            {
                new Note(Kind.Changed, "The AR simulation code is split into smaller parts, one job each. The app works the same.", Only.None),
                new Note(Kind.Added, "155 automatic unit tests for the results files, the questionnaires, progress analysis, the Study guide, Arabic text and the scenario data.", Only.None),
            }),
            new Release("2.0.0", "2026-11-30", new[]
            {
                new Note(Kind.Added, "Study questionnaires: the Learning Self-Efficacy Scale (12 statements) and the Clinical Reasoning Scale (16 statements), before and after (Beta).", Only.None),
                new Note(Kind.Added, "Pilot feedback form for pilot students (Beta).", Only.None),
                new Note(Kind.Added, "Study phase (Pilot or Main study) on the Participant page and in the data files.", Only.None),
                new Note(Kind.Added, "Control group lock: the AR simulation, lessons and practice are closed for the control group.", Only.None),
                new Note(Kind.Added, "SPSS export with a codebook, for the research team.", Only.None),
                new Note(Kind.Added, "What's new page that explains each research feature and why it was added.", Only.None),
                new Note(Kind.Added, "Screenshot and share button on every page and in the AR simulation.", Only.Bedside),
                new Note(Kind.Added, "My progress: a score trend for each test and the scenario, every saved attempt, and for each attempt what went well and what to work on, with a link to the Learn topic to review. Show suggestions in Settings turns the suggestions off.", Only.None),
                new Note(Kind.Added, "Study guide: type a question and see the matching passages from Learn, the scenario feedback and How to use, each with its source. It works offline and is off during the pre-test and post-test.", Only.None),
                new Note(Kind.Added, "Hint button in the AR scenario that gives the principle behind a step without the answer. Hints you open are saved with your results, and Settings can hide the button.", Only.None),
                new Note(Kind.Added, "Update history in Settings, and this panel once after each update.", Only.None),
                new Note(Kind.Changed, "New fonts: IBM Plex Sans for English and IBM Plex Sans Arabic for Arabic.", Only.None),
                new Note(Kind.Changed, "Researcher PIN: 5 wrong tries lock it for 30 seconds, and the default PIN must be changed on first use.", Only.None),
                new Note(Kind.Changed, "Participant IDs accept letters, digits, \"-\" and \"_\" and are saved in capitals.", Only.None),
                new Note(Kind.Changed, "Data files have a new study_phase column. Files from older versions are kept as *_v1.csv.", Only.None),
                new Note(Kind.Changed, "Layout: one margin for every card, Arabic screens mirrored correctly, larger labels in the 3D scene.", Only.None),
                new Note(Kind.Fixed, "Slider knobs, switches and chips are no longer stretched.", Only.None),
                new Note(Kind.Fixed, "Arabic words no longer run together, and page titles no longer sit next to the icons.", Only.None),
                new Note(Kind.Fixed, "Scenario: a second tap after a wrong answer, an empty multi-select answer, a seizure timer that changed the next step's vitals, and overlapping reflex tests.", Only.None),
                new Note(Kind.Fixed, "If the camera is refused or missing, the simulation opens in 3D instead of a black screen.", Only.None),
                new Note(Kind.Fixed, "Pump and monitor numbers use a dot as decimal point in every language.", Only.None),
                new Note(Kind.Fixed, "A results file left empty after a crash gets its header again.", Only.None),
                new Note(Kind.Removed, "The Inter font, replaced by IBM Plex.", Only.None),
            }),
            new Release("1.1.3", "2026-11-28", new[]
            {
                new Note(Kind.Fixed, "Answer options are shuffled in each session, so the correct answer is no longer usually the first one.", Only.None),
                new Note(Kind.Fixed, "Results: a backup when results are deleted, guests see only their own rows, Gregorian dates on Arabic phones, and no double scoring in the practice quiz.", Only.None),
                new Note(Kind.Fixed, "Settings are saved once when a slider is released, so the sliders no longer stutter.", Only.None),
                new Note(Kind.Fixed, "Arabic text uses a clear system font on Windows and Android, and the slider knob is round.", Only.None),
            }),
            new Release("1.1.2", "2026-11-28", new[]
            {
                new Note(Kind.Fixed, "The AR mode button and the toxicity heading stay on one line in Arabic.", Only.None),
                new Note(Kind.Fixed, "Participant IDs and groups are written safely to the CSV files, so a spreadsheet cannot read them as formulas.", Only.None),
            }),
            new Release("1.1.1", "2026-11-28", new[]
            {
                new Note(Kind.Fixed, "The Exit full screen button is easy to read on any background.", Only.None),
                new Note(Kind.Fixed, "Arabic labels keep their line wrapping.", Only.None),
            }),
            new Release("1.1.0", "2026-11-28", new[]
            {
                new Note(Kind.Added, "Bedside design, with a Settings switch back to the Classic design.", Only.NewApp),
                new Note(Kind.Added, "Classic app as a separate install with the original design.", Only.None),
                new Note(Kind.Added, "Settings page: language, appearance (light, dark, auto), text size, sounds and haptics with strength sliders, speed, AR mode, labels, reduce motion, keep screen on and reset.", Only.None),
                new Note(Kind.Added, "Arabic language for the whole app.", Only.None),
                new Note(Kind.Added, "Soft click sounds on buttons.", Only.None),
                new Note(Kind.Added, "Full-screen mode for the AR view.", Only.None),
                new Note(Kind.Added, "Nine new scenario steps from the clinical checklist (31 steps in total).", Only.None),
                new Note(Kind.Added, "Case briefing, study checklist with completion times, and a researcher PIN for the results tools.", Only.None),
                new Note(Kind.Changed, "The AR Clinical Simulation tile comes after the Knowledge Test.", Only.None),
                new Note(Kind.Changed, "The simulation waits for Next and has a Replay button and a slow pace option.", Only.None),
                new Note(Kind.Changed, "Results and How to use pages rewritten, with plainer text across the app.", Only.None),
                new Note(Kind.Fixed, "The orange line in the toxicity explorer no longer shakes.", Only.None),
                new Note(Kind.Fixed, "The demo video ends with a closing card instead of stopping abruptly.", Only.None),
            }),
            new Release("1.0.0", "2026-11-19", new[]
            {
                new Note(Kind.Added, "First release: a 22-step AR clinical scenario with live vital signs on a 3D bedside.", Only.None),
                new Note(Kind.Added, "Toxicity explorer and patellar reflex test.", Only.None),
                new Note(Kind.Added, "Learn (10 topics), dose calculation practice and the knowledge test (pre-test, post-test, practice).", Only.None),
                new Note(Kind.Added, "Results saved as CSV files for SPSS, with participant ID and group.", Only.None),
                new Note(Kind.Added, "Surface AR (ARCore), printed marker (Vuforia) and a 3D view for phones without AR.", Only.None),
            }),
        };

        /// <summary>The entry for the running version (null when the list has none).</summary>
        public static Release Current
        {
            get
            {
                foreach (var r in All) if (r.Version == UnityEngine.Application.version) return r;
                return null;
            }
        }

        public static string KindLabel(Kind k) =>
            k == Kind.Added ? "Added" : k == Kind.Changed ? "Changed" : k == Kind.Fixed ? "Fixed" : "Removed";
    }
}
#endif
