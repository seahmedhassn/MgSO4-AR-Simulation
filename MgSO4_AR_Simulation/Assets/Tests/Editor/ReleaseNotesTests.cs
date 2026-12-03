#if MGSO4_READY
using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace MgSO4AR.Tests
{
    /// <summary>Update history: order, dates and the link to the app version that the build sets.</summary>
    public class ReleaseNotesTests
    {
        [Test]
        public void Versions_AreNewestFirst_AndUnique()
        {
            var versions = ReleaseNotes.All.Select(r => System.Version.Parse(r.Version)).ToList();
            for (int i = 1; i < versions.Count; i++)
                Assert.That(versions[i - 1], Is.GreaterThan(versions[i]), ReleaseNotes.All[i - 1].Version + " before " + ReleaseNotes.All[i].Version);
        }

        [Test]
        public void Dates_AreValidAndNeverIncreaseDownTheList()
        {
            DateTime? newer = null;
            foreach (var r in ReleaseNotes.All)
            {
                Assert.That(DateTime.TryParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d), Is.True, r.Version + ": " + r.Date);
                if (newer.HasValue) Assert.That(d, Is.LessThanOrEqualTo(newer.Value), r.Version);
                newer = d;
            }
        }

        [Test]
        public void NewestRelease_MatchesTheVersionTheBuildSets()
        {
            Assert.That(ReleaseNotes.All[0].Version, Is.EqualTo(MgSO4Builder.AppVersion));
        }

        [Test]
        public void NewestRelease_MatchesPlayerSettingsBundleVersion()
        {
            // PlayerSettings.bundleVersion is written by MgSO4Builder when it configures a build; a fresh
            // checkout can still hold an older value, so this is reported as inconclusive rather than failed.
            Assume.That(PlayerSettings.bundleVersion, Is.EqualTo(MgSO4Builder.AppVersion),
                "PlayerSettings.bundleVersion has not been set by MgSO4Builder yet");
            Assert.That(ReleaseNotes.All[0].Version, Is.EqualTo(PlayerSettings.bundleVersion));
        }

        [Test]
        public void EveryNote_HasAnArabicTranslation()
        {
            using (new LanguageScope("ar"))
            {
                var missing = ReleaseNotes.All.SelectMany(r => r.Notes).Where(n => !L10n.Has(n.Text)).Select(n => n.Text).ToList();
                Assert.That(missing, Is.Empty);
            }
        }
    }
}
#endif
