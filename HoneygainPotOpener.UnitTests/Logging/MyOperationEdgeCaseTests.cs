using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using NuciLog.Core;

using HoneygainPotOpener.Logging;

namespace HoneygainPotOpener.UnitTests.Logging
{
    [TestFixture]
    public sealed class MyOperationEdgeCaseTests
    {
        private static readonly string[] ExpectedNames = ["ClaimReward", "LogIn", "OpenPot", "RetrieveCredentials", "UpdatePotLastOpenedAt"];

        private static IEnumerable<Operation> AllOperations()
        {
            yield return MyOperation.ClaimReward;
            yield return MyOperation.LogIn;
            yield return MyOperation.OpenPot;
            yield return MyOperation.RetrieveCredentials;
            yield return MyOperation.UpdatePotLastOpenedAt;
        }

        [Test]
        public void GivenEveryOperation_WhenEnumerated_ThenNamesAreDistinctAndComplete()
        {
            string[] names = AllOperations().Select(operation => operation.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();

            Assert.That(names, Is.EqualTo(ExpectedNames));
        }

        [Test]
        public void GivenEveryOperation_WhenCompared_ThenSameNamedOperationsAreNotEqualByReferenceEquality()
        {
            foreach (Operation operation in AllOperations())
            {
                Operation another = operation.Name switch
                {
                    "ClaimReward" => MyOperation.ClaimReward,
                    "LogIn" => MyOperation.LogIn,
                    "OpenPot" => MyOperation.OpenPot,
                    "RetrieveCredentials" => MyOperation.RetrieveCredentials,
                    _ => MyOperation.UpdatePotLastOpenedAt
                };

                Assert.Multiple(() =>
                {
                    Assert.That(operation, Is.Not.SameAs(another));
                    Assert.That(operation, Is.Not.EqualTo(another));
                    Assert.That(operation.Name, Is.EqualTo(another.Name));
                });
            }
        }

        [Test]
        public void GivenOperationsWithDifferentNames_WhenCompared_ThenTheyAreNotEqual()
        {
            Assert.Multiple(() =>
            {
                Assert.That(MyOperation.LogIn.Equals(MyOperation.ClaimReward), Is.False);
                Assert.That(MyOperation.LogIn.Equals(MyOperation.OpenPot), Is.False);
                Assert.That(MyOperation.ClaimReward.Equals(MyOperation.UpdatePotLastOpenedAt), Is.False);
                Assert.That(MyOperation.LogIn.Equals(MyOperation.RetrieveCredentials), Is.False);
            });
        }

        [Test]
        public void GivenAnOperation_WhenComparedWithNullAndOtherTypes_ThenNotEqual()
        {
            Operation operation = MyOperation.OpenPot;

            Assert.Multiple(() =>
            {
                Assert.That(operation, Is.Not.EqualTo((Operation?)null));
                Assert.That(operation, Is.Not.EqualTo((object)"OpenPot"));
                Assert.That(operation, Is.Not.EqualTo((object)42));
                Assert.That(operation, Is.EqualTo(operation));
            });
        }

        [Test]
        public void GivenAnOperation_WhenInspected_ThenConcreteTypeIsMyOperationAndNameIsStable()
        {
            foreach (Operation operation in AllOperations())
            {
                Assert.Multiple(() =>
                {
                    Assert.That(operation, Is.InstanceOf<MyOperation>());
                    Assert.That(operation.GetType().Name, Is.EqualTo("MyOperation"));
                    Assert.That(operation.Name, Is.EqualTo(operation.Name));
                    Assert.That(operation.Name, Is.Not.Empty);
                });
            }
        }

        [Test]
        public void GivenRepeatedAccess_WhenCollected_ThenEveryAccessYieldsAFreshInstance()
        {
            Operation[] accesses = Enumerable.Range(0, 32).Select(_ => MyOperation.LogIn).ToArray();

            Assert.That(accesses.Distinct().Count(), Is.EqualTo(32));
            Assert.That(accesses.Select(operation => operation.Name).Distinct(), Is.EqualTo(new[] { "LogIn" }));
        }

        [Test]
        public void GivenAnOperation_WhenToStringIsCalled_ThenItDoesNotReturnTheOperationName()
        {
            Operation operation = MyOperation.ClaimReward;

            Assert.That(operation.ToString(), Is.Not.EqualTo(operation.Name));
            Assert.That(operation.ToString(), Does.Contain("MyOperation"));
        }
    }
}
