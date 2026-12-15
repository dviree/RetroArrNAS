using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RetroArr.Core.Configuration;

namespace RetroArr.Core.Test.Configuration
{
    [TestFixture]
    public class NasSettingsServiceTest
    {
        private string _root = null!;
        private ConfigurationService _config = null!;
        private string? _savedWait;
        private string? _savedCleanup;

        [SetUp]
        public void SetUp()
        {
            _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "retroarr_nas_" + Path.GetRandomFileName())).FullName;
            Directory.CreateDirectory(Path.Combine(_root, "config"));
            _config = new ConfigurationService(_root);
            _savedWait = Environment.GetEnvironmentVariable("ARCHIVE_WAIT_HOURS");
            _savedCleanup = Environment.GetEnvironmentVariable("CLEANUP");
        }

        [TearDown]
        public void TearDown()
        {
            Environment.SetEnvironmentVariable("ARCHIVE_WAIT_HOURS", _savedWait);
            Environment.SetEnvironmentVariable("CLEANUP", _savedCleanup);
            Directory.Delete(_root, true);
        }

        [Test]
        public void ASavedSetting_IsSetAsItsVariable_WinsOverCompose_AndEmptyGoesBackToCompose()
        {
            var service = new NasSettingsService(_config);
            var compose = Environment.GetEnvironmentVariable("ARCHIVE_WAIT_HOURS");

            var list = service.Save(new Dictionary<string, string?> { ["ARCHIVE_WAIT_HOURS"] = " 6 ", ["NOT_A_SETTING"] = "x" });

            Assert.That(Environment.GetEnvironmentVariable("ARCHIVE_WAIT_HOURS"), Is.EqualTo("6"), "set at once, trimmed");
            var wait = list.Single(s => s.Key == "ARCHIVE_WAIT_HOURS");
            Assert.That((wait.Saved, wait.Effective, wait.Kind), Is.EqualTo(("6", "6", "number")));
            Assert.That(list.Any(s => s.Key == "NOT_A_SETTING"), Is.False, "only known settings are kept");
            Assert.That(File.ReadAllText(Path.Combine(_root, "config", "nas-settings.json")), Does.Not.Contain("NOT_A_SETTING"));

            // A new start reads the file and sets it again
            Environment.SetEnvironmentVariable("ARCHIVE_WAIT_HOURS", compose);
            new NasSettingsService(_config).Apply();
            Assert.That(Environment.GetEnvironmentVariable("ARCHIVE_WAIT_HOURS"), Is.EqualTo("6"));

            service.Save(new Dictionary<string, string?> { ["ARCHIVE_WAIT_HOURS"] = "" });
            Assert.That(Environment.GetEnvironmentVariable("ARCHIVE_WAIT_HOURS"), Is.EqualTo(compose), "emptied: compose's value again");
        }

        [Test]
        public void AChoice_OnlyTakesItsOptions()
        {
            var service = new NasSettingsService(_config);
            Assert.Throws<ArgumentException>(() => service.Save(new Dictionary<string, string?> { ["CLEANUP"] = "sometimes" }));
            Assert.That(service.Save(new Dictionary<string, string?> { ["CLEANUP"] = "dryrun" }).Single(s => s.Key == "CLEANUP").Effective, Is.EqualTo("dryrun"));
        }

        [Test]
        public void ThePasswordList_IsKeptOnePerLine()
        {
            var service = new NasSettingsService(_config);
            var saved = RetroArr.Core.IO.ArchiveService.PasswordFile;
            try
            {
                RetroArr.Core.IO.ArchiveService.PasswordFile = Path.Combine(_root, "config", "archive-passwords.txt");
                service.SavePasswordList("[SITE.COM]\r\n\r\nsecond  \n");
                Assert.That(File.ReadAllLines(RetroArr.Core.IO.ArchiveService.PasswordFile), Is.EqualTo(new[] { "[SITE.COM]", "second" }));
                Assert.That(service.GetPasswordList(), Is.EqualTo("[SITE.COM]\nsecond\n"));
            }
            finally { RetroArr.Core.IO.ArchiveService.PasswordFile = saved; }
        }

        [Test]
        public void EverySetting_HasAGroupThePageShows_AndKeysAreNotAmongThem()
        {
            var groups = new[] { "files", "cleanup", "playstation", "switch", "bios", "system" };
            Assert.That(NasSettingsService.Definitions.Select(d => d.Group).Distinct(), Is.SubsetOf(groups));
            Assert.That(NasSettingsService.Definitions.Select(d => d.Key), Is.Unique);
            Assert.That(NasSettingsService.Definitions.Where(d => d.Key.Contains("KEY") || d.Key.Contains("PASSWORD") && d.Key != "ARCHIVE_PASSWORDS"), Is.Empty,
                "API keys and account passwords stay in compose");
        }
    }
}
