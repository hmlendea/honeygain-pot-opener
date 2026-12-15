using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Moq;

using NuciLog.Core;

using NUnit.Framework;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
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
        private const string NotFoundBody = "{ \"success\": false, \"message\": \"Not found.\", \"code\": \"NOT_FOUND\" }";
        private const string UnauthorisedBody = "{ \"success\": false, \"message\": \"Denied.\", \"code\": \"UNAUTHORIZED\" }";
        private const string GenericErrorBody = "{ \"success\": false, \"message\": \"Error.\", \"code\": \"ERROR\" }";
        private const string SuccessBody = "{ \"success\": true, \"code\": \"SUCCESS\" }";

        private static readonly DateTimeOffset PotOpenedAt =
            new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private ScriptedHandler handler = null!;
        private HttpClient httpClient = null!;
        private OrchestratorClient client = null!;
        private Mock<ILogger> logger = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new ScriptedHandler
            {
                StatusCode = HttpStatusCode.OK,
                Body = CreateSuccessfulResponse()
            };
            httpClient = new HttpClient(handler);
            OrchestratorSettings settings = new()
            {
                ApiKey = ApiKeyValue,
                Url = OrchestratorUrl
            };
            logger = new Mock<ILogger>(MockBehavior.Strict);
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>()));
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<IEnumerable<LogInfo>>()));
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<LogInfo[]>()));
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<string>()));
            logger.Setup(log => log.Error(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>()));
            client = new OrchestratorClient(settings, httpClient, logger.Object);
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
            logger.Verify(log => log.Info(
                It.Is<Operation>(operation => operation.Name == MyOperation.RetrieveCredentials.Name),
                It.Is<OperationStatus>(status => status.Name == OperationStatus.Started.Name)), Times.Once);
            logger.Verify(log => log.Info(
                It.Is<Operation>(operation => operation.Name == MyOperation.RetrieveCredentials.Name),
                It.Is<OperationStatus>(status => status.Name == OperationStatus.Success.Name),
                It.Is<IEnumerable<LogInfo>>(infos => infos.Any(info => info.Value == AccountEmail)
                    && infos.All(info => info.Value != AccountPassword))), Times.Once);
        }

        [Test]
        public async Task GivenNoAccountLeftToday_WhenRequestingTheNextPot_ThenNullIsReturned()
        {
            handler.StatusCode = HttpStatusCode.NotFound;
            handler.Body = CreateNotFoundResponse();

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account, Is.Null);
            logger.Verify(log => log.Info(
                It.Is<Operation>(operation => operation.Name == MyOperation.RetrieveCredentials.Name),
                It.Is<OperationStatus>(status => status.Name == OperationStatus.Success.Name),
                "No account available"), Times.Once);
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

        [Test]
        public async Task GivenAnAvailableAccount_WhenRequestingTheNextPot_ThenNoBodyIsSent()
        {
            await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(handler.Request!.Content, Is.Null);
        }

        [Test]
        public async Task GivenAnAvailableAccount_WhenRequestingTheNextPot_ThenTheRequestTargetsTheConfiguredHost()
        {
            await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(handler.Request!.RequestUri!.Scheme, Is.EqualTo("https"));
                Assert.That(handler.Request.RequestUri.Host, Is.EqualTo("example.com"));
            });
        }

        [TestCase(HttpStatusCode.BadRequest, GenericErrorBody)]
        [TestCase(HttpStatusCode.Unauthorized, UnauthorisedBody)]
        [TestCase(HttpStatusCode.Forbidden, UnauthorisedBody)]
        [TestCase(HttpStatusCode.InternalServerError, GenericErrorBody)]
        [TestCase(HttpStatusCode.BadGateway, GenericErrorBody)]
        [TestCase(HttpStatusCode.ServiceUnavailable, GenericErrorBody)]
        [TestCase(HttpStatusCode.Found, "")]
        [TestCase(HttpStatusCode.NoContent, "")]
        [TestCase(HttpStatusCode.OK, "")]
        [TestCase(HttpStatusCode.OK, "   ")]
        [TestCase(HttpStatusCode.OK, "null")]
        [TestCase(HttpStatusCode.OK, "{}")]
        [TestCase(HttpStatusCode.OK, "[]")]
        [TestCase(HttpStatusCode.OK, "not json at all")]
        [TestCase(HttpStatusCode.NotFound, GenericErrorBody)]
        [TestCase(HttpStatusCode.OK, NotFoundBody)]
        public void GivenAnUnexpectedOrMissingResponse_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown(
            HttpStatusCode statusCode,
            string body)
        {
            handler.StatusCode = statusCode;
            handler.Body = body;

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("   ")]
        public void GivenAMissingEmail_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown(string email)
        {
            handler.Body = string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"",
                email,
                "\", \"password\": \"",
                AccountPassword,
                "\" }");

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("   ")]
        public void GivenAMissingPassword_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown(string password)
        {
            handler.Body = string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"",
                AccountEmail,
                "\", \"password\": \"",
                password,
                "\" }");

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [TestCase("not-a-guid")]
        [TestCase("00000000-0000-0000-0000")]
        public void GivenAnInvalidAccountIdentifier_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown(
            string accountId)
        {
            handler.Body = string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"accountId\": \"",
                accountId,
                "\", \"email\": \"",
                AccountEmail,
                "\", \"password\": \"",
                AccountPassword,
                "\" }");

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenANullAccountIdentifier_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown()
        {
            handler.Body =
                "{ \"success\": true, \"code\": \"SUCCESS\", \"accountId\": null, \"email\": \"test@example.com\", \"password\": \"dummy-password\" }";

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [TestCase("\"2026-12-15T10:30:00Z\"")]
        [TestCase("\"2026-12-15T10:30:00+02:00\"")]
        [TestCase("\"2026-12-15T10:30:00\"")]
        [TestCase("null")]
        public void GivenAPotTimestamp_WhenRequestingTheNextPot_ThenTheRequestSucceeds(string potLastOpenedAt)
        {
            handler.Body = string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"",
                AccountEmail,
                "\", \"password\": \"",
                AccountPassword,
                "\", \"potLastOpenedAt\": ",
                potLastOpenedAt,
                " }");

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.Nothing);
        }

        [Test]
        public void GivenAnUnparsablePotTimestamp_WhenRequestingTheNextPot_ThenAnInvalidOperationExceptionIsThrown()
        {
            handler.Body = string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"",
                AccountEmail,
                "\", \"password\": \"",
                AccountPassword,
                "\", \"potLastOpenedAt\": \"not-a-date\" }");

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [TestCase("{ \"email\": \"test@example.com\", \"password\": \"dummy-password\" }")]
        [TestCase("{ \"success\": true, \"email\": \"test@example.com\", \"password\": \"dummy-password\" }")]
        [TestCase("{ \"success\": true, \"code\": \"OTHER\", \"email\": \"test@example.com\", \"password\": \"dummy-password\" }")]
        public async Task GivenCredentialOnlyBody_WhenRequestingTheNextPot_ThenTheCredentialsAreReturned(string body)
        {
            handler.Body = body;

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account!.EmailAddress, Is.EqualTo(AccountEmail));
        }

        [Test]
        public void GivenATransportFailure_WhenRequestingTheNextPot_ThenTheTransportExceptionPropagates()
        {
            handler.Exception = new HttpRequestException("The network is unavailable.");

            Assert.That(
                async () => await client.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<HttpRequestException>());
        }

        [Test]
        public void GivenACancelledToken_WhenRequestingTheNextPot_ThenNoHttpRequestIsSent()
        {
            using CancellationTokenSource source = new();
            source.Cancel();

            Assert.That(
                async () => await client.GetNextPotAccountAsync(source.Token),
                Throws.TypeOf<OperationCanceledException>());
            Assert.That(handler.Request, Is.Null);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void GivenAnEmptyUrl_WhenRequestingTheNextPot_ThenAnArgumentExceptionIsThrown(string url)
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = url, ApiKey = ApiKeyValue },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void GivenANullUrl_WhenRequestingTheNextPot_ThenAnArgumentNullExceptionIsThrown()
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = null!, ApiKey = ApiKeyValue },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<ArgumentNullException>());
        }

        [TestCase("")]
        [TestCase("   ")]
        public void GivenAnEmptyApiKey_WhenRequestingTheNextPot_ThenAnArgumentExceptionIsThrown(string apiKey)
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = OrchestratorUrl, ApiKey = apiKey },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void GivenANullApiKey_WhenRequestingTheNextPot_ThenAnArgumentNullExceptionIsThrown()
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = OrchestratorUrl, ApiKey = null! },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<ArgumentNullException>());
        }

        [TestCase("not-a-url")]
        [TestCase("://missing-scheme")]
        public void GivenAMalformedUrl_WhenRequestingTheNextPot_ThenTheUrlExceptionPropagates(string url)
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = url, ApiKey = ApiKeyValue },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<UriFormatException>());
        }

        [Test]
        public void GivenAMissingHttpClient_WhenRequestingTheNextPot_ThenAnArgumentNullExceptionIsThrown()
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = OrchestratorUrl, ApiKey = ApiKeyValue },
                null!,
                logger.Object);

            Assert.That(
                async () => await subject.GetNextPotAccountAsync(CancellationToken.None),
                Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public async Task GivenPotOpenedAt_WhenUpdatingIt_ThenTheRequestIsJsonEncoded()
        {
            handler.Body = SuccessBody;

            await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(
                    handler.Request!.Content!.Headers.ContentType!.MediaType,
                    Is.EqualTo("application/json"));
                Assert.That(handler.Request.Headers.GetValues("X-Client-ID"), Is.Not.Empty);
            });
        }

        [Test]
        public async Task GivenPotOpenedAtWithAnOffset_WhenUpdatingIt_ThenTheOffsetIsPreserved()
        {
            handler.Body = SuccessBody;
            DateTimeOffset offsetValue =
                new(2026, 12, 15, 10, 30, 0, TimeSpan.FromHours(2));

            await client.UpdatePotLastOpenedAtAsync(AccountEmail, offsetValue, CancellationToken.None);

            string body = await handler.Request!.Content!.ReadAsStringAsync();

            Assert.That(body, Does.Contain("2026-12-15T10:30:00+02:00"));
        }

        [TestCase("test@example.com")]
        [TestCase("Angetenar@example.org")]
        [TestCase("john.doe@example.net")]
        public async Task GivenAnEmailAddress_WhenUpdatingPotOpenedAt_ThenTheEscapedAddressIsUsedInThePath(string email)
        {
            handler.Body = SuccessBody;

            await client.UpdatePotLastOpenedAtAsync(email, PotOpenedAt, CancellationToken.None);

            Assert.That(
                handler.Request!.RequestUri!.AbsolutePath,
                Is.EqualTo(string.Concat("/Accounts/", Uri.EscapeDataString(email), "/pot-last-opened-at")));
        }

        [Test]
        public async Task GivenSpecialCharactersInTheEmail_WhenUpdatingPotOpenedAt_ThenTheyAreEscaped()
        {
            handler.Body = SuccessBody;

            await client.UpdatePotLastOpenedAtAsync("a+b&c d@example.com", PotOpenedAt, CancellationToken.None);

            Assert.That(handler.Request!.RequestUri!.AbsolutePath, Does.Contain("%2B"));
        }

        [TestCase(HttpStatusCode.BadRequest, GenericErrorBody)]
        [TestCase(HttpStatusCode.Unauthorized, UnauthorisedBody)]
        [TestCase(HttpStatusCode.Forbidden, UnauthorisedBody)]
        [TestCase(HttpStatusCode.NotFound, NotFoundBody)]
        [TestCase(HttpStatusCode.InternalServerError, GenericErrorBody)]
        [TestCase(HttpStatusCode.NoContent, "")]
        [TestCase(HttpStatusCode.OK, "")]
        [TestCase(HttpStatusCode.OK, "   ")]
        [TestCase(HttpStatusCode.OK, "null")]
        [TestCase(HttpStatusCode.OK, "[]")]
        [TestCase(HttpStatusCode.OK, "not json")]
        [TestCase(HttpStatusCode.OK, "[]")]
        public void GivenAnUnexpectedResponse_WhenUpdatingPotOpenedAt_ThenAnInvalidOperationExceptionIsThrown(
            HttpStatusCode statusCode,
            string body)
        {
            handler.StatusCode = statusCode;
            handler.Body = body;

            Assert.That(
                async () => await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public async Task GivenAnErrorCodeInASuccessBody_WhenUpdatingPotOpenedAt_ThenTheUpdateIsAccepted()
        {
            handler.StatusCode = HttpStatusCode.OK;
            handler.Body = GenericErrorBody;

            await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None);

            Assert.That(handler.Request!.Method, Is.EqualTo(HttpMethod.Put));
        }

        [Test]
        public void GivenATransportFailure_WhenUpdatingPotOpenedAt_ThenTheTransportExceptionPropagates()
        {
            handler.Exception = new HttpRequestException("The network is unavailable.");

            Assert.That(
                async () => await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None),
                Throws.TypeOf<HttpRequestException>());
        }

        [Test]
        public void GivenACancelledToken_WhenUpdatingPotOpenedAt_ThenNoHttpRequestIsSent()
        {
            using CancellationTokenSource source = new();
            source.Cancel();

            Assert.That(
                async () => await client.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, source.Token),
                Throws.TypeOf<OperationCanceledException>());
            Assert.That(handler.Request, Is.Null);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void GivenAnEmptyEmailAddress_WhenUpdatingPotOpenedAt_ThenAnArgumentExceptionIsThrown(string email)
        {
            Assert.That(
                async () => await client.UpdatePotLastOpenedAtAsync(email, PotOpenedAt, CancellationToken.None),
                Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void GivenANullEmailAddress_WhenUpdatingPotOpenedAt_ThenAnArgumentNullExceptionIsThrown()
        {
            Assert.That(
                async () => await client.UpdatePotLastOpenedAtAsync(null!, PotOpenedAt, CancellationToken.None),
                Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public void GivenAMissingUrl_WhenUpdatingPotOpenedAt_ThenAnArgumentExceptionIsThrown()
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = string.Empty, ApiKey = ApiKeyValue },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None),
                Throws.ArgumentException);
        }

        [Test]
        public void GivenAMissingApiKey_WhenUpdatingPotOpenedAt_ThenAnArgumentExceptionIsThrown()
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = OrchestratorUrl, ApiKey = string.Empty },
                httpClient, logger.Object);

            Assert.That(
                async () => await subject.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None),
                Throws.ArgumentException);
        }

        [Test]
        public void GivenAMissingHttpClient_WhenUpdatingPotOpenedAt_ThenAnArgumentNullExceptionIsThrown()
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = OrchestratorUrl, ApiKey = ApiKeyValue },
                null!,
                logger.Object);

            Assert.That(
                async () => await subject.UpdatePotLastOpenedAtAsync(AccountEmail, PotOpenedAt, CancellationToken.None),
                Throws.TypeOf<ArgumentNullException>());
        }

        [TestCase("https://example.com", "/Accounts/next-pot")]
        [TestCase("https://example.com/", "/Accounts/next-pot")]
        public async Task GivenAVariantBaseUrl_WhenRequestingTheNextPot_ThenTheEndpointIsStillReached(string url, string endpoint)
        {
            OrchestratorClient subject = new(
                new OrchestratorSettings { Url = url, ApiKey = ApiKeyValue },
                httpClient, logger.Object);

            await subject.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(handler.Request!.RequestUri!.AbsolutePath, Does.Contain(endpoint));
        }

        [Test]
        public async Task GivenASuccessBodyWithExtraFields_WhenRequestingTheNextPot_ThenTheCredentialsAreReturned()
        {
            handler.Body = string.Concat(
                CreateSuccessfulResponse().TrimEnd('}'),
                ", \"unknownField\": 42, \"nested\": { \"a\": [1, 2, 3] } }");

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account!.Password, Is.EqualTo(AccountPassword));
        }

        [Test]
        public async Task GivenAUnicodeEmail_WhenRequestingTheNextPot_ThenTheCredentialsAreReturned()
        {
            handler.Body =
                "{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"il\\u0103rion@example.com\", \"password\": \"dummy-password\" }";

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account!.EmailAddress, Is.EqualTo("ilărion@example.com"));
        }

        [Test]
        public async Task GivenAResponseWithBomPrefix_WhenRequestingTheNextPot_ThenTheCredentialsAreReturned()
        {
            handler.Body = string.Concat('\uFEFF', CreateSuccessfulResponse());

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account!.EmailAddress, Is.EqualTo(AccountEmail));
        }

        [Test]
        public async Task GivenALargeResponseBody_WhenRequestingTheNextPot_ThenTheCredentialsAreReturned()
        {
            StringBuilder builder = new("{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"test@example.com\", \"password\": \"dummy-password\"");

            for (int index = 0; index < 256; index++)
            {
                builder.Append(string.Concat(", \"filler", index, "\": \"placeholder\""));
            }

            handler.Body = string.Concat(builder.ToString(), " }");

            AccountCredentials? account = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(account!.EmailAddress, Is.EqualTo(AccountEmail));
        }

        [Test]
        public async Task GivenRepeatedRequests_WhenRequestingTheNextPot_ThenEachRequestReachesTheEndpoint()
        {
            AccountCredentials? first = await client.GetNextPotAccountAsync(CancellationToken.None);
            AccountCredentials? second = await client.GetNextPotAccountAsync(CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(first!.EmailAddress, Is.EqualTo(second!.EmailAddress));
                Assert.That(handler.RequestCount, Is.EqualTo(2));
            });
        }

        private static string CreateSuccessfulResponse()
            => string.Concat(
                "{ \"success\": true, \"code\": \"SUCCESS\", \"accountId\": \"00000000-0000-0000-0000-000000000001\", \"email\": \"",
                AccountEmail,
                "\", \"password\": \"",
                AccountPassword,
                "\", \"potLastOpenedAt\": null }");

        private static string CreateNotFoundResponse()
            => NotFoundBody;
    }
}
