#if MGSO4_READY
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace MgSO4AR.Tests
{
    /// <summary>The CSV files that hold the research data: formula guard, quoting, old headers, culture.</summary>
    public class ResultsStoreTests
    {
        TempResultsFolder dir;
        PrefsSnapshot prefs;

        [SetUp]
        public void SetUp()
        {
            dir = new TempResultsFolder();
            prefs = new PrefsSnapshot("participant_id", "participant_group", "study_phase");
        }

        [TearDown]
        public void TearDown()
        {
            prefs.Dispose();
            dir.Dispose();
        }

        // ---------------------------------------------------------------- formula guard (CSV injection)

        [TestCase("=1+1", "'=1+1")]
        [TestCase("+20", "'+20")]
        [TestCase("-12", "'-12")]
        [TestCase("@SUM(A1)", "'@SUM(A1)")]
        [TestCase("\tP01", "'\tP01")]
        [TestCase("\rP01", "\"'\rP01\"")]
        public void EscTyped_PrefixesApostrophe_WhenValueStartsLikeAFormula(string typed, string expected)
        {
            Assert.That(ResultsStore.EscTyped(typed), Is.EqualTo(expected));
        }

        [TestCase("P01", "P01")]
        [TestCase("AR Intervention", "AR Intervention")]
        [TestCase("A-1", "A-1")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void EscTyped_LeavesOrdinaryValuesUnchanged(string typed, string expected)
        {
            Assert.That(ResultsStore.EscTyped(typed), Is.EqualTo(expected));
        }

        [Test]
        public void EscTyped_GuardsAndQuotes_WhenFormulaContainsComma()
        {
            Assert.That(ResultsStore.EscTyped("=HYPERLINK(\"x\",1)"), Is.EqualTo("\"'=HYPERLINK(\"\"x\"\",1)\""));
        }

        [Test]
        public void LoadSessions_RemovesTheGuard_SoTypedIdsRoundTrip()
        {
            Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeader,
                Csv.SessionRow("2026-11-30 10:00:00", "s1", "=CMD", "+Group", "Main study", "Dose Practice", 5, 10, 60, ""),
                Csv.SessionRow("2026-11-30 10:01:00", "s2", "-12", "@G", "Main study", "Dose Practice", 5, 10, 60, ""),
                Csv.SessionRow("2026-11-30 10:02:00", "s3", "\tT", "Control", "Main study", "Dose Practice", 5, 10, 60, ""));

            var rows = ResultsStore.LoadSessions();

            Assert.That(rows.Select(r => r.ParticipantId), Is.EqualTo(new[] { "=CMD", "-12", "\tT" }));
            Assert.That(rows.Select(r => r.Group), Is.EqualTo(new[] { "+Group", "@G", "Control" }));
        }

        [Test]
        public void LoadSessions_KeepsALeadingApostrophe_ThatIsNotAGuard()
        {
            Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeader,
                Csv.SessionRow("2026-11-30 10:00:00", "s1", "'A7", "Control", "Main study", "Dose Practice", 5, 10, 60, ""));

            Assert.That(ResultsStore.LoadSessions()[0].ParticipantId, Is.EqualTo("'A7"));
        }

        // ---------------------------------------------------------------- quoting

        [TestCase("plain", "plain")]
        [TestCase("a,b", "\"a,b\"")]
        [TestCase("say \"hi\"", "\"say \"\"hi\"\"\"")]
        [TestCase("line1\nline2", "\"line1\nline2\"")]
        [TestCase("cr\rhere", "\"cr\rhere\"")]
        public void Esc_QuotesCommasQuotesAndLineBreaks(string value, string expected)
        {
            Assert.That(ResultsStore.Esc(value), Is.EqualTo(expected));
        }

        [TestCase("a,b")]
        [TestCase("say \"hi\", then go")]
        [TestCase("line1\nline2")]
        [TestCase("")]
        [TestCase("Noticing 30/40; Interpreting 20/30")]
        public void ParseCsvLine_ReadsBackWhatEscWrote(string value)
        {
            string line = string.Join(",", ResultsStore.Esc("first"), ResultsStore.Esc(value), ResultsStore.Esc("last"));
            Assert.That(ResultsStore.ParseCsvLine(line), Is.EqualTo(new[] { "first", value, "last" }));
        }

        // ---------------------------------------------------------------- old (v1) and new headers

        [Test]
        public void LoadSessions_ReadsVersion1AndVersion2Files_ByColumnName()
        {
            string v1 = Path.Combine(ResultsStore.Folder, "MgSO4AR_sessions_v1.csv");
            Csv.Write(v1, Csv.SessionHeaderV1,
                "2026-11-19 09:00:00,old1,P01,AR Intervention,Knowledge Pre-test,-,10,20,50,300,answers=AB");
            File.SetLastWriteTimeUtc(v1, new System.DateTime(2026, 11, 19, 9, 0, 0, System.DateTimeKind.Utc));
            Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeader,
                Csv.SessionRow("2026-11-30 10:00:00", "new1", "P01", "AR Intervention", "Pilot", "Knowledge Post-test", 18, 20, 420, "answers=CD"));

            var rows = ResultsStore.LoadSessions();

            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows[0].SessionId, Is.EqualTo("old1"), "version 1 rows come first (older file)");
            Assert.That(rows[0].Activity, Is.EqualTo("Knowledge Pre-test"));
            Assert.That(rows[0].StudyPhase, Is.EqualTo(""), "version 1 had no study_phase");
            Assert.That(rows[0].Score, Is.EqualTo(10f));
            Assert.That(rows[0].MaxScore, Is.EqualTo(20f));
            Assert.That(rows[0].Details, Is.EqualTo("answers=AB"));
            Assert.That(rows[1].SessionId, Is.EqualTo("new1"));
            Assert.That(rows[1].StudyPhase, Is.EqualTo("Pilot"));
            Assert.That(rows[1].Activity, Is.EqualTo("Knowledge Post-test"));
            Assert.That(rows[1].DurationSec, Is.EqualTo(420f));
        }

        [Test]
        public void Save_RenamesAVersion1File_AndStartsANewFileWithTheCurrentHeader()
        {
            Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeaderV1,
                "2026-11-19 09:00:00,old1,P01,Control,Dose Practice,-,1,2,50,30,");
            SetParticipant("UT-0001", "Control", Participant.PhaseMain);

            ResultsStore.Save(new SessionRecord { SessionId = "new1", Activity = "Unit test", Mode = "-", Score = 3, MaxScore = 4, DurationSec = 5 });

            string v1 = Path.Combine(ResultsStore.Folder, "MgSO4AR_sessions_v1.csv");
            Assert.That(File.Exists(v1), "old file kept as *_v1.csv");
            Assert.That(File.ReadAllLines(v1)[0], Is.EqualTo(Csv.SessionHeaderV1));
            Assert.That(File.ReadAllLines(ResultsStore.SessionsCsv)[0], Is.EqualTo(Csv.SessionHeader));
            Assert.That(ResultsStore.LoadSessions().Select(r => r.SessionId), Is.EquivalentTo(new[] { "old1", "new1" }));
        }

        [Test]
        public void Save_NeverOverwritesAnEarlierRenamedFile()
        {
            string v1 = Path.Combine(ResultsStore.Folder, "MgSO4AR_sessions_v1.csv");
            Csv.Write(v1, Csv.SessionHeaderV1, "2026-11-01 09:00:00,first,P01,Control,Dose Practice,-,1,2,50,30,");
            Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeaderV1, "2026-11-19 09:00:00,second,P01,Control,Dose Practice,-,1,2,50,30,");
            SetParticipant("UT-0001", "Control", Participant.PhaseMain);

            ResultsStore.Save(new SessionRecord { SessionId = "third", Activity = "Unit test", Mode = "-", Score = 1, MaxScore = 1 });

            Assert.That(File.ReadAllText(v1), Does.Contain("first"));
            string v1b = Path.Combine(ResultsStore.Folder, "MgSO4AR_sessions_v1-2.csv");
            Assert.That(File.Exists(v1b), "second old file kept as *_v1-2.csv");
            Assert.That(File.ReadAllText(v1b), Does.Contain("second"));
            Assert.That(ResultsStore.LoadSessions().Select(r => r.SessionId), Is.EquivalentTo(new[] { "first", "second", "third" }));
        }

        [Test]
        public void Save_WritesGuardedParticipantAndGroup_AndStepRowsWithHintFlag()
        {
            SetParticipant("-P9", "Control", Participant.PhasePilot);
            var steps = new List<StepRecord>
            {
                new StepRecord { StepId = "S15", Phase = ScenarioData.Interpreting, Title = "Interpret the findings", Points = 5, MaxPoints = 10, Attempts = 2, FirstTryCorrect = false, Seconds = 42, Hint = true },
            };

            ResultsStore.Save(new SessionRecord { SessionId = "g1", Activity = "Unit test", Mode = "-", Score = 5, MaxScore = 10, DurationSec = 42 }, steps);

            var raw = Csv.Read(ResultsStore.SessionsCsv).Single();
            Assert.That(raw["participant_id"], Is.EqualTo("'-P9"), "typed ID is guarded in the file");
            Assert.That(raw["study_phase"], Is.EqualTo(Participant.PhasePilot));
            Assert.That(raw["mode"], Is.EqualTo("-"), "app value is not guarded");
            Assert.That(ResultsStore.LoadSessions().Single().ParticipantId, Is.EqualTo("-P9"));

            var step = Csv.Read(ResultsStore.StepsCsv).Single();
            Assert.That(step["title"], Is.EqualTo("Interpret the findings;hint=1"));
            Assert.That(step["first_try_correct"], Is.EqualTo("0"));
            Assert.That(step["attempts"], Is.EqualTo("2"));
        }

        // ---------------------------------------------------------------- culture

        [Test]
        public void Save_WritesDecimalPointAndGregorianTimestamp_UnderADecimalCommaCulture()
        {
            SetParticipant("UT-0001", "Control", Participant.PhaseMain);
            using (new CultureScope("de-DE"))
                ResultsStore.Save(new SessionRecord { SessionId = "c1", Activity = "Unit test", Mode = "-", Score = 7.5f, MaxScore = 10, DurationSec = 61.4f });

            var raw = Csv.Read(ResultsStore.SessionsCsv).Single();
            Assert.That(raw["score"], Is.EqualTo("7.5"));
            Assert.That(raw["percent"], Is.EqualTo("75"));
            Assert.That(raw["duration_sec"], Is.EqualTo("61"));
            Assert.That(raw["timestamp"], Does.Match(@"^20\d\d-\d\d-\d\d \d\d:\d\d:\d\d$"));
        }

        [Test]
        public void Save_WritesGregorianDates_UnderAnArabicSaudiCulture()
        {
            CultureInfo arSa;
            try { arSa = new CultureInfo("ar-SA"); }
            catch (CultureNotFoundException) { Assert.Ignore("ar-SA culture is not available in this runtime"); return; }
            SetParticipant("UT-0001", "Control", Participant.PhaseMain);
            string newId;
            using (new CultureScope(arSa.Name))
            {
                ResultsStore.Save(new SessionRecord { SessionId = "c2", Activity = "Unit test", Mode = "-", Score = 1, MaxScore = 2 });
                newId = ResultsStore.NewSessionId();
            }

            var raw = Csv.Read(ResultsStore.SessionsCsv).Single();
            Assert.That(raw["timestamp"], Does.Match(@"^20\d\d-\d\d-\d\d \d\d:\d\d:\d\d$"), "a Hijri year (14xx) would break sorting and SPSS");
            Assert.That(Regex.IsMatch(newId, @"^20\d{6}-\d{6}-\d{4}$"), Is.True, newId);
        }

        [Test]
        public void LoadSessionsAndSteps_ParseDecimalPoint_UnderADecimalCommaCulture()
        {
            Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeader,
                "2026-11-30 10:00:00,s1,P01,Control,Main study,AR Scenario,-,72.5,100,72.5,90.5,");
            Csv.Write(ResultsStore.StepsCsv, Csv.StepHeader,
                "2026-11-30 10:00:00,s1,P01,Control,Main study,S05,Responding,Calculate,7.5,10,2,0,12.5");

            List<SessionRecord> rows;
            Dictionary<string, List<StepRecord>> steps;
            using (new CultureScope("de-DE"))
            {
                rows = ResultsStore.LoadSessions();
                steps = ResultsStore.LoadSteps();
            }

            Assert.That(rows.Single().Score, Is.EqualTo(72.5f));
            Assert.That(rows.Single().DurationSec, Is.EqualTo(90.5f));
            var s = steps["s1"].Single();
            Assert.That(s.Points, Is.EqualTo(7.5f));
            Assert.That(s.MaxPoints, Is.EqualTo(10f));
            Assert.That(s.Seconds, Is.EqualTo(12.5f));
            Assert.That(s.Attempts, Is.EqualTo(2));
            Assert.That(s.FirstTryCorrect, Is.False);
        }

        static void SetParticipant(string id, string group, string phase)
        {
            Participant.Id = id;
            Participant.Group = group;
            Participant.Phase = phase;
        }
    }
}
#endif
