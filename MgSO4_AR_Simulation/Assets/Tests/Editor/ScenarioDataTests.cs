#if MGSO4_READY
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MgSO4AR.Tests
{
    /// <summary>The clinical scenario "Mrs. Amal": structure every saved step row depends on.</summary>
    public class ScenarioDataTests
    {
        static ScenarioStep[] Steps => ScenarioData.Build();

        static IEnumerable<ScenarioStep> Scored => Steps.Where(s => s.Kind != StepKind.Info);

        static readonly string[] TannerPhases = { ScenarioData.Noticing, ScenarioData.Interpreting, ScenarioData.Responding, ScenarioData.Reflecting };

        [Test]
        public void Scenario_Has31Steps()
        {
            Assert.That(Steps.Length, Is.EqualTo(31));
        }

        [Test]
        public void StepIds_AreUniqueAndNotEmpty()
        {
            var ids = Steps.Select(s => s.Id).ToList();
            Assert.That(ids, Has.None.Null.And.None.Empty);
            Assert.That(ids, Is.Unique);
        }

        [Test]
        public void OnlyTheBriefingIsUnscored_AndEveryOtherStepHasATannerPhase()
        {
            var info = Steps.Where(s => s.Kind == StepKind.Info).ToList();
            Assert.That(info.Select(s => s.Id), Is.EqualTo(new[] { "S00" }));
            Assert.That(info[0].Phase, Is.EqualTo(ScenarioData.Briefing));
            Assert.That(info[0].Points, Is.EqualTo(0f));
            foreach (var s in Scored)
            {
                Assert.That(TannerPhases, Does.Contain(s.Phase), s.Id);
                Assert.That(s.Points, Is.GreaterThan(0f), s.Id);
            }
        }

        [Test]
        public void EveryScoredStep_HasTitleNarrativeRationaleAndSource()
        {
            var missing = new List<string>();
            foreach (var s in Scored)
            {
                if (string.IsNullOrWhiteSpace(s.Title)) missing.Add(s.Id + " title");
                if (string.IsNullOrWhiteSpace(s.Narrative)) missing.Add(s.Id + " narrative");
                if (string.IsNullOrWhiteSpace(s.Rationale)) missing.Add(s.Id + " rationale");
                if (string.IsNullOrWhiteSpace(s.Source)) missing.Add(s.Id + " source");
            }
            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void EverySourceNamesOneOfTheFourReferenceDocuments()
        {
            var known = new[] { ClinicalContent.S1, ClinicalContent.S2, ClinicalContent.S3, ClinicalContent.S4 };
            foreach (var s in Scored)
                foreach (var part in s.Source.Split(new[] { "; " }, System.StringSplitOptions.None))
                    Assert.That(known, Does.Contain(part), s.Id);
        }

        [Test]
        public void ChoiceSteps_HaveValidCorrectOptionIndices()
        {
            foreach (var s in Steps.Where(x => x.Kind == StepKind.Single || x.Kind == StepKind.Multi))
            {
                Assert.That(s.Options, Is.Not.Null.And.Not.Empty, s.Id);
                Assert.That(s.Options.Length, Is.GreaterThanOrEqualTo(2), s.Id);
                Assert.That(s.Options, Has.None.Null.And.None.Empty, s.Id);
                Assert.That(s.Correct, Is.Not.Null.And.Not.Empty, s.Id);
                Assert.That(s.Correct, Is.Unique, s.Id);
                Assert.That(s.Correct, Has.All.InRange(0, s.Options.Length - 1), s.Id);
            }
        }

        [Test]
        public void SingleChoiceSteps_HaveExactlyOneCorrectOption()
        {
            foreach (var s in Steps.Where(x => x.Kind == StepKind.Single))
                Assert.That(s.Correct.Length, Is.EqualTo(1), s.Id);
        }

        [Test]
        public void CalculationAnswers_MatchTheTaughtDoses()
        {
            var byId = Steps.ToDictionary(s => s.Id);
            Assert.That(byId["S05"].Answer, Is.EqualTo(8f), "4 g of 50% (0.5 g/mL) = 8 mL");
            Assert.That(byId["S06"].Answer, Is.EqualTo(12f), "20 mL of 20% minus 8 mL = 12 mL water");
            Assert.That(byId["S12"].Answer, Is.EqualTo(25f), "1 g/h of 20 g in 500 mL = 25 mL/h");
        }

        [Test]
        public void EveryStepTitleAndRationale_HasAnArabicTranslation()
        {
            using (new LanguageScope("ar"))
            {
                var missing = new List<string>();
                foreach (var s in Steps)
                {
                    if (!L10n.Has(s.Title)) missing.Add(s.Id + " title");
                    if (!string.IsNullOrEmpty(s.Rationale) && !L10n.Has(s.Rationale)) missing.Add(s.Id + " rationale");
                }
                Assert.That(missing, Is.Empty);
            }
        }
    }
}
#endif
