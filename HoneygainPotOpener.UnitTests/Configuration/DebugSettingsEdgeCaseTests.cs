using System;

using NUnit.Framework;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests.Configuration
{
    [TestFixture]
    public sealed class DebugSettingsEdgeCaseTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(4)]
        [TestCase(42)]
        [TestCase(90)]
        [TestCase(120)]
        [TestCase(-1)]
        [TestCase(-4096)]
        [TestCase(int.MaxValue)]
        [TestCase(int.MinValue)]
        public void GivenTimeoutValue_WhenSet_ThenValueIsRetrievedVerbatim(int timeoutSeconds)
        {
            DebugSettings settings = new() { DriverInitializationTimeoutSeconds = timeoutSeconds };

            Assert.That(settings.DriverInitializationTimeoutSeconds, Is.EqualTo(timeoutSeconds));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\t\r\n")]
        [TestCase("/usr/bin/chromium")]
        [TestCase("relative/path/chromedriver")]
        [TestCase("C:\\tools\\geckodriver.exe")]
        [TestCase("/opt/căi cu spații/chromedriver")]
        public void GivenPathValue_WhenSetOnEveryPathProperty_ThenValueIsRetrievedVerbatim(string? path)
        {
            DebugSettings settings = new()
            {
                ChromeBinaryPath = path!,
                ChromeDriverPath = path!,
                FirefoxBinaryPath = path!
            };

            Assert.Multiple(() =>
            {
                Assert.That(settings.ChromeBinaryPath, Is.EqualTo(path));
                Assert.That(settings.ChromeDriverPath, Is.EqualTo(path));
                Assert.That(settings.FirefoxBinaryPath, Is.EqualTo(path));
            });
        }

        [Test]
        public void GivenInstance_WhenIsDebugModeIsToggledRepeatedly_ThenIsHeadlessFollowsEveryTime()
        {
            DebugSettings settings = new();

            Assert.That(settings.IsHeadless, Is.True);

            settings.IsDebugMode = true;
            Assert.That(settings.IsHeadless, Is.False);

            settings.IsDebugMode = true;
            Assert.That(settings.IsHeadless, Is.False);

            settings.IsDebugMode = false;
            Assert.That(settings.IsHeadless, Is.True);
        }

        [Test]
        public void GivenTwoInstances_WhenOneIsMutated_ThenTheOtherIsUnaffected()
        {
            DebugSettings first = new() { IsDebugMode = true, DriverInitializationTimeoutSeconds = 42 };
            DebugSettings second = new();

            second.IsDebugMode = true;
            second.DriverInitializationTimeoutSeconds = 84;

            Assert.Multiple(() =>
            {
                Assert.That(first.DriverInitializationTimeoutSeconds, Is.EqualTo(42));
                Assert.That(second.DriverInitializationTimeoutSeconds, Is.EqualTo(84));
                Assert.That(second.ChromeBinaryPath, Is.Empty);
            });
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void GivenIsDebugMode_WhenAccessingIsHeadless_ThenItIsTheExactNegation(bool isDebugMode, bool expectedIsHeadless)
        {
            DebugSettings settings = new() { IsDebugMode = isDebugMode };

            Assert.That(settings.IsHeadless, Is.EqualTo(expectedIsHeadless));
        }
    }
}
