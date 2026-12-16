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
    public sealed class BotServiceBranchTests
    {
        private static readonly DateTimeOffset PotOpenedAt = new(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);

        private Mock<IHoneygainProcessor> mockProcessor = null!;
        private Mock<IOrchestratorClient> mockOrchestratorClient = null!;
        private Mock<ILogger> mockLogger = null!;
        private AccountCredentials credentials = null!;
        private BotService botService = null!;
        private List<string> events = null!;

        [SetUp]
        public void SetUp()
        {
            events = [];
            mockProcessor = new Mock<IHoneygainProcessor>();
            mockOrchestratorClient = new Mock<IOrchestratorClient>();
            mockLogger = new Mock<ILogger>();
            credentials = new AccountCredentials("test@example.com", "dummy-password");
            botService = CreateBotService(PotOpenedAt);

            mockLogger.Setup(logger => logger.Info(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, IEnumerable<LogInfo>>((operation, status, _) =>
                    events.Add(string.Concat("Info:", operation.Name, ":", status.Name)));
            mockLogger.Setup(logger => logger.Error(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((operation, status, _, _) =>
                    events.Add(string.Concat("Error:", operation.Name, ":", status.Name)));
            mockLogger.Setup(logger => logger.Warn(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((operation, status, _, _) =>
                    events.Add(string.Concat("Warn:", operation.Name, ":", status.Name)));
        }

        private BotService CreateBotService(DateTimeOffset now)
            => new(mockProcessor.Object, mockOrchestratorClient.Object, credentials, new FixedTimeProvider(now), mockLogger.Object);

        private void FailEveryProcessorStep()
        {
            mockProcessor.Setup(processor => processor.LogIn()).Throws(new InvalidOperationException("login failed"));
            mockProcessor.Setup(processor => processor.ClaimReward()).Throws(new InvalidOperationException("claim failed"));
            mockProcessor.Setup(processor => processor.OpenPot()).Throws(new InvalidOperationException("open failed"));
        }

        [Test]
        public async Task GivenEveryStepFailing_WhenRun_ThenAllStepsAttemptedInOrderAndFailuresExcludeClaimReward()
        {
            FailEveryProcessorStep();

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "LogIn", "OpenPot" }));
                Assert.That(events, Is.EqualTo(new[]
                {
                    "Info:LogIn:Started", "Error:LogIn:Failure",
                    "Info:ClaimReward:Started", "Warn:ClaimReward:Failure",
                    "Info:OpenPot:Started", "Error:OpenPot:Failure"
                }));
            });
            mockOrchestratorClient.Verify(client => client.UpdatePotLastOpenedAtAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestCase("LogIn")]
        [TestCase("ClaimReward")]
        [TestCase("OpenPot")]
        public async Task GivenStepThrows_WhenRun_ThenLaterStepsStillRun(string failingStep)
        {
            if (failingStep == "LogIn")
            {
                mockProcessor.Setup(processor => processor.LogIn()).Throws(new InvalidOperationException("login failed"));
            }

            if (failingStep == "ClaimReward")
            {
                mockProcessor.Setup(processor => processor.ClaimReward()).Throws(new InvalidOperationException("claim failed"));
            }

            if (failingStep == "OpenPot")
            {
                mockProcessor.Setup(processor => processor.OpenPot()).Throws(new InvalidOperationException("open failed"));
            }

            await botService.RunAsync();

            mockProcessor.Verify(processor => processor.LogIn(), Times.Once);
            mockProcessor.Verify(processor => processor.ClaimReward(), Times.Once);
            mockProcessor.Verify(processor => processor.OpenPot(), Times.Once);
        }

        [Test]
        public async Task GivenLogInFailsAndClaimSucceeds_WhenOpenPotFails_ThenUpdateIsSkipped()
        {
            mockProcessor.Setup(processor => processor.LogIn()).Throws(new InvalidOperationException("login failed"));
            mockProcessor.Setup(processor => processor.OpenPot()).Throws(new InvalidOperationException("open failed"));

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "LogIn", "OpenPot" }));
                Assert.That(events.Contains("Info:UpdatePotLastOpenedAt:Started"), Is.False);
            });
        }

        [Test]
        public async Task GivenOnlyClaimRewardFails_WhenRun_ThenUpdateStillRunsAndReportIsSuccessful()
        {
            mockProcessor.Setup(processor => processor.ClaimReward()).Throws(new InvalidOperationException("claim failed"));

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(events, Does.Contain("Info:UpdatePotLastOpenedAt:Success"));
                Assert.That(events, Does.Not.Contain("Error:ClaimReward:Failure"));
            });
            mockOrchestratorClient.Verify(client => client.UpdatePotLastOpenedAtAsync(credentials.EmailAddress, PotOpenedAt, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task GivenUpdateFailsSynchronously_WhenRun_ThenFailureIsReportedWithErrorLog()
        {
            mockOrchestratorClient
                .Setup(client => client.UpdatePotLastOpenedAtAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Throws(new InvalidOperationException("sync failure"));

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "UpdatePotLastOpenedAt" }));
                Assert.That(events, Does.Contain("Error:UpdatePotLastOpenedAt:Failure"));
                Assert.That(events, Does.Not.Contain("Info:UpdatePotLastOpenedAt:Success"));
            });
        }

        [TestCase(typeof(InvalidOperationException))]
        [TestCase(typeof(ArgumentException))]
        [TestCase(typeof(TimeoutException))]
        [TestCase(typeof(OperationCanceledException))]
        public async Task GivenOpenPotThrowsAnyExceptionType_WhenRun_ThenItIsCapturedAsFailure(Type exceptionType)
        {
            Exception failure = (Exception)Activator.CreateInstance(exceptionType, "open failed")!;
            mockProcessor.Setup(processor => processor.OpenPot()).Throws(failure);

            ExecutionReport report = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "OpenPot" }));
            });
            mockOrchestratorClient.Verify(client => client.UpdatePotLastOpenedAtAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task GivenThrownException_WhenLogged_ThenSameExceptionInstanceIsPassedToLogger()
        {
            InvalidOperationException failure = new("login failed");
            mockProcessor.Setup(processor => processor.LogIn()).Throws(failure);
            Exception? logged = null;
            mockLogger.Setup(logger => logger.Error(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((_, _, exception, _) => logged = exception);

            await botService.RunAsync();

            Assert.That(logged, Is.SameAs(failure));
        }

        [Test]
        public async Task GivenClaimRewardThrows_WhenLogged_ThenWarnReceivesSameExceptionAndErrorReceivesNothingForClaim()
        {
            InvalidOperationException failure = new("claim failed");
            mockProcessor.Setup(processor => processor.ClaimReward()).Throws(failure);
            Exception? warned = null;
            mockLogger.Setup(logger => logger.Warn(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((_, _, exception, _) => warned = exception);

            await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(warned, Is.SameAs(failure));
                Assert.That(events.Contains("Error:ClaimReward:Failure"), Is.False);
            });
        }

        [Test]
        public async Task GivenAnyLogCall_WhenRun_ThenEveryLogInfoCarriesTheUsernameKeyAndEmailValue()
        {
            List<LogInfo> captured = [];
            mockLogger.Setup(logger => logger.Info(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, IEnumerable<LogInfo>>((_, _, infos) => captured.AddRange(infos));

            await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(captured.Count, Is.EqualTo(8));
                Assert.That(captured.All(info => info.Key.Equals(MyLogInfoKey.Username)), Is.True);
                Assert.That(captured.All(info => info.Value == credentials.EmailAddress), Is.True);
                Assert.That(captured.All(info => info.Key.IsSensitive == false), Is.True);
            });
        }

        [Test]
        public async Task GivenFailureLogs_WhenRun_ThenLogInfosAlsoCarryUsername()
        {
            FailEveryProcessorStep();
            List<LogInfo> captured = [];
            mockLogger.Setup(logger => logger.Error(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((_, _, _, infos) => captured.AddRange(infos));
            mockLogger.Setup(logger => logger.Warn(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((_, _, _, infos) => captured.AddRange(infos));

            await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(captured.Count, Is.EqualTo(3));
                Assert.That(captured.All(info => info.Value == credentials.EmailAddress), Is.True);
            });
        }

        [Test]
        public async Task GivenSuccess_WhenRun_ThenNoErrorOrWarnIsLogged()
        {
            await botService.RunAsync();

            mockLogger.Verify(logger => logger.Error(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()), Times.Never);
            mockLogger.Verify(logger => logger.Warn(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()), Times.Never);
            Assert.That(events.Count, Is.EqualTo(8));
        }

        [TestCase("1970-01-01T00:00:00+00:00")]
        [TestCase("2023-02-14T00:00:00+00:00")]
        [TestCase("9999-12-31T23:59:59+00:00")]
        public async Task GivenDifferentClockValues_WhenRun_ThenOrchestratorReceivesClockValueVerbatim(string isoNow)
        {
            DateTimeOffset now = DateTimeOffset.Parse(isoNow);
            BotService subject = CreateBotService(now);

            await subject.RunAsync();

            mockOrchestratorClient.Verify(client => client.UpdatePotLastOpenedAtAsync(credentials.EmailAddress, now, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task GivenRunCalledTwice_WhenAllSucceed_ThenEachRunIsIndependentAndReportsAreSeparate()
        {
            ExecutionReport first = await botService.RunAsync();
            ExecutionReport second = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.Not.SameAs(second));
                Assert.That(first.FailedOperations, Is.Not.SameAs(second.FailedOperations));
                Assert.That(first.IsSuccessful, Is.True);
                Assert.That(second.IsSuccessful, Is.True);
            });
            mockOrchestratorClient.Verify(client => client.UpdatePotLastOpenedAtAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Test]
        public async Task GivenFirstRunFails_WhenSecondRunRuns_ThenFailuresDoNotLeakBetweenRuns()
        {
            mockProcessor.Setup(processor => processor.OpenPot()).Throws(new InvalidOperationException("open failed"));
            ExecutionReport first = await botService.RunAsync();

            mockProcessor.Setup(processor => processor.OpenPot());
            ExecutionReport second = await botService.RunAsync();

            Assert.Multiple(() =>
            {
                Assert.That(first.IsSuccessful, Is.False);
                Assert.That(second.IsSuccessful, Is.True);
                Assert.That(second.FailedOperations, Is.Empty);
            });
        }

        [Test]
        public async Task GivenNullProcessor_WhenRun_ThenNullReferenceExceptionEscapesBeforeAnyLogging()
        {
            BotService subject = new(null!, mockOrchestratorClient.Object, credentials, new FixedTimeProvider(PotOpenedAt), mockLogger.Object);

            await Assert.ThrowsAsync<NullReferenceException>(async () => await subject.RunAsync());
            Assert.That(events, Is.Empty);
        }

        [Test]
        public async Task GivenNullLogger_WhenRun_ThenNullReferenceExceptionEscapes()
        {
            BotService subject = new(mockProcessor.Object, mockOrchestratorClient.Object, credentials, new FixedTimeProvider(PotOpenedAt), null!);

            await Assert.ThrowsAsync<NullReferenceException>(async () => await subject.RunAsync());
        }

        [Test]
        public async Task GivenNullCredentials_WhenRun_ThenNullReferenceExceptionEscapes()
        {
            BotService subject = new(mockProcessor.Object, mockOrchestratorClient.Object, null!, new FixedTimeProvider(PotOpenedAt), mockLogger.Object);

            await Assert.ThrowsAsync<NullReferenceException>(async () => await subject.RunAsync());
        }

        [Test]
        public async Task GivenNullTimeProvider_WhenPotOpened_ThenUpdateFailsAsReportedFailure()
        {
            BotService subject = new(mockProcessor.Object, mockOrchestratorClient.Object, credentials, null!, mockLogger.Object);

            ExecutionReport report = await subject.RunAsync();

            Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "UpdatePotLastOpenedAt" }));
        }

        [Test]
        public async Task GivenNullOrchestratorClient_WhenPotOpened_ThenUpdateFailsAsReportedFailure()
        {
            BotService subject = new(mockProcessor.Object, null!, credentials, new FixedTimeProvider(PotOpenedAt), mockLogger.Object);

            ExecutionReport report = await subject.RunAsync();

            Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "UpdatePotLastOpenedAt" }));
        }

        [Test]
        public async Task GivenCancelledUpdateTask_WhenRun_ThenFailureIsReported()
        {
            mockOrchestratorClient
                .Setup(client => client.UpdatePotLastOpenedAtAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Returns(Task.FromCanceled(new CancellationToken(true)));

            ExecutionReport report = await botService.RunAsync();

            Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "UpdatePotLastOpenedAt" }));
        }

        [Test]
        public async Task GivenFaultedUpdateTask_WhenRun_ThenOriginalExceptionIsLogged()
        {
            InvalidOperationException failure = new("orchestrator down");
            mockOrchestratorClient
                .Setup(client => client.UpdatePotLastOpenedAtAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Returns(Task.FromException(failure));
            Exception? logged = null;
            mockLogger.Setup(logger => logger.Error(It.IsAny<Operation>(), It.IsAny<OperationStatus>(), It.IsAny<Exception>(), It.IsAny<IEnumerable<LogInfo>>()))
                .Callback<Operation, OperationStatus, Exception, IEnumerable<LogInfo>>((_, _, exception, _) => logged = exception);

            await botService.RunAsync();

            Assert.That(logged, Is.SameAs(failure));
        }

        [Test]
        public async Task GivenBlankEmail_WhenRun_ThenOrchestratorReceivesBlankEmailVerbatim()
        {
            BotService subject = new(
                mockProcessor.Object,
                mockOrchestratorClient.Object,
                new AccountCredentials("   ", "dummy-password"),
                new FixedTimeProvider(PotOpenedAt),
                mockLogger.Object);

            await subject.RunAsync();

            mockOrchestratorClient.Verify(client => client.UpdatePotLastOpenedAtAsync("   ", PotOpenedAt, CancellationToken.None), Times.Once);
        }
    }
}
