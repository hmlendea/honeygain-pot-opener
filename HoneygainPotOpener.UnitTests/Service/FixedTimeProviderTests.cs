using System;

using NUnit.Framework;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class FixedTimeProviderTests
    {
        [TestCase("1970-01-01T00:00:00+00:00")]
        [TestCase("2026-12-15T10:30:00+02:00")]
        [TestCase("9999-12-31T23:59:59+00:00")]
        public void GivenInstant_WhenGetUtcNow_ThenInstantIsReturnedVerbatim(string isoInstant)
        {
            DateTimeOffset expected = DateTimeOffset.Parse(isoInstant);
            FixedTimeProvider provider = new(expected);

            Assert.That(provider.GetUtcNow(), Is.EqualTo(expected));
        }

        [Test]
        public void GivenInstant_WhenGetUtcNowCalledRepeatedly_ThenValueNeverAdvances()
        {
            FixedTimeProvider provider = new(new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.Zero));

            DateTimeOffset first = provider.GetUtcNow();
            DateTimeOffset second = provider.GetUtcNow();

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo(second));
                Assert.That(provider.GetUtcNow().UtcDateTime, Is.EqualTo(first.UtcDateTime));
            });
        }

        [Test]
        public void GivenInstantWithOffset_WhenGetUtcNow_ThenOffsetIsPreserved()
        {
            DateTimeOffset expected = new(2026, 12, 15, 10, 30, 0, TimeSpan.FromHours(-5));
            FixedTimeProvider provider = new(expected);

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetUtcNow().Offset, Is.EqualTo(TimeSpan.FromHours(-5)));
                Assert.That(provider.GetUtcNow(), Is.EqualTo(expected));
            });
        }

        [Test]
        public void GivenMinAndMaxInstants_WhenGetUtcNow_ThenBothAreReturnedVerbatim()
        {
            Assert.Multiple(() =>
            {
                Assert.That(new FixedTimeProvider(DateTimeOffset.MinValue).GetUtcNow(), Is.EqualTo(DateTimeOffset.MinValue));
                Assert.That(new FixedTimeProvider(DateTimeOffset.MaxValue).GetUtcNow(), Is.EqualTo(DateTimeOffset.MaxValue));
            });
        }

        [Test]
        public void GivenTwoProviders_WhenGetUtcNow_ThenTheyDoNotShareState()
        {
            FixedTimeProvider first = new(DateTimeOffset.UnixEpoch);
            FixedTimeProvider second = new(new DateTimeOffset(2023, 2, 14, 0, 0, 0, TimeSpan.Zero));

            Assert.Multiple(() =>
            {
                Assert.That(first.GetUtcNow(), Is.EqualTo(DateTimeOffset.UnixEpoch));
                Assert.That(second.GetUtcNow(), Is.EqualTo(new DateTimeOffset(2023, 2, 14, 0, 0, 0, TimeSpan.Zero)));
            });
        }
    }
}
