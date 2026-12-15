using NUnit.Framework;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests.Configuration
{
    [TestFixture]
    public sealed class OrchestratorSettingsEdgeCaseTests
    {
        [TestCase(null, "dummy-api-key")]
        [TestCase("https://example.com", null)]
        [TestCase(null, null)]
        [TestCase("\t", "dummy-api-key")]
        [TestCase("https://example.com", "\r\n")]
        [TestCase(" \t ", " \t ")]
        public void GivenNullOrWhitespaceValues_WhenCheckingValidity_ThenInvalid(string? url, string? apiKey)
        {
            OrchestratorSettings settings = new() { Url = url!, ApiKey = apiKey! };

            Assert.That(settings.HasValidConfiguration, Is.False);
        }

        [TestCase(" https://example.com ", " dummy-api-key ")]
        [TestCase("https://test.url.com", "k")]
        [TestCase("x", "y")]
        [TestCase("https://example.com", "4")]
        public void GivenPaddedOrMinimalNonBlankValues_WhenCheckingValidity_ThenValid(string url, string apiKey)
        {
            OrchestratorSettings settings = new() { Url = url, ApiKey = apiKey };

            Assert.That(settings.HasValidConfiguration, Is.True);
        }

        [Test]
        public void GivenInstance_WhenValuesAreMutated_ThenValidityFollowsCurrentValues()
        {
            OrchestratorSettings settings = new();

            Assert.That(settings.HasValidConfiguration, Is.False);

            settings.Url = "https://example.com";
            Assert.That(settings.HasValidConfiguration, Is.False);

            settings.ApiKey = "dummy-api-key";
            Assert.That(settings.HasValidConfiguration, Is.True);

            settings.Url = string.Empty;
            Assert.That(settings.HasValidConfiguration, Is.False);

            settings.Url = "https://example.com";
            settings.ApiKey = "   ";
            Assert.That(settings.HasValidConfiguration, Is.False);
        }

        [Test]
        public void GivenTwoInstances_WhenOneIsMutated_ThenTheOtherIsUnaffected()
        {
            OrchestratorSettings first = new() { Url = "https://example.com", ApiKey = "dummy-api-key" };
            OrchestratorSettings second = new();

            second.Url = "https://test.url.ro";

            Assert.Multiple(() =>
            {
                Assert.That(first.Url, Is.EqualTo("https://example.com"));
                Assert.That(first.HasValidConfiguration, Is.True);
                Assert.That(second.ApiKey, Is.Empty);
                Assert.That(second.HasValidConfiguration, Is.False);
            });
        }

        [TestCase("https://example.com/\t", "dummy-api-key\u00A0")]
        [TestCase("https://example.com", "key-with-spaces inside")]
        public void GivenValuesContainingWhitespace_WhenStored_ThenStoredVerbatim(string url, string apiKey)
        {
            OrchestratorSettings settings = new() { Url = url, ApiKey = apiKey };

            Assert.Multiple(() =>
            {
                Assert.That(settings.Url, Is.EqualTo(url));
                Assert.That(settings.ApiKey, Is.EqualTo(apiKey));
            });
        }
    }
}
