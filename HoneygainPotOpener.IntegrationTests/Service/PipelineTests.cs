using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.DependencyInjection;

using Moq;

using NuciLog.Core;

using NuciWeb;
using NuciWeb.Automation;

using NUnit.Framework;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.IntegrationTests.Service
{
    [TestFixture]
    public sealed class PipelineTests
    {
        private static readonly DateTimeOffset PotOpenedAt =
            new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private ScriptedHandler handler = null!;
        private HttpClient httpClient = null!;
        private Mock<IWebProcessor> webProcessor = null!;
        private Mock<ILogger> logger = null!;
        private List<string> interactions = null!;
        private ServiceProvider serviceProvider = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new ScriptedHandler
            {
                StatusCode = HttpStatusCode.OK,
                Body = CreateAccountBody()
            };
            httpClient = new HttpClient(handler);
            webProcessor = new Mock<IWebProcessor>(MockBehavior.Strict);
            logger = new Mock<ILogger>(MockBehavior.Strict);
            interactions = [];
        }

        [TearDown]
        public void TearDown()
        {
            serviceProvider?.Dispose();
            httpClient.Dispose();
        }

        [Test]
        public async Task GivenAFullComposition_WhenThePipelineRuns_ThenTheAccountIsFetchedOpenedAndTimestamped()
        {
            ConfigureSuccessfulFlow();
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);
            ConfigureLogging();

            AccountCredentials? credentials =
                await serviceProvider.GetRequiredService<IOrchestratorClient>()
                    .GetNextPotAccountAsync(CancellationToken.None);

            Assert.That(credentials!.EmailAddress, Is.EqualTo("dummy@example.com"));

            ExecutionReport report = await serviceProvider.GetRequiredService<IBotService>().RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(handler.Request!.Method, Is.EqualTo(HttpMethod.Put));
                Assert.That(interactions, Is.EqualTo(
                    new[]
                    {
                        "Navigate", "Wait for cookies", "Inspect cookies",
                        "Enter email", "Enter password", "Submit login", "Wait for dashboard",
                        "Inspect reward", "Claim reward", "Wait for pot", "Inspect pot", "Open pot"
                    }));
            });
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenNoAccountLeft_WhenThePipelineChecks_ThenNoBrowserInteractionHappens()
        {
            handler.StatusCode = HttpStatusCode.NotFound;
            handler.Body = "{ \"success\": false, \"message\": \"The requested resource was not found.\", \"code\": \"NOT_FOUND\" }";
            ConfigureLogging();
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);

            AccountCredentials? credentials =
                await serviceProvider.GetRequiredService<IOrchestratorClient>()
                    .GetNextPotAccountAsync(CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(credentials, Is.Null);
                Assert.That(interactions, Is.Empty);
                Assert.That(handler.RequestCount, Is.EqualTo(1));
            });
        }

        [Test]
        public void GivenTheComposition_WhenResolvingServices_ThenTheRegisteredInstancesAreSingletons()
        {
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);

            IBotService first = serviceProvider.GetRequiredService<IBotService>();
            IBotService second = serviceProvider.GetRequiredService<IBotService>();

            Assert.That(object.ReferenceEquals(first, second), Is.True);
        }

        [Test]
        public void GivenTheComposition_WhenBuilding_ThenEveryRequiredServiceIsAvailable()
        {
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);

            Assert.Multiple(() =>
            {
                Assert.That(serviceProvider.GetService<IBotService>(), Is.Not.Null);
                Assert.That(serviceProvider.GetService<IOrchestratorClient>(), Is.Not.Null);
                Assert.That(serviceProvider.GetService<IHoneygainProcessor>(), Is.Not.Null);
                Assert.That(serviceProvider.GetService<AccountCredentials>(), Is.Not.Null);
                Assert.That(serviceProvider.GetService<TimeProvider>(), Is.Not.Null);
                Assert.That(serviceProvider.GetService<ILogger>(), Is.Not.Null);
            });
        }

        [Test]
        public void GivenAnUnusedComposition_WhenDisposed_ThenDisposalDoesNotThrow()
        {
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);

            Assert.That(() => serviceProvider.Dispose(), Throws.Nothing);
        }

        [Test]
        public async Task GivenACompleteBotRun_WhenRunning_ThenTheTimestampRequestTargetsTheFetchedAccount()
        {
            ConfigureSuccessfulFlow();
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);
            ConfigureLogging();

            ExecutionReport report = await serviceProvider.GetRequiredService<IBotService>().RunAsync();

            string body = handler.Request!.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(handler.Request!.Method, Is.EqualTo(HttpMethod.Put));
                Assert.That(handler.Request.RequestUri!.PathAndQuery, Does.Contain("/Accounts/dummy%40example.com"));
                Assert.That(body, Does.Contain("2026-12-15T10:30:00"));
                Assert.That(handler.Request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer dummy-api-key"));
                Assert.That(handler.RequestCount, Is.EqualTo(1));
            });
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenACompleteBotRun_WhenInspectingTheReport_ThenNoFailuresAreRecorded()
        {
            ConfigureSuccessfulFlow();
            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);
            ConfigureLogging();

            ExecutionReport report = await serviceProvider.GetRequiredService<IBotService>().RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(report.FailedOperations, Is.Empty);
            });
        }

        [Test]
        public async Task GivenLoginFailure_WhenRunningThePipeline_ThenTheFailureIsReported()
        {
            InvalidOperationException exception = new("Navigation failed.");
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"))
                .Throws(exception);
            webProcessor.Setup(processor => processor.IsElementVisible(Select.ByXPath("//span[text()='Claim reward']/../../../../../button")))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(false);
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(Select.ByXPath("//span[text()='Open Lucky Pot']/../../..")))
                .Callback(() => interactions.Add("Wait for pot"));
            webProcessor.Setup(processor => processor.IsElementVisible(Select.ByXPath("//span[text()='Open Lucky Pot']/../../..")))
                .Callback(() => interactions.Add("Inspect pot"))
                .Returns(false);

            serviceProvider = BuildServiceProvider(new AccountCredentials("dummy@example.com", "dummy-password"), httpClient, webProcessor.Object, logger.Object);
            ConfigureLogging();

            ExecutionReport report = await serviceProvider.GetRequiredService<IBotService>().RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[] { MyOperation.LogIn.Name, MyOperation.OpenPot.Name }));
            });
            webProcessor.VerifyAll();
        }

        private void ConfigureSuccessfulFlow()
        {
            string cookieSelector = Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]");
            string rewardSelector = Select.ByXPath("//span[text()='Claim reward']/../../../../../button");
            string potSelector = Select.ByXPath("//span[text()='Open Lucky Pot']/../../..");

            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(cookieSelector))
                .Callback(() => interactions.Add("Wait for cookies"));
            webProcessor.Setup(processor => processor.IsElementVisible(cookieSelector))
                .Callback(() => interactions.Add("Inspect cookies"))
                .Returns(false);
            webProcessor.Setup(processor => processor.SetText(Select.ById("email"), "dummy@example.com"))
                .Callback(() => interactions.Add("Enter email"));
            webProcessor.Setup(processor => processor.SetText(Select.ById("password"), "dummy-password"))
                .Callback(() => interactions.Add("Enter password"));
            webProcessor.Setup(processor => processor.Click(Select.ByXPath("//form/button")))
                .Callback(() => interactions.Add("Submit login"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(Select.ById("traffic-legend-container")))
                .Callback(() => interactions.Add("Wait for dashboard"));
            webProcessor.Setup(processor => processor.IsElementVisible(rewardSelector))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(true);
            webProcessor.Setup(processor => processor.Click(rewardSelector))
                .Callback(() => interactions.Add("Claim reward"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(potSelector))
                .Callback(() => interactions.Add("Wait for pot"));
            webProcessor.Setup(processor => processor.IsElementVisible(potSelector))
                .Callback(() => interactions.Add("Inspect pot"))
                .Returns(true);
            webProcessor.Setup(processor => processor.Click(potSelector))
                .Callback(() => interactions.Add("Open pot"));
        }

        private void ConfigureLogging()
        {
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>()));
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<string>()));
            logger.Setup(log => log.Info(
                It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<IEnumerable<LogInfo>>()));
            logger.Setup(log => log.Warn(
                It.IsAny<Operation>(),
                It.IsAny<OperationStatus>(),
                It.IsAny<Exception>(),
                It.IsAny<IEnumerable<LogInfo>>()));
            logger.Setup(log => log.Error(
                It.IsAny<Operation>(),
                It.IsAny<OperationStatus>(),
                It.IsAny<Exception>(),
                It.IsAny<IEnumerable<LogInfo>>()));
        }

        private static ServiceProvider BuildServiceProvider(
            AccountCredentials credentials,
            HttpClient client,
            IWebProcessor webProcessor,
            ILogger logger)
            => new ServiceCollection()
                .AddSingleton(credentials)
                .AddSingleton(new OrchestratorSettings
                {
                    Url = "https://example.com",
                    ApiKey = "dummy-api-key"
                })
                .AddSingleton(client)
                .AddSingleton(webProcessor)
                .AddSingleton(logger)
                .AddSingleton<TimeProvider>(new FixedTimeProvider(PotOpenedAt))
                .AddSingleton<IHoneygainProcessor, HoneygainProcessor>()
                .AddSingleton<IOrchestratorClient, OrchestratorClient>()
                .AddSingleton<IBotService, BotService>()
                .BuildServiceProvider(new ServiceProviderOptions
                {
                    ValidateOnBuild = true,
                    ValidateScopes = true
                });

        private static string CreateAccountBody()
            => "{ \"success\": true, \"code\": \"SUCCESS\", \"email\": \"dummy@example.com\", \"password\": \"dummy-password\" }";
    }
}
