#if MGSO4_READY
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace MgSO4AR.Tests
{
    /// <summary>The flat JSON reader used for translations, and the translation files themselves.</summary>
    public class FlatJsonTests
    {
        [Test]
        public void Parse_ReadsAFlatObjectOfStrings()
        {
            var map = FlatJson.Parse("{ \"Yes\": \"نعم\",\n  \"No\" : \"لا\" }");
            Assert.That(map.Count, Is.EqualTo(2));
            Assert.That(map["Yes"], Is.EqualTo("نعم"));
            Assert.That(map["No"], Is.EqualTo("لا"));
        }

        [Test]
        public void Parse_DecodesEveryEscape()
        {
            var map = FlatJson.Parse("{\"k\": \"q\\\" b\\\\ s\\/ \\b\\f\\n\\r\\t\"}");
            Assert.That(map["k"], Is.EqualTo("q\" b\\ s/ \b\f\n\r\t"));
        }

        [Test]
        public void Parse_DecodesUnicodeEscapes_IncludingSurrogatePairs()
        {
            var map = FlatJson.Parse("{\"a\": \"\\u0645\\u0631\\u062D\\u0628\\u0627\", \"e\": \"\\ud83d\\ude00\", \"m\": \"\\u00B0C\"}");
            Assert.That(map["a"], Is.EqualTo("مرحبا"));
            Assert.That(map["e"], Is.EqualTo("\U0001F600"));
            Assert.That(map["m"], Is.EqualTo("°C"));
        }

        [Test]
        public void Parse_SkipsNonStringValues()
        {
            var map = FlatJson.Parse("{\"n\": 12.5, \"b\": true, \"z\": null, \"arr\": [1, \"x\", {\"y\": \"z\"}], \"obj\": {\"in\": \"no\"}, \"s\": \"kept\"}");
            Assert.That(map.Keys, Is.EquivalentTo(new[] { "s" }));
            Assert.That(map["s"], Is.EqualTo("kept"));
        }

        [TestCase("[\"a\"]", "not a JSON object")]
        [TestCase("{\"a\": \"b\"", "unexpected end of file")]
        [TestCase("{\"a\" \"b\"}", "expected ':'")]
        [TestCase("{\"a\": \"b", "unterminated string")]
        [TestCase("{\"a\": \"\\uZZZZ\"}", "bad \\u escape")]
        public void Parse_ReportsErrors(string json, string error)
        {
            var errors = new List<string>();
            FlatJson.Parse(json, errors);
            Assert.That(errors, Has.Some.StartsWith(error));
        }

        // ---------------------------------------------------------------- Resources/Localization/*.json

        static string LocalizationFolder => Path.Combine(Application.dataPath, "Resources", "Localization");

        static IEnumerable<string> LocalizationFiles() =>
            Directory.GetFiles(Path.Combine(Application.dataPath, "Resources", "Localization"), "*.json").OrderBy(f => f).Select(Path.GetFileName);

        [TestCaseSource(nameof(LocalizationFiles))]
        public void LocalizationFile_ParsesWithoutErrors_AndHasNoEmptyKeysOrValues(string file)
        {
            string text = File.ReadAllText(Path.Combine(LocalizationFolder, file));
            var errors = new List<string>();
            var map = FlatJson.Parse(text, errors);

            Assert.That(errors, Is.Empty, file);
            Assert.That(map, Is.Not.Empty, file);
            Assert.That(map.Where(kv => string.IsNullOrWhiteSpace(kv.Key)).Select(kv => kv.Value), Is.Empty, file + ": empty key");
            Assert.That(map.Where(kv => string.IsNullOrWhiteSpace(kv.Value)).Select(kv => kv.Key), Is.Empty, file + ": empty translation");
        }

        [TestCaseSource(nameof(LocalizationFiles))]
        public void LocalizationFile_KeepsPlaceholdersOfTheEnglishKey(string file)
        {
            var map = FlatJson.Parse(File.ReadAllText(Path.Combine(LocalizationFolder, file)));
            var placeholder = new Regex(@"\{\d+\}");
            var broken = map.Where(kv =>
                    !placeholder.Matches(kv.Key).Cast<Match>().Select(m => m.Value).OrderBy(v => v)
                        .SequenceEqual(placeholder.Matches(kv.Value).Cast<Match>().Select(m => m.Value).OrderBy(v => v)))
                .Select(kv => kv.Key).ToList();
            Assert.That(broken, Is.Empty, file + ": {0} placeholders differ between English and Arabic");
        }

    }
}
#endif
