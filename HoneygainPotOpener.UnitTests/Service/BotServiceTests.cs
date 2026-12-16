using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Moq;

using NuciLog.Core;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class BotServiceTests
    {
        private static readonly DateTimeOffset PotOpenedAt =
            new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private Mock<IHoneygainProcessor> mockProcessor = null!;
        private Mock<IOrchestratorClient> mockOrchestratorClient = null!;
        private Mock<ILogger> mockLogger = null!;
        private AccountCredentials credentials = null!;
        private BotService botService = null!;
        private List<string> loggedEntries = null!;

        [SetUp]
        public void SetUp()
        {
            mockProcessor = new Mock<IHoneygainProcessor>();
            mockOrchestratorClient = new Mock<IOrchestratorClient>();
            mockLogger = new Mock<ILogger>();
            credentials = new AccountCredentials("test@example.com", "dummy-password");
            loggedEntries = [];
            botService = new BotService(
                mockProcessor.Object,
                mockOrchestratorClient.Object,
                credentials,
                new FixedTimeProvider(PotOpenedAt),
                mockLogger.Object);

            mockLogger
                .Setup(logger => logger.Info(
                    It.IsAny<Operation>(),
                    It.IsAny<OperationStatus>(),
                    It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, IEnumerable<LogInfo>>(
                    (operation, status, _) => loggedEntries.Add(Describe("Info", operation, status)));
            mockLogger
                .Setup(logger => logger.Error(
                    It.IsAny<Operation>(),
                    It.IsAny<OperationStatus>(),
                    It.IsAny<Exception>(),
                    It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>(
                    (operation, status, _, _) => loggedEntries.Add(Describe("Error", operation, status)));
            mockLogger
                .Setup(logger => logger.Warn(
                    It.IsAny<Operation>(),
                    It.IsAny<OperationStatus>(),
                    It.IsAny<Exception>(),
                    It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>(
                    (operation, status, _, _) => loggedEntries.Add(Describe("Warn", operation, status)));
        }

        [Test]
        public async Task GivenRun_WhenCalled_ThenCallsLogInClaimRewardAndOpenPotInOrder()
        {
            List<string> callOrder = [];

            mockProcessor.Setup(processor => processor.LogIn()).Callback(() => callOrder.Add("LogIn"));
            mockProcessor.Setup(processor => processor.ClaimReward()).Callback(() => callOrder.Add("ClaimReward"));
            mockProcessor.Setup(processor => processor.OpenPot()).Callback(() => callOrder.Add("OpenPot"));

            await botService.RunAsync();

            Assert.That(callOrder, Is.EqualTo(new[] { "LogIn", "ClaimReward", "OpenPot" }));
        }

        [Test]
        public async Task GivenRun_WhenAllSucceed_ThenLogsAllOperations()
        {
            await botService.RunAsync();

            Assert.That(loggedEntries, Is.EqualTo(new[]
            {
                "Info:LogIn:Started",
                "Info:LogIn:Success",
                "Info:ClaimReward:Started",
                "Info:ClaimReward:Success",
                "Info:OpenPot:Started",
                "Info:OpenPot:Success",
                "Info:UpdatePotLastOpenedAt:Started",
                "Info:UpdatePotLastOpenedAt:Success"
            }));
        }

        [Test]
        public async Task GivenRun_WhenAllSucceed_ThenReportsSuccess()
        {
            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(report.FailedOperations, Is.Empty);
            });
        }

        [Test]
        public async Task GivenRun_WhenLogInThrows_ThenLogsErrorAndContinues()
        {
            InvalidOperationException failure = new("Login failed");
            mockProcessor.Setup(processor => processor.LogIn()).Throws(failure);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(loggedEntries, Does.Contain("Error:LogIn:Failure"));
                Assert.That(loggedEntries, Does.Not.Contain("Info:LogIn:Success"));
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(
                    report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[] { "LogIn" }));
            });
            mockProcessor.Verify(processor => processor.ClaimReward(), Times.Once);
            mockProcessor.Verify(processor => processor.OpenPot(), Times.Once);
            mockOrchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    credentials.EmailAddress,
                    PotOpenedAt,
                    CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task GivenRun_WhenClaimRewardThrows_ThenLogsWarningAndContinues()
        {
            InvalidOperationException failure = new("No reward available");
            mockProcessor.Setup(processor => processor.ClaimReward()).Throws(failure);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(loggedEntries, Does.Contain("Warn:ClaimReward:Failure"));
                Assert.That(loggedEntries, Does.Not.Contain("Error:ClaimReward:Failure"));
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(report.FailedOperations, Is.Empty);
            });
            mockProcessor.Verify(processor => processor.LogIn(), Times.Once);
            mockProcessor.Verify(processor => processor.OpenPot(), Times.Once);
        }

        [Test]
        public async Task GivenRun_WhenOpenPotThrows_ThenLogsErrorAndContinues()
        {
            InvalidOperationException failure = new("Pot cannot be opened");
            mockProcessor.Setup(processor => processor.OpenPot()).Throws(failure);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(loggedEntries, Does.Contain("Error:OpenPot:Failure"));
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(
                    report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[] { "OpenPot" }));
            });
            mockProcessor.Verify(processor => processor.LogIn(), Times.Once);
            mockProcessor.Verify(processor => processor.ClaimReward(), Times.Once);
            mockOrchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    It.IsAny<string>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task GivenRun_WhenUpdatingPotTimestampThrows_ThenReportsFailure()
        {
            mockOrchestratorClient
                .Setup(client => client.UpdatePotLastOpenedAtAsync(
                    credentials.EmailAddress,
                    PotOpenedAt,
                    CancellationToken.None))
                .ThrowsAsync(new InvalidOperationException("Orchestrator unavailable"));

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(
                    report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[] { "UpdatePotLastOpenedAt" }));
            });
            mockProcessor.Verify(processor => processor.OpenPot(), Times.Once);
        }

        [Test]
        public async Task GivenRun_WhenAllSucceed_ThenUpdatesPotTimestampInOrchestrator()
        {
            await botService.RunAsync();

            mockOrchestratorClient.Verify(
                client => client.UpdatePotLastOpenedAtAsync(
                    credentials.EmailAddress,
                    PotOpenedAt,
                    CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task GivenRun_WhenLogInAndOpenPotThrow_ThenReportsEveryFailure()
        {
            mockProcessor.Setup(processor => processor.LogIn()).Throws(new InvalidOperationException("Login failed"));
            mockProcessor.Setup(processor => processor.OpenPot()).Throws(new InvalidOperationException("Pot cannot be opened"));

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(
                    report.FailedOperations.Select(operation => operation.Name),
                    Is.EqualTo(new[] { "LogIn", "OpenPot" }));
            });
        }

        private static string Describe(string level, Operation operation, OperationStatus status)
            => string.Join(':', level, operation.Name, status.Name);
    }
}
