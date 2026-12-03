#if MGSO4_READY
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MgSO4AR.Tests
{
    /// <summary>Study guide search: the suggested questions find the right passage in both languages,
    /// questions the app does not cover get no answer, and Arabic text is normalised.</summary>
    public class StudyGuideTests
    {
        // the four suggested questions of the Study guide page (MenuController.Guide.cs) and their Arabic (guide.json)
        const string QToxicity = "What are the signs of magnesium toxicity?";
        const string QPrepare = "How do I prepare 4 g of 20% solution?";
        const string QReflex = "What do I do if reflexes are absent?";
        const string QFullScreen = "How do I use full screen?";
        const string ArToxicity = "ما علامات سمية المغنيسيوم؟";
        const string ArPrepare = "كيف أحضّر 4 g من محلول 20%؟";
        const string ArReflex = "ماذا أفعل إذا غابت المنعكسات؟";
        const string ArFullScreen = "كيف أستخدم ملء الشاشة؟";

        static List<StudyGuide.Passage> AskIn(string lang, string question, bool howToOnly = false)
        {
            using (new LanguageScope(lang)) return StudyGuide.Ask(question, howToOnly);
        }

        // ---------------------------------------------------------------- English

        [Test]
        public void English_Toxicity_TopPassageIsTheToxicityLesson()
        {
            var r = AskIn("en", QToxicity);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r[0].Kind, Is.EqualTo(StudyGuide.Kind.Learn));
            Assert.That(r[0].Title, Is.EqualTo("7. Toxicity: levels and signs"));
            Assert.That(r[0].Topic, Is.EqualTo(6));
        }

        [Test]
        public void English_Prepare_TopPassageIsThePreparationLesson()
        {
            var r = AskIn("en", QPrepare);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r[0].Title, Is.EqualTo("5. Preparing 4 g of 20% solution"));
            Assert.That(r[0].Topic, Is.EqualTo(4));
        }

        [Test]
        public void English_AbsentReflexes_EveryPassageIsAboutTheReflex_AndHourlyMonitoringIsListed()
        {
            var r = AskIn("en", QReflex);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r.All(p => p.Text.ToLowerInvariant().Contains("reflex")), Is.True);
            Assert.That(r.Select(p => p.Title), Has.Some.EqualTo("6. Hourly monitoring"));
        }

        [Test]
        public void English_FullScreen_TopPassageIsTheHowToEntry()
        {
            var r = AskIn("en", QFullScreen);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r[0].Kind, Is.EqualTo(StudyGuide.Kind.HowTo));
            Assert.That(r[0].Title, Is.EqualTo("Full screen in the AR view"));
            Assert.That(r[0].Source, Is.EqualTo(StudyGuide.AppHelp));
        }

        // ---------------------------------------------------------------- Arabic

        [Test]
        public void Arabic_Toxicity_TopPassageIsTheToxicityLesson()
        {
            var r = AskIn("ar", ArToxicity);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r[0].Title, Is.EqualTo("7. Toxicity: levels and signs"));
        }

        [Test]
        public void Arabic_Prepare_FindsThePreparationLessonOrStep()
        {
            var r = AskIn("ar", ArPrepare);
            Assert.That(r, Is.Not.Empty);
            Assert.That(new[] { "5. Preparing 4 g of 20% solution", "Prepare the 20% solution" }, Does.Contain(r[0].Title));
            Assert.That(r.Any(p => p.Kind == StudyGuide.Kind.Learn && p.Topic == 4), Is.True, "the Learn topic is among the results");
        }

        [Test]
        public void Arabic_AbsentReflexes_EveryPassageIsAboutTheReflex()
        {
            var r = AskIn("ar", ArReflex);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r.All(p => p.Text.Contains("منعكس")), Is.True);
        }

        [Test]
        public void Arabic_FullScreen_TopPassageIsTheHowToEntry()
        {
            var r = AskIn("ar", ArFullScreen);
            Assert.That(r, Is.Not.Empty);
            Assert.That(r[0].Title, Is.EqualTo("Full screen in the AR view"));
        }

        // ---------------------------------------------------------------- no answer

        [TestCase("en", "coffee")]
        [TestCase("en", "sky blue")]
        [TestCase("en", "What colour is the sky?")]
        [TestCase("en", "football")]
        [TestCase("ar", "قهوة")]
        [TestCase("ar", "السماء زرقاء")]
        public void QuestionsTheAppDoesNotCover_GetNoAnswer(string lang, string question)
        {
            Assert.That(AskIn(lang, question), Is.Empty);
        }

        [Test]
        public void ControlGroup_HowToOnly_ReturnsOnlyHowToEntries()
        {
            Assert.That(AskIn("en", QToxicity, howToOnly: true).Select(p => p.Kind), Has.All.EqualTo(StudyGuide.Kind.HowTo));
            Assert.That(AskIn("en", QFullScreen, howToOnly: true), Is.Not.Empty);
        }

        // ---------------------------------------------------------------- normalisation

        [Test]
        public void Normalize_FoldsAlefTaaMarbutaYaaAndHamzaSeats()
        {
            Assert.That(StudyGuide.Normalize("أإآٱا"), Is.EqualTo("ااااا"));
            Assert.That(StudyGuide.Normalize("سمية"), Is.EqualTo("سميه"));
            Assert.That(StudyGuide.Normalize("على"), Is.EqualTo("علي"));
            Assert.That(StudyGuide.Normalize("مؤشر"), Is.EqualTo("موشر"));
            Assert.That(StudyGuide.Normalize("قائمة"), Is.EqualTo("قايمه"));
        }

        [Test]
        public void Normalize_RemovesDiacriticsAndTatweel()
        {
            Assert.That(StudyGuide.Normalize("سُمِّيَّة"), Is.EqualTo("سميه"));
            Assert.That(StudyGuide.Normalize("المـــغنيسيوم"), Is.EqualTo("المغنيسيوم"));
        }

        [Test]
        public void Tokenize_SameTermsWithAndWithoutDiacritics()
        {
            var plain = new List<string>();
            var marked = new List<string>();
            StudyGuide.Tokenize("سمية المغنيسيوم", plain);
            StudyGuide.Tokenize("سُمِّيَّة المـغنيسيوم", marked);
            Assert.That(marked, Is.EqualTo(plain));
            Assert.That(plain, Is.EqualTo(new[] { "toxic", "mg" }));
        }

        [Test]
        public void Tokenize_MapsSynonymsToOneConcept_InBothLanguages()
        {
            var en = new List<string>();
            var ar = new List<string>();
            StudyGuide.Tokenize("magnesium sulfate overdose knee reflex", en);
            StudyGuide.Tokenize("ماغنسيوم تسمم منعكس الركبة", ar);
            Assert.That(en, Is.EqualTo(new[] { "mg", "mg", "toxic", "reflex", "reflex" }));
            Assert.That(ar, Is.EqualTo(new[] { "mg", "toxic", "reflex", "reflex" }));
        }

    }
}
#endif
