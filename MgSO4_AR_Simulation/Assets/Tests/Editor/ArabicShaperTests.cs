#if MGSO4_READY
using System.Linq;
using NUnit.Framework;

namespace MgSO4AR.Tests
{
    /// <summary>Arabic shaping (joined letter forms, lam-alef) and right-to-left line order for uGUI Text.</summary>
    public class ArabicShaperTests
    {
        static string Reverse(string s) => new string(s.Reverse().ToArray());

        // ---------------------------------------------------------------- shaping

        [Test]
        public void Shape_Muhammad_UsesInitialMedialMedialFinalForms()
        {
            // meem initial FEE3, haa medial FEA4, meem medial FEE4, dal final FEAA
            Assert.That(ArabicShaper.Shape("محمد"), Is.EqualTo("ﻣﺤﻤﺪ"));
        }

        [TestCase("د", "ﺩ")]
        [TestCase("م", "ﻡ")]
        [TestCase("ب", "ﺏ")]
        public void Shape_SingleLetter_UsesIsolatedForm(string letter, string expected)
        {
            Assert.That(ArabicShaper.Shape(letter), Is.EqualTo(expected));
        }

        [Test]
        public void Shape_LamAlef_BecomesOneLigature()
        {
            Assert.That(ArabicShaper.Shape("لا"), Is.EqualTo("ﻻ"));
            Assert.That(ArabicShaper.Shape("لأ"), Is.EqualTo("ﻷ"));
            Assert.That(ArabicShaper.Shape("لإ"), Is.EqualTo("ﻹ"));
            Assert.That(ArabicShaper.Shape("لآ"), Is.EqualTo("ﻵ"));
        }

        [Test]
        public void Shape_Salam_UsesFinalLamAlefAfterAJoiningLetter()
        {
            // seen initial FEB3, lam-alef final FEFC, meem isolated FEE1 (alef does not join forward)
            Assert.That(ArabicShaper.Shape("سلام"), Is.EqualTo("ﺳﻼﻡ"));
        }

        [Test]
        public void Shape_IgnoresHarakatWhenJoining_AndKeepsThem()
        {
            // baa + fatha + daal: the fatha is transparent, so baa is still initial and daal final
            Assert.That(ArabicShaper.Shape("بَد"), Is.EqualTo("ﺑَﺪ"));
        }

        // ---------------------------------------------------------------- right-to-left order

        [Test]
        public void ToVisual_KeepsLatinAndNumberRunInOrder_AtTheEndOfTheLine()
        {
            string line = "جرعة MgSO4 4 g";
            string expected = "MgSO4 4 g" + " " + Reverse("جرعة");
            Assert.That(ArabicShaper.ToVisual(line, new ArabicShaper.TagState()), Is.EqualTo(expected));
        }

        [Test]
        public void ToVisual_KeepsNumbersInOrder_InTheMiddleOfArabicText()
        {
            string line = "اعطي 4 g الآن";
            string expected = Reverse("الآن") + " " + "4 g" + " " + Reverse("اعطي");
            Assert.That(ArabicShaper.ToVisual(line, new ArabicShaper.TagState()), Is.EqualTo(expected));
        }

        [TestCase("12.5")]
        [TestCase("98%")]
        [TestCase("mg/dL")]
        [TestCase("1.7-2.4")]
        public void ToVisual_KeepsMeasurementsReadableInsideArabic(string measurement)
        {
            string visual = ArabicShaper.ToVisual("القيمة " + measurement + " هنا", new ArabicShaper.TagState());
            Assert.That(visual, Does.Contain(measurement));
        }

        [Test]
        public void ToVisual_MirrorsBracketsAroundArabicText()
        {
            Assert.That(ArabicShaper.ToVisual("(نعم)", new ArabicShaper.TagState()), Is.EqualTo("(معن)"));
        }

        [Test]
        public void ToVisual_KeepsRichTextTagsWellFormed()
        {
            Assert.That(ArabicShaper.ToVisual("<b>نعم</b>", new ArabicShaper.TagState()), Is.EqualTo("<b>معن</b>"));
        }

    }
}
#endif
