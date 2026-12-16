using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Moq;

using NuciLog.Core;

using NUnit.Framework;

using Assert = NUnit.Framework.Assert;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class OrchestratorClientGuardTests
    {
        private static readonly DateTimeOffset PotOpenedAt = new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private static readonly Mock<ILogger> Logger = new(MockBehavior.Strict);

        private HttpClient httpClient = null!;

        [SetUp]
        public void SetUp()
        {
            Logger.Reset();
            Logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>()));
            Logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<IEnumerable<LogInfo>>()));
            Logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<string>()));
            Logger.Setup(log => log.Error(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>()));
            httpClient = new HttpClient(new StubHandler());
        }

        [TearDown]
        public void TearDown() => httpClient.Dispose();

        private static OrchestratorClient CreateClient(HttpClient httpClient, string? url, string? apiKey)
            => new(new OrchestratorSettings { Url = url!, ApiKey = apiKey! }, httpClient, Logger.Object);

        private static async Task<TException> CaptureExceptionAsync<TException>(Func<Task> action)
            where TException : Exception
        {
            TException? exception = await Assert.ThrowsAsync<TException>(action);

            if (exception is null)
            {
                throw new InvalidOperationException(
                    $"The expected {typeof(TException).Name} was not thrown.");
            }

            return exception;
        }

        private static CancellationToken CancelledToken()
        {
            CancellationTokenSource source = new();
            source.Cancel();
            return source.Token;
        }

        [Test]
        public async Task GivenNullUrl_WhenGettingNextPot_ThenArgumentNullForSettingsUrl()
        {
            OrchestratorClient client = CreateClient(httpClient, null, "dummy-api-key");

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.Url"));
        }

        [Test]
        public async Task GivenNullApiKey_WhenGettingNextPot_ThenArgumentNullForSettingsApiKey()
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", null);

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.ApiKey"));
        }

        [Test]
        public async Task GivenNullUrlAndEmptyApiKey_WhenGettingNextPot_ThenUrlGuardWins()
        {
            OrchestratorClient client = CreateClient(httpClient, null, string.Empty);

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.Url"));
        }

        [Test]
        public async Task GivenEmptyUrlAndNullApiKey_WhenGettingNextPot_ThenUrlGuardWins()
        {
            OrchestratorClient client = CreateClient(httpClient, string.Empty, null);

            ArgumentException exception = await CaptureExceptionAsync<ArgumentException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.Multiple(() =>
            {
                Assert.That(exception.GetType(), Is.EqualTo(typeof(ArgumentException)));
                Assert.That(exception.ParamName, Is.EqualTo("settings.Url"));
            });
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\t")]
        [TestCase("\r\n")]
        public async Task GivenBlankUrl_WhenGettingNextPot_ThenArgumentForSettingsUrl(string url)
        {
            OrchestratorClient client = CreateClient(httpClient, url, "dummy-api-key");

            ArgumentException exception = await CaptureExceptionAsync<ArgumentException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.Url"));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\t")]
        public async Task GivenBlankApiKey_WhenGettingNextPot_ThenArgumentForSettingsApiKey(string apiKey)
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", apiKey);

            ArgumentException exception = await CaptureExceptionAsync<ArgumentException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.Multiple(() =>
            {
                Assert.That(exception.GetType(), Is.EqualTo(typeof(ArgumentException)));
                Assert.That(exception.ParamName, Is.EqualTo("settings.ApiKey"));
            });
        }

        [Test]
        public async Task GivenNullHttpClient_WhenGettingNextPot_ThenArgumentNullForHttpClient()
        {
            OrchestratorClient client = new(new OrchestratorSettings { Url = "https://example.com", ApiKey = "dummy-api-key" }, null!, Logger.Object);

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("httpClient"));
        }

        [Test]
        public async Task GivenNullHttpClientAndCancelledToken_WhenGettingNextPot_ThenHttpClientGuardWins()
        {
            OrchestratorClient client = new(new OrchestratorSettings { Url = "https://example.com", ApiKey = "dummy-api-key" }, null!, Logger.Object);

            Assert.That(async () => await client.GetNextPotAccountAsync(CancelledToken()), Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public async Task GivenBadUrlAndNullHttpClient_WhenGettingNextPot_ThenUrlGuardWins()
        {
            OrchestratorClient client = new(new OrchestratorSettings { Url = null!, ApiKey = "dummy-api-key" }, null!, Logger.Object);

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.Url"));
        }

        [Test]
        public void GivenCancelledToken_WhenGettingNextPot_ThenOperationCanceledIsThrown()
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", "dummy-api-key");

            Assert.That(async () => await client.GetNextPotAccountAsync(CancelledToken()), Throws.TypeOf<OperationCanceledException>());
        }

        [Test]
        public async Task GivenValidToken_WhenGettingNextPot_ThenGuardPhaseDoesNotThrowCancellation()
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", "dummy-api-key");

            Assert.That(async () => await client.GetNextPotAccountAsync(CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public async Task GivenNullEmail_WhenUpdating_ThenArgumentNullForEmailAddress()
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", "dummy-api-key");

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.UpdatePotLastOpenedAtAsync(null!, PotOpenedAt, CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("emailAddress"));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\t")]
        public async Task GivenBlankEmail_WhenUpdating_ThenArgumentForEmailAddress(string email)
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", "dummy-api-key");

            ArgumentException exception = await CaptureExceptionAsync<ArgumentException>(
                async () => await client.UpdatePotLastOpenedAtAsync(email, PotOpenedAt, CancellationToken.None));

            Assert.Multiple(() =>
            {
                Assert.That(exception.GetType(), Is.EqualTo(typeof(ArgumentException)));
                Assert.That(exception.ParamName, Is.EqualTo("emailAddress"));
            });
        }

        [Test]
        public async Task GivenNullEmailAndNullUrl_WhenUpdating_ThenEmailGuardWins()
        {
            OrchestratorClient client = CreateClient(httpClient, null, "dummy-api-key");

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.UpdatePotLastOpenedAtAsync(null!, PotOpenedAt, CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("emailAddress"));
        }

        [Test]
        public async Task GivenNullUrl_WhenUpdating_ThenArgumentNullForSettingsUrl()
        {
            OrchestratorClient client = CreateClient(httpClient, null, "dummy-api-key");

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.Url"));
        }

        [Test]
        public async Task GivenNullApiKey_WhenUpdating_ThenArgumentNullForSettingsApiKey()
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", null);

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("settings.ApiKey"));
        }

        [Test]
        public async Task GivenNullHttpClient_WhenUpdating_ThenArgumentNullForHttpClient()
        {
            OrchestratorClient client = new(new OrchestratorSettings { Url = "https://example.com", ApiKey = "dummy-api-key" }, null!, Logger.Object);

            ArgumentNullException exception = await CaptureExceptionAsync<ArgumentNullException>(
                async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancellationToken.None));

            Assert.That(exception.ParamName, Is.EqualTo("httpClient"));
        }

        [Test]
        public void GivenCancelledToken_WhenUpdating_ThenOperationCanceledIsThrown()
        {
            OrchestratorClient client = CreateClient(httpClient, "https://example.com", "dummy-api-key");

            Assert.That(async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancelledToken()), Throws.TypeOf<OperationCanceledException>());
        }

        [Test]
        public void GivenBadSettingsAndCancelledToken_WhenUpdating_ThenSettingsGuardWins()
        {
            OrchestratorClient client = CreateClient(httpClient, string.Empty, "dummy-api-key");

            Assert.That(async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancelledToken()), Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void GivenNullSettingsObject_WhenGettingNextPot_ThenNullReferenceExceptionIsThrown()
        {
            OrchestratorClient client = new(null!, httpClient, Logger.Object);

            Assert.That(async () => await client.GetNextPotAccountAsync(CancellationToken.None), Throws.TypeOf<NullReferenceException>());
        }

        [Test]
        public void GivenNullSettingsObject_WhenUpdating_ThenNullReferenceExceptionIsThrown()
        {
            OrchestratorClient client = new(null!, httpClient, Logger.Object);

            Assert.That(async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancellationToken.None), Throws.TypeOf<NullReferenceException>());
        }

        [Test]
        public void GivenSettingsMutatedAfterGuard_WhenGettingNextPot_ThenCurrentValuesAreUsed()
        {
            OrchestratorSettings settings = new() { Url = "https://example.com", ApiKey = "dummy-api-key" };
            OrchestratorClient client = new(settings, httpClient, Logger.Object);
            settings.ApiKey = string.Empty;

            Assert.That(async () => await client.GetNextPotAccountAsync(CancellationToken.None), Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void GivenSettingsMutatedToValid_WhenGettingNextPot_ThenGuardPasses()
        {
            OrchestratorSettings settings = new();
            OrchestratorClient client = new(settings, httpClient, Logger.Object);
            settings.Url = "https://example.com";
            settings.ApiKey = "dummy-api-key";

            Assert.That(async () => await client.GetNextPotAccountAsync(CancellationToken.None), Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenGuardFailure_WhenGettingNextPot_ThenNoHttpRequestIsSent()
        {
            StubHandler handler = new();
            using HttpClient guardedClient = new(handler);
            OrchestratorClient client = new(new OrchestratorSettings { Url = string.Empty, ApiKey = "dummy-api-key" }, guardedClient, Logger.Object);

            Assert.That(async () => await client.GetNextPotAccountAsync(CancellationToken.None), Throws.TypeOf<ArgumentException>());

            Assert.That(handler.RequestCount, Is.EqualTo(0));
        }

        [Test]
        public void GivenGuardFailure_WhenUpdating_ThenNoHttpRequestIsSent()
        {
            StubHandler handler = new();
            using HttpClient guardedClient = new(handler);
            OrchestratorClient client = new(new OrchestratorSettings { Url = "https://example.com", ApiKey = string.Empty }, guardedClient, Logger.Object);

            Assert.That(async () => await client.UpdatePotLastOpenedAtAsync("test@example.com", PotOpenedAt, CancellationToken.None), Throws.TypeOf<ArgumentException>());

            Assert.That(handler.RequestCount, Is.EqualTo(0));
        }
    }

    internal sealed class StubHandler : HttpMessageHandler
    {
        internal int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(string.Empty)
            });
        }
    }
}
