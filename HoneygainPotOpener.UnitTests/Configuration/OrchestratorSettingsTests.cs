using NUnit.Framework;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests.Configuration
{
    [TestFixture]
    public sealed class OrchestratorSettingsTests
    {
        [Test]
        public void GivenDefaultConstructor_WhenCreatingInstance_ThenPropertiesAreEmpty()
        {
            OrchestratorSettings settings = new OrchestratorSettings();

            Assert.That(settings.Url, Is.Empty);
            Assert.That(settings.ApiKey, Is.Empty);
        }

        [Test]
        public void GivenInstance_WhenSettingUrl_ThenValueIsRetrieved()
        {
            OrchestratorSettings settings = new OrchestratorSettings { Url = "https://example.com" };

            Assert.That(settings.Url, Is.EqualTo("https://example.com"));
        }

        [Test]
        public void GivenInstance_WhenSettingApiKey_ThenValueIsRetrieved()
        {
            OrchestratorSettings settings = new OrchestratorSettings { ApiKey = "dummy-api-key" };

            Assert.That(settings.ApiKey, Is.EqualTo("dummy-api-key"));
        }

        [TestCase("https://example.com", "dummy-api-key", true)]
        [TestCase("https://example.com", "", false)]
        [TestCase("", "dummy-api-key", false)]
        [TestCase("   ", "dummy-api-key", false)]
        [TestCase("https://example.com", "   ", false)]
        public void GivenConfiguration_WhenCheckingValidity_ThenItReflectsCompleteness(
            string url,
            string apiKey,
            bool expectedIsValid)
        {
            OrchestratorSettings settings = new OrchestratorSettings
            {
                Url = url,
                ApiKey = apiKey
            };

            Assert.That(settings.HasValidConfiguration, Is.EqualTo(expectedIsValid));
        }
    }
}
