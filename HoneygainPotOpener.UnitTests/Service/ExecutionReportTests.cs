using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using NuciLog.Core;

using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class ExecutionReportTests
    {
        [Test]
        public void GivenDefaultInstance_WhenInspected_ThenSuccessfulAndNoFailures()
        {
            ExecutionReport report = new();

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.True);
                Assert.That(report.FailedOperations, Is.Empty);
                Assert.That(report.FailedOperations, Is.Not.Null);
            });
        }

        [Test]
        public void GivenExplicitlyEmptyFailures_WhenInspected_ThenSuccessful()
        {
            ExecutionReport report = new() { FailedOperations = [] };

            Assert.That(report.IsSuccessful, Is.True);
        }

        [Test]
        public void GivenSingleFailure_WhenInspected_ThenUnsuccessfulAndFailureRetained()
        {
            ExecutionReport report = new() { FailedOperations = [MyOperation.LogIn] };

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "LogIn" }));
            });
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(32)]
        public void GivenMultipleFailures_WhenInspected_ThenUnsuccessfulAndAllRetainedInOrder(int failureCount)
        {
            Operation[] failures = Enumerable.Range(0, failureCount).Select(_ => MyOperation.OpenPot).ToArray();
            ExecutionReport report = new() { FailedOperations = failures };

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(report.FailedOperations.Count(), Is.EqualTo(failureCount));
                Assert.That(report.FailedOperations.Select(operation => operation.Name).Distinct(), Is.EqualTo(new[] { "OpenPot" }));
            });
        }

        [Test]
        public void GivenMixedFailures_WhenInspected_ThenOrderIsPreserved()
        {
            ExecutionReport report = new()
            {
                FailedOperations = [MyOperation.UpdatePotLastOpenedAt, MyOperation.LogIn, MyOperation.OpenPot]
            };

            Assert.That(
                report.FailedOperations.Select(operation => operation.Name),
                Is.EqualTo(new[] { "UpdatePotLastOpenedAt", "LogIn", "OpenPot" }));
        }

        [Test]
        public void GivenInstance_WhenFailuresAreCleared_ThenSuccessfulAgain()
        {
            ExecutionReport report = new() { FailedOperations = [MyOperation.LogIn] };

            Assert.That(report.IsSuccessful, Is.False);

            report.FailedOperations = [];

            Assert.That(report.IsSuccessful, Is.True);
        }

        [Test]
        public void GivenInstance_WhenFailuresAreReplaced_ThenLatestValueWins()
        {
            ExecutionReport report = new() { FailedOperations = [MyOperation.LogIn] };
            report.FailedOperations = [MyOperation.ClaimReward, MyOperation.OpenPot];

            Assert.That(
                report.FailedOperations.Select(operation => operation.Name),
                Is.EqualTo(new[] { "ClaimReward", "OpenPot" }));
        }

        [Test]
        public void GivenMutatingBackingList_WhenInspected_ThenSuccessReflectsLiveList()
        {
            List<Operation> failures = [];
            ExecutionReport report = new() { FailedOperations = failures };

            Assert.That(report.IsSuccessful, Is.True);

            failures.Add(MyOperation.LogIn);
            Assert.That(report.IsSuccessful, Is.False);

            failures.Clear();
            Assert.That(report.IsSuccessful, Is.True);
        }

        [Test]
        public void GivenDeferredEnumerable_WhenIsSuccessfulEnumeratedTwice_ThenBothEnumerationsAgree()
        {
            ExecutionReport report = new() { FailedOperations = DeferredFailures() };

            Assert.Multiple(() =>
            {
                Assert.That(report.IsSuccessful, Is.False);
                Assert.That(report.FailedOperations.Select(operation => operation.Name), Is.EqualTo(new[] { "OpenPot" }));
                Assert.That(report.IsSuccessful, Is.False);
            });
        }

        [Test]
        public void GivenNullFailures_WhenIsSuccessfulAccessed_ThenArgumentNullExceptionIsThrown()
        {
            ExecutionReport report = new() { FailedOperations = null! };

            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => { _ = report.IsSuccessful; })!;

            Assert.That(exception.ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void GivenTwoInstances_WhenOneIsMutated_ThenTheOtherIsUnaffected()
        {
            ExecutionReport first = new() { FailedOperations = [MyOperation.LogIn] };
            ExecutionReport second = new();

            Assert.Multiple(() =>
            {
                Assert.That(first.IsSuccessful, Is.False);
                Assert.That(second.IsSuccessful, Is.True);
                Assert.That(second.FailedOperations, Is.Empty);
            });
        }

        private static IEnumerable<Operation> DeferredFailures()
        {
            yield return MyOperation.OpenPot;
        }
    }
}
