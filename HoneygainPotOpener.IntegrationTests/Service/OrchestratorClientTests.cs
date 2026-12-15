using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.IntegrationTests.Service
{
    [TestFixture]
    public sealed class OrchestratorClientTests
    {
        private const string AccountEmail = "test@example.com";
        private const string AccountPassword = "dummy-password";
        private const string ApiKeyValue = "dummy-api-key";
        private const string OrchestratorUrl = "https://example.com";

        private static readonly DateTimeOffset PotOpenedAt =
            new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private ScriptedHandler handler = null!;
        private HttpClient httpClient = null!;
        private OrchestratorClient client = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new ScriptedHandler
            {
                StatusCode = HttpStatusCode.OK,
                Body = CreateSuccessfulResponse()
            };
            httpClient = new HttpClient(handler);
            OrchestratorSettings settings = new OrchestratorSettings
            {
                ApiKey = ApiKeyValue,
                Url = OrchestratorUrl
            };
            client = new OrchestratorClient(settings, httpClient);
        }

        [TearDown]
        public void TearDown() => httpClient.Dispose();

        [Test]
        public async Task GivenAnAvailableAccount_WhenRequestingTheNextPot_ThenCredentialsAreReturned()
        {
            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(account, Is.Not.Null);
                Assert.That(account!.EmailAddress, Is.EqualTo(AccountEmail));
                Assert.That(account.Password, Is.EqualTo(AccountPassword));
                Assert.That(handler.Request!.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(handler.Request.RequestUri!.PathAndQuery, Does.Contain("/Accounts/next-pot"));
                Assert.That(handler.Request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer dummy-api-key"));
                Assert.That(handler.Request.Headers.GetValues("X-Client-ID").Single(), Is.EqualTo("HoneygainPotOpener"));
            });
        }

        [Test]
        public async Task GivenNoAccountLeftToday_WhenRequestingTheNextPot_ThenNullIsReturned()
        {
            handler.StatusCode = HttpStatusCode.NotFound;
            handler.Body = CreateNotFoundResponse();

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account, Is.Null);
        }

        [Test]
        public void GivenAnUnsuccessfulResponse_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown()
        {
            handler.Body = "{ \"success\": false, \"code\": \"ERROR\" }";

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenAMalformedResponse_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown()
        {
            handler.Body = "{ not json";

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public async Task GivenPotOpenedAt_WhenUpdatingIt_ThenTheTimestampIsSentToTheOrchestrator()
        {
            handler.Body = "{ \"success\": true, \"code\": \"SUCCESS\" }";

            await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None);

            string body = await handler.Request!.Content!.ReadAsStringAsync();

            Assert.Multiple(() =>
            {
                Assert.That(handler.Request.Method, Is.EqualTo(HttpMethod.Put));
                Assert.That(handler.Request.RequestUri!.PathAndQuery, Does.Contain("/Accounts/test%40example.com/pot-last-opened-at"));
                Assert.That(handler.Request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer dummy-api-key"));
                Assert.That(body, Does.Contain("potLastOpenedAt"));
                Assert.That(body, Does.Contain("2026-12-15T10:30:00"));
            });
        }

        [Test]
        public void GivenAnUnsuccessfulResponse_WhenUpdatingPotOpenedAt_ThenAnInvalidOperationExceptionIsThrown()
        {
            handler.StatusCode = HttpStatusCode.InternalServerError;
            handler.Body = "{ \"success\": false, \"code\": \"ERROR\" }";

            Assert.That(
                async () => await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        private static string CreateSuccessfulResponse()
            => string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"accountId\": \"00000000-0000-0000-0000-000000000001\", \"email\": \"",
                AccountEmail,
                "\", \"password\": \"",
                AccountPassword,
                "\", \"potLastOpenedAt\": null }");

        private static string CreateNotFoundResponse()
            => "{ \"success\": false, \"message\": \"The requested resource was not found.\", \"code\": \"NOT_FOUND\" }";
    }
}
