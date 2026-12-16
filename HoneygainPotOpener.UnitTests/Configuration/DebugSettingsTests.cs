using NUnit.Framework;
using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests.Configuration
{
    [TestFixture]
    public sealed class DebugSettingsTests
    {
        [Test]
        public void GivenDefaultConstructor_WhenCreatingInstance_ThenIsDebugModeIsFalse()
        {
            DebugSettings settings = new();

            Assert.That(settings.IsDebugMode, Is.False);
        }

        [Test]
        public void GivenIsDebugModeFalse_WhenAccessingIsHeadless_ThenReturnsTrue()
        {
            DebugSettings settings = new() { IsDebugMode = false };

            Assert.That(settings.IsHeadless, Is.True);
        }

        [Test]
        public void GivenIsDebugModeTrue_WhenAccessingIsHeadless_ThenReturnsFalse()
        {
            DebugSettings settings = new() { IsDebugMode = true };

            Assert.That(settings.IsHeadless, Is.False);
        }

        [Test]
        public void GivenInstance_WhenSettingIsDebugMode_ThenValueIsRetrieved()
        {
            DebugSettings settings = new() { IsDebugMode = true };

            Assert.That(settings.IsDebugMode, Is.True);
        }

        [Test]
        public void GivenDefaultConstructor_WhenCreatingInstance_ThenDriverPathsAreEmpty()
        {
            DebugSettings settings = new();

            Assert.That(settings.ChromeBinaryPath, Is.EqualTo(string.Empty));
            Assert.That(settings.ChromeDriverPath, Is.EqualTo(string.Empty));
            Assert.That(settings.FirefoxBinaryPath, Is.EqualTo(string.Empty));
            Assert.That(settings.DriverInitializationTimeoutSeconds, Is.EqualTo(0));
        }

        [Test]
        public void GivenDefaultConstructor_WhenCreatingInstance_ThenCrashSavingIsDisabled()
        {
            DebugSettings settings = new();

            Assert.Multiple(() =>
            {
                Assert.That(settings.CrashScreenshotFileName, Is.Empty);
                Assert.That(settings.CrashPageFileName, Is.Empty);
                Assert.That(settings.IsCrashScreenshotEnabled, Is.False);
                Assert.That(settings.IsCrashPageEnabled, Is.False);
            });
        }

        [Test]
        public void GivenCrashFileNames_WhenAccessingEnabledProperties_ThenReturnsTrue()
        {
            DebugSettings settings = new()
            {
                CrashScreenshotFileName = "crash.png",
                CrashPageFileName = "crash.html"
            };

            Assert.Multiple(() =>
            {
                Assert.That(settings.IsCrashScreenshotEnabled, Is.True);
                Assert.That(settings.IsCrashPageEnabled, Is.True);
            });
        }

        [Test]
        public void GivenInstance_WhenSettingDriverPaths_ThenValuesAreRetrieved()
        {
            DebugSettings settings = new()
            {
                ChromeBinaryPath = "/usr/bin/chromium",
                ChromeDriverPath = "/usr/lib/chromium/chromedriver",
                DriverInitializationTimeoutSeconds = 32
            };

            Assert.That(settings.ChromeBinaryPath, Is.EqualTo("/usr/bin/chromium"));
            Assert.That(settings.ChromeDriverPath, Is.EqualTo("/usr/lib/chromium/chromedriver"));
            Assert.That(settings.DriverInitializationTimeoutSeconds, Is.EqualTo(32));
        }
    }
}
