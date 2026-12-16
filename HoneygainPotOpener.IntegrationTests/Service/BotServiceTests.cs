using System;
using System.Collections.Generic;
using System.Linq;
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
    public sealed class BotServiceTests
    {
        private static string CookieSelector =>
            Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]");

        private static string RewardSelector =>
            Select.ByXPath("//span[text()='Claim reward']/../../../../../button");

        private static string PotSelector =>
            Select.ByXPath("//span[text()='Open Lucky Pot']/../../..");

        private static readonly DateTimeOffset PotOpenedAt =
            new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private Mock<IWebProcessor> webProcessor = null!;
        private Mock<IOrchestratorClient> orchestratorClient = null!;
        private Mock<ILogger> logger = null!;
        private List<string> interactions = null!;
        private ServiceProvider serviceProvider = null!;
        private IBotService botService = null!;

        [SetUp]
        public void SetUp()
        {
            webProcessor = new(MockBehavior.Strict);
            orchestratorClient = new(MockBehavior.Strict);
            logger = new(MockBehavior.Strict);
            interactions = [];
            serviceProvider = BuildServiceProvider(webProcessor.Object, orchestratorClient.Object, logger.Object);
            botService = serviceProvider.GetRequiredService<IBotService>();
            ConfigureLogging();
        }

        [TearDown]
        public async Task TearDown() => serviceProvider.Dispose();

        [Test]
        public async Task GivenAFullyAvailableDashboard_WhenRunning_ThenTheReportIsSuccessful()
        {
            ConfigureLogin(true);
            ConfigureDashboard(true, true);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(report.FailedOperations, Is.Empty);
            });
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenNoRewardAndNoPot_WhenRunning_ThenOnlyThePotFailureIsReported()
        {
            ConfigureLogin(false);
            ConfigureDashboard(false, false);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(
                    report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[] { MyOperation.OpenPot.Name }));
            });
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenAllOperationsFailing_WhenRunning_ThenTheLoginRewardAndPotFailuresAreReported()
        {
            ConfigureLogin(false);
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"))
                .Throws(new InvalidOperationException("Navigation failed."));
            webProcessor.Setup(processor => processor.IsElementVisible(RewardSelector))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(false);
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(PotSelector))
                .Callback(() => interactions.Add("Wait for pot"));
            webProcessor.Setup(processor => processor.IsElementVisible(PotSelector))
                .Callback(() => interactions.Add("Inspect pot"))
                .Returns(false);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(
                    report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[]
                    {
                        MyOperation.LogIn.Name,
                        MyOperation.OpenPot.Name
                    }));
            });
            orchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    It.IsAny<string>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task GivenAPotIsOpened_WhenRunning_ThenTheTimestampUsesTheInjectedClock()
        {
            ConfigureLogin(false);
            ConfigureDashboard(true, true);

            await botService.RunAsync();

            orchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    "dummy@example.com",
                    PotOpenedAt,
                    CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task GivenAPotIsOpened_WhenRunning_ThenTheTimestampIsReportedBeforeThePotIsClosed()
        {
            ConfigureLogin(false);
            ConfigureDashboard(true, true);

            await botService.RunAsync();

            Assert.That(
                interactions,
                Is.EqualTo(new[]
                {
                    "Navigate", "Wait for cookies", "Inspect cookies",
                    "Enter email", "Enter password", "Submit login", "Wait for dashboard",
                    "Inspect reward", "Claim reward", "Wait for pot", "Inspect pot",
                    "Open pot", "Update pot timestamp"
                }));
        }

        [Test]
        public async Task GivenNoPotAvailable_WhenRunning_ThenTheTimestampIsNeverSent()
        {
            ConfigureLogin(false);
            ConfigureDashboard(true, false);

            await botService.RunAsync();

            orchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    It.IsAny<string>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task GivenAnAdditionalFreshService_WhenRunning_ThenThePipelineIsRepeatable()
        {
            ConfigureLogin(true);
            ConfigureDashboard(true, true);

            ExecutionReport first = await botService.RunAsync();
            ExecutionReport second = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(first.IsSuccessful, Is.True);
                Assert.That(second.IsSuccessful, Is.True);
            });
        }

        [Test]
        public async Task GivenAnInjectedLogger_WhenRunning_ThenTheCredentialsAreMaskedInLogInformation()
        {
            ConfigureLogin(false);
            ConfigureDashboard(true, true);

            await botService.RunAsync();

            logger.Verify(log => log.Info(
                It.IsAny<Operation>(),
                It.IsAny<OperationStatus>(),
                It.Is<IEnumerable<LogInfo>>(infos => infos.All(info => info.Value != "dummy-password"))),
                Times.AtLeastOnce);
            logger.Verify(log => log.Info(
                It.IsAny<Operation>(),
                It.IsAny<OperationStatus>(),
                It.Is<IEnumerable<LogInfo>>(infos => infos.Any(info => info.Value == "dummy@example.com"))),
                Times.AtLeastOnce);
        }

        [Test]
        public async Task GivenAnInjectedClock_WhenRunning_ThenTheClockIsOnlyConsultedForTheTimestamp()
        {
            ConfigureLogin(false);
            ConfigureDashboard(true, true);

            await botService.RunAsync();

            orchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    It.Is<string>(email => email == "dummy@example.com"),
                    It.Is<DateTimeOffset>(value => value == PotOpenedAt),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [TestCase(true, true, true)]
        [TestCase(true, true, false)]
        [TestCase(true, false, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        [TestCase(false, true, false)]
        [TestCase(false, false, true)]
        [TestCase(false, false, false)]
        public async Task GivenDashboardAvailability_WhenRunning_ThenThePipelineHandlesEveryOperation(
            bool hasCookies,
            bool hasReward,
            bool hasPot)
        {
            ConfigureLogin(hasCookies);
            ConfigureDashboard(hasReward, hasPot);
            List<string> expectedInteractions = BuildLoginInteractions(hasCookies);
            expectedInteractions.Add("Inspect reward");

            if (hasReward)
            {
                expectedInteractions.Add("Claim reward");
            }

            expectedInteractions.AddRange(["Wait for pot", "Inspect pot"]);

            if (hasPot)
            {
                expectedInteractions.Add("Open pot");
                expectedInteractions.Add("Update pot timestamp");
            }

            await botService.RunAsync();

            Assert.That(interactions, Is.EqualTo(expectedInteractions));
            VerifyLogging(false, !hasReward, !hasPot);
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenNavigationFailure_WhenRunning_ThenRewardsAndPotAreStillProcessed()
        {
            InvalidOperationException exception = new("The dashboard is unavailable.");
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"))
                .Throws(exception);
            ConfigureDashboard(true, true);

            Assert.That(async () => await botService.RunAsync(), Throws.Nothing);
            Assert.That(
                interactions,
                Is.EqualTo(new[]
                {
                    "Navigate", "Inspect reward", "Claim reward",
                    "Wait for pot", "Inspect pot", "Open pot",
                    "Update pot timestamp"
                }));
            VerifyLogging(true, false, false);
            VerifyError(MyOperation.LogIn, exception);
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenRewardClickFailure_WhenRunning_ThenThePotIsStillOpened()
        {
            InvalidOperationException exception = new("The reward button is unavailable.");
            ConfigureLogin(false);
            ConfigureDashboard(true, true);
            webProcessor.Setup(processor => processor.Click(RewardSelector))
                .Callback(() => interactions.Add("Claim reward"))
                .Throws(exception);
            List<string> expectedInteractions = BuildLoginInteractions(false);
            expectedInteractions.AddRange(
                ["Inspect reward", "Claim reward", "Wait for pot", "Inspect pot", "Open pot", "Update pot timestamp"]);

            Assert.That(async () => await botService.RunAsync(), Throws.Nothing);
            Assert.That(interactions, Is.EqualTo(expectedInteractions));
            VerifyLogging(false, true, false);
            logger.Verify(log => log.Warn(
                It.Is<Operation>(operation => operation.Name == "ClaimReward"),
                It.Is<OperationStatus>(status => status.Name == "Failure"),
                exception,
                It.IsAny<IEnumerable<LogInfo>>()), Times.Once);
            webProcessor.VerifyAll();
        }

        [Test]
        public async Task GivenPotWaitFailure_WhenRunning_ThenTheFailureIsLoggedWithoutClicking()
        {
            InvalidOperationException exception = new("The pot did not become visible.");
            ConfigureLogin(false);
            webProcessor.Setup(processor => processor.IsElementVisible(RewardSelector))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(false);
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(PotSelector))
                .Callback(() => interactions.Add("Wait for pot"))
                .Throws(exception);
            List<string> expectedInteractions = BuildLoginInteractions(false);
            expectedInteractions.AddRange(["Inspect reward", "Wait for pot"]);

            Assert.That(async () => await botService.RunAsync(), Throws.Nothing);
            Assert.That(interactions, Is.EqualTo(expectedInteractions));
            orchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    It.IsAny<string>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
            VerifyLogging(false, true, true);
            VerifyError(MyOperation.OpenPot, exception);
            webProcessor.VerifyAll();
        }

        private void ConfigureLogin(bool hasCookies)
        {
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(CookieSelector))
                .Callback(() => interactions.Add("Wait for cookies"));
            webProcessor.Setup(processor => processor.IsElementVisible(CookieSelector))
                .Callback(() => interactions.Add("Inspect cookies"))
                .Returns(hasCookies);

            if (hasCookies)
            {
                webProcessor.Setup(processor => processor.Click(CookieSelector))
                    .Callback(() => interactions.Add("Accept cookies"));
            }

            webProcessor.Setup(processor => processor.SetText(Select.ById("email"), "dummy@example.com"))
                .Callback(() => interactions.Add("Enter email"));
            webProcessor.Setup(processor => processor.SetText(Select.ById("password"), "dummy-password"))
                .Callback(() => interactions.Add("Enter password"));
            webProcessor.Setup(processor => processor.Click(Select.ByXPath("//form/button")))
                .Callback(() => interactions.Add("Submit login"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(
                Select.ById("traffic-legend-container")))
                .Callback(() => interactions.Add("Wait for dashboard"));
        }

        private void ConfigureDashboard(bool hasReward, bool hasPot)
        {
            webProcessor.Setup(processor => processor.IsElementVisible(RewardSelector))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(hasReward);
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(PotSelector))
                .Callback(() => interactions.Add("Wait for pot"));
            webProcessor.Setup(processor => processor.IsElementVisible(PotSelector))
                .Callback(() => interactions.Add("Inspect pot"))
                .Returns(hasPot);

            if (hasReward)
            {
                webProcessor.Setup(processor => processor.Click(RewardSelector))
                    .Callback(() => interactions.Add("Claim reward"));
            }

            if (hasPot)
            {
                webProcessor.Setup(processor => processor.Click(PotSelector))
                    .Callback(() => interactions.Add("Open pot"));
                orchestratorClient
                    .Setup(client => client.UpdatePotLastOpenedAtAsync(
                        "dummy@example.com",
                        PotOpenedAt,
                        CancellationToken.None))
                    .Callback(() => interactions.Add("Update pot timestamp"))
                    .Returns(Task.CompletedTask);
            }
        }

        private void ConfigureLogging()
        {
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

        private void VerifyLogging(bool hasLoginFailure, bool hasRewardFailure, bool hasPotFailure)
            => VerifyLogging(hasLoginFailure, hasRewardFailure, hasPotFailure, false);

        private void VerifyLogging(
            bool hasLoginFailure,
            bool hasRewardFailure,
            bool hasPotFailure,
            bool hasUpdateFailure)
        {
            VerifyOperationLogging(MyOperation.LogIn, hasLoginFailure);
            VerifyOperationLogging(MyOperation.ClaimReward, hasRewardFailure);
            VerifyOperationLogging(MyOperation.OpenPot, hasPotFailure);
            VerifyOperationLogging(
                MyOperation.UpdatePotLastOpenedAt,
                hasUpdateFailure,
                !hasPotFailure);
            VerifyErrorCount(MyOperation.UpdatePotLastOpenedAt, hasUpdateFailure && !hasPotFailure);

            logger.Verify(log => log.Warn(
                It.Is<Operation>(operation => operation.Name == "ClaimReward"),
                It.Is<OperationStatus>(status => status.Name == "Failure"),
                It.IsAny<Exception>(),
                It.IsAny<IEnumerable<LogInfo>>()), Times.Exactly(Convert.ToInt32(hasRewardFailure)));
            VerifyErrorCount(MyOperation.LogIn, hasLoginFailure);
            VerifyErrorCount(MyOperation.OpenPot, hasPotFailure);
            logger.VerifyNoOtherCalls();
        }

        private void VerifyOperationLogging(Operation operation, bool hasFailure)
            => VerifyOperationLogging(operation, hasFailure, true);

        private void VerifyOperationLogging(Operation operation, bool hasFailure, bool isExecuted)
        {
            logger.Verify(log => log.Info(
                It.Is<Operation>(actual => actual.Name == operation.Name),
                It.Is<OperationStatus>(status => status.Name == "Started"),
                It.IsAny<IEnumerable<LogInfo>>()), Times.Exactly(Convert.ToInt32(isExecuted)));
            logger.Verify(log => log.Info(
                It.Is<Operation>(actual => actual.Name == operation.Name),
                It.Is<OperationStatus>(status => status.Name == "Success"),
                It.IsAny<IEnumerable<LogInfo>>()), Times.Exactly(Convert.ToInt32(isExecuted && !hasFailure)));
        }

        private void VerifyErrorCount(Operation operation, bool hasFailure)
            => logger.Verify(log => log.Error(
                It.Is<Operation>(actual => actual.Name == operation.Name),
                It.Is<OperationStatus>(status => status.Name == "Failure"),
                It.IsAny<Exception>(),
                It.IsAny<IEnumerable<LogInfo>>()), Times.Exactly(Convert.ToInt32(hasFailure)));

        private void VerifyError(Operation operation, Exception exception)
            => logger.Verify(log => log.Error(
                It.Is<Operation>(actual => actual.Name == operation.Name),
                It.Is<OperationStatus>(status => status.Name == "Failure"),
                exception,
                It.IsAny<IEnumerable<LogInfo>>()), Times.Once);

        private static List<string> BuildLoginInteractions(bool hasCookies)
        {
            List<string> expectedInteractions = ["Navigate", "Wait for cookies", "Inspect cookies"];

            if (hasCookies)
            {
                expectedInteractions.Add("Accept cookies");
            }

            expectedInteractions.AddRange(
                ["Enter email", "Enter password", "Submit login", "Wait for dashboard"]);

            return expectedInteractions;
        }

        private static ServiceProvider BuildServiceProvider(
            IWebProcessor webProcessor,
            IOrchestratorClient orchestratorClient,
            ILogger logger)
            => new ServiceCollection()
                .AddSingleton(new AccountCredentials("dummy@example.com", "dummy-password"))
                .AddSingleton(orchestratorClient)
                .AddSingleton(webProcessor)
                .AddSingleton(logger)
                .AddSingleton<TimeProvider>(new FixedTimeProvider(PotOpenedAt))
                .AddSingleton<IHoneygainProcessor, HoneygainProcessor>()
                .AddSingleton<IBotService, BotService>()
                .BuildServiceProvider(new ServiceProviderOptions
                {
                    ValidateOnBuild = true,
                    ValidateScopes = true
                });

        [Test]
        public async Task GivenPotOpened_WhenUpdatingTimestampFails_ThenTheFailureIsLogged()
        {
            InvalidOperationException exception = new("The orchestrator is unavailable.");
            ConfigureLogin(false);
            ConfigureDashboard(true, true);
            orchestratorClient
                .Setup(client => client.UpdatePotLastOpenedAtAsync(
                    "dummy@example.com",
                    PotOpenedAt,
                    CancellationToken.None))
                .Callback(() => interactions.Add("Update pot timestamp"))
                .ThrowsAsync(exception);
            List<string> expectedInteractions = BuildLoginInteractions(false);
            expectedInteractions.AddRange(
                ["Inspect reward", "Claim reward", "Wait for pot", "Inspect pot", "Open pot", "Update pot timestamp"]);

            Assert.That(async () => await botService.RunAsync(), Throws.Nothing);
            Assert.That(interactions, Is.EqualTo(expectedInteractions));
            VerifyLogging(false, false, false, true);
            VerifyError(MyOperation.UpdatePotLastOpenedAt, exception);
            webProcessor.VerifyAll();
        }
    }
}
