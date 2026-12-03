#if MGSO4_READY
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace MgSO4AR.Tests
{
    /// <summary>L-SES and CRS scoring, the details string saved per questionnaire, and the SPSS wide export.</summary>
    public class StudyInstrumentsTests
    {
        static Instrument Lses => StudyInstruments.Get(StudyInstruments.SelfEfficacy);
        static Instrument Crs => StudyInstruments.Get(StudyInstruments.Reasoning);

        static int[] Fill(int count, int value) => Enumerable.Repeat(value, count).ToArray();

        [Test]
        public void Lses_Has12Items_OnA1To5Scale_SoTotalsRange12To60()
        {
            Assert.That(Lses.ItemCount, Is.EqualTo(12));
            Assert.That(Lses.scale_min, Is.EqualTo(1));
            Assert.That(Lses.scale_max, Is.EqualTo(5));
            Assert.That(Lses.MinTotal, Is.EqualTo(12));
            Assert.That(Lses.MaxTotal, Is.EqualTo(60));
        }

        [Test]
        public void Crs_Has16Items_OnA1To5Scale_SoTotalsRange16To80()
        {
            Assert.That(Crs.ItemCount, Is.EqualTo(16));
            Assert.That(Crs.MinTotal, Is.EqualTo(16));
            Assert.That(Crs.MaxTotal, Is.EqualTo(80));
        }

        [Test]
        public void Lses_SubscalesAreCognitiveAffectivePsychomotor_FourItemsEach()
        {
            Assert.That(Lses.subscales.Select(s => s.id), Is.EqualTo(new[] { "cognitive", "affective", "psychomotor" }));
            foreach (var s in Lses.subscales)
                Assert.That(Lses.items.Count(i => i.subscale == s.id), Is.EqualTo(4), s.id);
            Assert.That(Lses.items.Select(i => i.n), Is.EqualTo(Enumerable.Range(1, 12)), "items numbered 1..12 in order");
        }

        [TestCase(StudyInstruments.SelfEfficacy, 1, 12)]
        [TestCase(StudyInstruments.SelfEfficacy, 5, 60)]
        [TestCase(StudyInstruments.Reasoning, 1, 16)]
        [TestCase(StudyInstruments.Reasoning, 5, 80)]
        public void Details_LowestAndHighestAnswers_GiveTheScaleBounds(string id, int answer, int expectedTotal)
        {
            var ins = StudyInstruments.Get(id);
            Assert.That(Total(ins, Fill(ins.ItemCount, answer)), Is.EqualTo(expectedTotal));
        }

        [Test]
        public void Details_MatchesTheDocumentedFormat()
        {
            var answers = new[] { 1, 2, 3, 4, 5, 5, 5, 5, 1, 1, 1, 1 };
            string details = StudyInstruments.Details(Lses, answers, out int total);

            string expected = "i1=1;i2=2;i3=3;i4=4;i5=5;i6=5;i7=5;i8=5;i9=1;i10=1;i11=1;i12=1;" +
                              "cognitive=10;affective=20;psychomotor=4;unverified=" + Lses.Unverified + ";form=" + StudyInstruments.Version;
            Assert.That(details, Is.EqualTo(expected));
            Assert.That(total, Is.EqualTo(34));
        }

        [Test]
        public void Details_SubscaleTotalsAddUpToTheTotal()
        {
            var answers = new[] { 2, 4, 1, 3, 5, 2, 4, 1, 3, 5, 2, 4, 1, 3, 5, 2 };
            string details = StudyInstruments.Details(Crs, answers, out int total);

            int sum = Crs.subscales.Sum(s => int.Parse(StudyInstruments.DetailValue(details, s.id)));
            Assert.That(sum, Is.EqualTo(total));
            Assert.That(total, Is.EqualTo(answers.Sum()));
            Assert.That(StudyInstruments.DetailValue(details, "awareness"), Is.EqualTo("10"));      // items 1-4: 2+4+1+3
            Assert.That(StudyInstruments.DetailValue(details, "evaluation"), Is.EqualTo("11"));     // items 13-16: 1+3+5+2
        }

        [Test]
        public void Details_UnansweredItemIsEmpty_AndNotCounted()
        {
            var answers = Fill(12, 3);
            answers[2] = 0;
            string details = StudyInstruments.Details(Lses, answers, out int total);

            Assert.That(details, Does.StartWith("i1=3;i2=3;i3=;i4=3;"));
            Assert.That(total, Is.EqualTo(33));
            Assert.That(StudyInstruments.DetailValue(details, "cognitive"), Is.EqualTo("9"));
        }

        [TestCase("i1=4;cognitive=15;form=2026-11-30", "cognitive", "15")]
        [TestCase("i1=4; cognitive = 15 ;form=x", "cognitive", "15")]
        [TestCase("i1=4;cognitive=15", "affective", null)]
        [TestCase("", "cognitive", null)]
        [TestCase(null, "cognitive", null)]
        public void DetailValue_ReadsKeyValuePairs(string details, string key, string expected)
        {
            Assert.That(StudyInstruments.DetailValue(details, key), Is.EqualTo(expected));
        }

        [Test]
        public void ActivityNames_MatchWhatTheExportAndChecklistLookFor()
        {
            Assert.That(Lses.ActivityFor(StudyInstruments.Pre), Is.EqualTo("Self-efficacy Pre"));
            Assert.That(Lses.ActivityFor(StudyInstruments.Post), Is.EqualTo("Self-efficacy Post"));
            Assert.That(Crs.ActivityFor(StudyInstruments.Pre), Is.EqualTo("Clinical reasoning Pre"));
            Assert.That(Crs.ActivityFor(StudyInstruments.Post), Is.EqualTo("Clinical reasoning Post"));
            Assert.That(StudyProgress.TaskFor("Self-efficacy Pre"), Is.EqualTo(StudyProgress.SelfEffPre));
            Assert.That(StudyProgress.TaskFor("Clinical reasoning Post"), Is.EqualTo(StudyProgress.ReasonPost));
        }

        // ---------------------------------------------------------------- SPSS codes

        [TestCase("AR Intervention", 1)]
        [TestCase("Control", 2)]
        [TestCase("Training", 3)]
        [TestCase("'Control", 2)]
        [TestCase(" Control ", 2)]
        [TestCase("Other", 9)]
        [TestCase("", 9)]
        [TestCase(null, 9)]
        public void GroupCode_MapsGroupsToCodebookNumbers(string group, int code)
        {
            Assert.That(SpssExport.GroupCode(group), Is.EqualTo(code));
        }

        [TestCase("Pilot", 1)]
        [TestCase("Main study", 2)]
        [TestCase("", 9)]
        [TestCase(null, 9)]
        [TestCase("main study", 9)]
        public void PhaseCode_MapsPhasesToCodebookNumbers(string phase, int code)
        {
            Assert.That(SpssExport.PhaseCode(phase), Is.EqualTo(code));
        }

        // ---------------------------------------------------------------- SPSS wide file

        static readonly string[] SpssColumns =
        {
            "participant_id", "group", "study_phase", "know_pre_pct", "know_post_pct",
            "lses_pre_total", "lses_pre_cog", "lses_pre_aff", "lses_pre_psy",
            "lses_post_total", "lses_post_cog", "lses_post_aff", "lses_post_psy",
            "crs_pre_total", "crs_post_total", "ar_best_pct", "ar_sessions", "total_time_min", "n_sessions",
            "first_session", "last_session",
        };

        [Test]
        public void SpssExport_WritesOneRowPerParticipant_UsingTheFirstAttemptOfEachTest()
        {
            using (new TempResultsFolder())
            {
                const string id = "UT-P1", g = "AR Intervention", main = "Main study";
                Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeader,
                    Csv.SessionRow("2026-11-01 09:00:00", "a1", id, g, main, "Knowledge Pre-test", 10, 20, 600, "answers=AB"),
                    Csv.SessionRow("2026-11-01 09:10:00", "a2", id, g, main, "Self-efficacy Pre", 34, 60, 120, "i1=1;cognitive=10;affective=20;psychomotor=4;unverified=0;form=x"),
                    Csv.SessionRow("2026-11-01 09:15:00", "a3", id, g, main, "Clinical reasoning Pre", 48, 80, 180, "awareness=12"),
                    Csv.SessionRow("2026-11-01 09:20:00", "a4", id, g, main, "Knowledge Pre-test", 19, 20, 300, "answers=CD"),
                    Csv.SessionRow("2026-11-02 10:00:00", "a5", id, g, main, "AR Scenario", 60, 100, 900, "Noticing 30/40"),
                    Csv.SessionRow("2026-11-03 10:00:00", "a6", id, g, main, "AR Scenario", 85, 100, 840, "Noticing 40/40"),
                    Csv.SessionRow("2026-11-04 10:00:00", "a7", id, g, main, "Knowledge Post-test", 16, 20, 500, ""),
                    Csv.SessionRow("2026-11-04 10:10:00", "a8", id, g, main, "Self-efficacy Post", 50, 60, 100, "cognitive=17;affective=16;psychomotor=17"),
                    Csv.SessionRow("2026-11-04 10:15:00", "a9", id, g, main, "Clinical reasoning Post", 70, 80, 200, ""),
                    Csv.SessionRow("2026-11-05 08:00:00", "a10", id, g, main, "Self-efficacy Post", 30, 60, 60, "cognitive=5;affective=5;psychomotor=20"),
                    Csv.SessionRow("2026-11-05 08:30:00", "guest", "", "Training", main, "Knowledge Practice", 1, 20, 60, ""),
                    Csv.SessionRow("2026-11-06 08:00:00", "b1", "=X1", "Control", "Pilot", "Knowledge Pre-test", 5, 20, 90, ""));

                int n = SpssExport.Write();

                Assert.That(n, Is.EqualTo(2), "guest rows (no ID) are left out");
                Assert.That(File.Exists(ResultsStore.CodebookTxt));
                Assert.That(ResultsStore.ParseCsvLine(File.ReadAllLines(ResultsStore.SpssCsv)[0]), Is.EqualTo(SpssColumns));

                var rows = Csv.Read(ResultsStore.SpssCsv);
                Assert.That(rows.Count, Is.EqualTo(2));
                var p = rows.Single(r => r["participant_id"] == id);
                var expected = new Dictionary<string, string>
                {
                    { "group", "1" }, { "study_phase", "2" },
                    { "know_pre_pct", "50" }, { "know_post_pct", "80" },
                    { "lses_pre_total", "34" }, { "lses_pre_cog", "10" }, { "lses_pre_aff", "20" }, { "lses_pre_psy", "4" },
                    { "lses_post_total", "50" }, { "lses_post_cog", "17" }, { "lses_post_aff", "16" }, { "lses_post_psy", "17" },
                    { "crs_pre_total", "48" }, { "crs_post_total", "70" },
                    { "ar_best_pct", "85" }, { "ar_sessions", "2" },
                    { "total_time_min", "63.3" }, { "n_sessions", "10" },
                    { "first_session", "2026-11-01 09:00:00" }, { "last_session", "2026-11-05 08:00:00" },
                };
                var wrong = expected.Where(kv => p[kv.Key] != kv.Value).Select(kv => kv.Key + ": expected " + kv.Value + ", was " + p[kv.Key]).ToList();
                Assert.That(wrong, Is.Empty);

                var q = rows.Single(r => r["participant_id"] == "'=X1");
                Assert.That(q["group"], Is.EqualTo("2"));
                Assert.That(q["study_phase"], Is.EqualTo("1"));
                Assert.That(q["know_pre_pct"], Is.EqualTo("25"));
                Assert.That(q["know_post_pct"], Is.EqualTo(""), "missing test = empty cell (SPSS system-missing)");
                Assert.That(q["lses_pre_total"], Is.EqualTo(""));
                Assert.That(q["ar_best_pct"], Is.EqualTo(""));
                Assert.That(q["ar_sessions"], Is.EqualTo("0"));
            }
        }

        [Test]
        public void Codebook_DocumentsEveryExportedVariable_AndTheScaleRanges()
        {
            using (new TempResultsFolder())
            {
                Csv.Write(ResultsStore.SessionsCsv, Csv.SessionHeader,
                    Csv.SessionRow("2026-11-01 09:00:00", "a1", "UT-P1", "Control", "Main study", "Knowledge Pre-test", 10, 20, 600, ""));
                SpssExport.Write();
                string book = File.ReadAllText(ResultsStore.CodebookTxt);

                foreach (var c in SpssColumns) Assert.That(book, Does.Contain("\n" + c + " "), c);
                Assert.That(book, Does.Contain("range 12-60"));
                Assert.That(book, Does.Contain("range 16-80"));
                Assert.That(book, Does.Contain("1 = AR Intervention, 2 = Control, 3 = Training"));
            }
        }

        static int Total(Instrument ins, int[] answers)
        {
            StudyInstruments.Details(ins, answers, out int total);
            return total;
        }
    }
}
#endif
