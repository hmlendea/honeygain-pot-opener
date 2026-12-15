using NUnit.Framework;

using NuciLog.Core;

using HoneygainPotOpener.Logging;

namespace HoneygainPotOpener.UnitTests.Logging
{
    [TestFixture]
    public sealed class MyLogInfoKeyEdgeCaseTests
    {
        [Test]
        public void GivenUsernameKey_WhenInspected_ThenConcreteTypeNameAndSensitivityAreCorrect()
        {
            LogInfoKey key = MyLogInfoKey.Username;

            Assert.Multiple(() =>
            {
                Assert.That(key, Is.InstanceOf<MyLogInfoKey>());
                Assert.That(key.GetType().Name, Is.EqualTo("MyLogInfoKey"));
                Assert.That(key.Name, Is.EqualTo("Username"));
                Assert.That(key.IsSensitive, Is.False);
            });
        }

        [Test]
        public void GivenTwoUsernameKeys_WhenCompared_ThenEqualWithEqualHashCodes()
        {
            LogInfoKey first = MyLogInfoKey.Username;
            LogInfoKey second = MyLogInfoKey.Username;

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.Not.SameAs(second));
                Assert.That(first.Equals(second), Is.True);
                Assert.That(first.Equals((object)second), Is.True);
                Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                Assert.That(first.Equals(first), Is.True);
            });
        }

        [Test]
        public void GivenUsernameKey_WhenComparedWithOtherValues_ThenNotEqual()
        {
            LogInfoKey key = MyLogInfoKey.Username;

            Assert.Multiple(() =>
            {
                Assert.That(key.Equals("Username"), Is.False);
                Assert.That(key.Equals(42), Is.False);
                Assert.That(key.Equals(MyOperation.LogIn.Name), Is.False);
            });
        }

        [Test]
        public void GivenRepeatedAccess_WhenCollected_ThenNamesAndHashCodesStayStable()
        {
            LogInfoKey first = MyLogInfoKey.Username;

            for (int index = 0; index < 32; index++)
            {
                LogInfoKey next = MyLogInfoKey.Username;

                Assert.Multiple(() =>
                {
                    Assert.That(next.Name, Is.EqualTo("Username"));
                    Assert.That(next.GetHashCode(), Is.EqualTo(first.GetHashCode()));
                    Assert.That(next.IsSensitive, Is.False);
                });
            }
        }

        [Test]
        public void GivenAUsernameLogInfo_WhenConstructed_ThenKeyAndValueAreRetained()
        {
            LogInfo logInfo = new(MyLogInfoKey.Username, "test@example.com");

            Assert.Multiple(() =>
            {
                Assert.That(logInfo.Key.Name, Is.EqualTo("Username"));
                Assert.That(logInfo.Key.Equals(MyLogInfoKey.Username), Is.True);
                Assert.That(logInfo.Value, Is.EqualTo("test@example.com"));
            });
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("solaire@example.org")]
        public void GivenAValue_WhenStoredInLogInfo_ThenStoredVerbatim(string value)
        {
            LogInfo logInfo = new(MyLogInfoKey.Username, value);

            Assert.That(logInfo.Value, Is.EqualTo(value));
        }

        [Test]
        public void GivenANullValue_WhenStoredInLogInfo_ThenStoredVerbatim()
        {
            LogInfo logInfo = new(MyLogInfoKey.Username, (string)null!);

            Assert.That(logInfo.Value, Is.Null);
        }
    }
}
