using System;
using System.Text.Json;

using NUnit.Framework;

using NuciAPI.Requests;

using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class UpdatePotLastOpenedAtRequestTests
    {
        private static readonly JsonSerializerOptions SerializerOptions = new();

        [Test]
        public void GivenDefaultInstance_WhenInspected_ThenPotTimestampIsNullAndItIsANuciApiRequest()
        {
            UpdatePotLastOpenedAtRequest request = new();

            Assert.Multiple(() =>
            {
                Assert.That(request, Is.InstanceOf<NuciApiRequest>());
                Assert.That(request.PotLastOpenedAt, Is.Null);
                Assert.That(request.HmacToken, Is.Null);
            });
        }

        [TestCase("2026-12-15T10:30:00+00:00")]
        [TestCase("2026-12-15T10:30:00+02:00")]
        [TestCase("2026-12-15T10:30:00-05:00")]
        public void GivenTimestamp_WhenSerialized_ThenWireNameAndOffsetPreserved(string expectedFragment)
        {
            string json = JsonSerializer.Serialize(new UpdatePotLastOpenedAtRequest(), SerializerOptions);
            DateTimeOffset value = DateTimeOffset.Parse(expectedFragment);
            UpdatePotLastOpenedAtRequest request = new() { PotLastOpenedAt = value };

            json = JsonSerializer.Serialize(request, SerializerOptions);

            Assert.That(json, Does.Contain("\"potLastOpenedAt\""));
            Assert.That(json, Does.Contain(expectedFragment));
        }

        [Test]
        public void GivenNullTimestamp_WhenSerialized_ThenNullIsEmitted()
        {
            string json = JsonSerializer.Serialize(new UpdatePotLastOpenedAtRequest(), SerializerOptions);

            Assert.That(json, Is.EqualTo("{\"potLastOpenedAt\":null}"));
        }

        [Test]
        public void GivenSerializedRequest_WhenDeserialized_ThenTimestampRoundTrips()
        {
            DateTimeOffset expected = new(2023, 2, 14, 8, 73 == 73 ? 30 : 30, 0, TimeSpan.Zero);
            UpdatePotLastOpenedAtRequest request = new() { PotLastOpenedAt = expected };

            string json = JsonSerializer.Serialize(request, SerializerOptions);
            UpdatePotLastOpenedAtRequest? restored = JsonSerializer.Deserialize<UpdatePotLastOpenedAtRequest>(json, SerializerOptions);

            Assert.That(restored!.PotLastOpenedAt, Is.EqualTo(expected));
        }

        [Test]
        public void GivenRequest_WhenTimestampIsCleared_ThenNullIsReturned()
        {
            UpdatePotLastOpenedAtRequest request = new() { PotLastOpenedAt = DateTimeOffset.UnixEpoch };
            request.PotLastOpenedAt = null;

            Assert.That(request.PotLastOpenedAt, Is.Null);
        }

        [Test]
        public void GivenEpochAndExtremeTimestamps_WhenSet_ThenStoredVerbatim()
        {
            UpdatePotLastOpenedAtRequest request = new();

            request.PotLastOpenedAt = DateTimeOffset.UnixEpoch;
            Assert.That(request.PotLastOpenedAt, Is.EqualTo(DateTimeOffset.UnixEpoch));

            request.PotLastOpenedAt = DateTimeOffset.MaxValue;
            Assert.That(request.PotLastOpenedAt, Is.EqualTo(DateTimeOffset.MaxValue));

            request.PotLastOpenedAt = DateTimeOffset.MinValue;
            Assert.That(request.PotLastOpenedAt, Is.EqualTo(DateTimeOffset.MinValue));
        }

        [Test]
        public void GivenCapitalisedJsonName_WhenDeserialized_ThenCaseSensitiveNameDoesNotBind()
        {
            UpdatePotLastOpenedAtRequest? request = JsonSerializer.Deserialize<UpdatePotLastOpenedAtRequest>(
                "{\"PotLastOpenedAt\":\"2026-12-15T10:30:00Z\"}", SerializerOptions);

            Assert.That(request!.PotLastOpenedAt, Is.Null);
        }

        [Test]
        public void GivenEmptyJsonObject_WhenDeserialized_ThenTimestampIsNull()
        {
            UpdatePotLastOpenedAtRequest? request = JsonSerializer.Deserialize<UpdatePotLastOpenedAtRequest>("{}", SerializerOptions);

            Assert.That(request!.PotLastOpenedAt, Is.Null);
        }

        [Test]
        public void GivenInvalidTimestamp_WhenDeserialized_ThenJsonExceptionIsThrown()
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UpdatePotLastOpenedAtRequest>(
                "{\"potLastOpenedAt\":\"not-a-date\"}", SerializerOptions));
        }

        [Test]
        public void GivenTwoInstances_WhenOneIsMutated_ThenTheOtherIsUnaffected()
        {
            UpdatePotLastOpenedAtRequest first = new() { PotLastOpenedAt = DateTimeOffset.UnixEpoch };
            UpdatePotLastOpenedAtRequest second = new();

            Assert.Multiple(() =>
            {
                Assert.That(first.PotLastOpenedAt, Is.EqualTo(DateTimeOffset.UnixEpoch));
                Assert.That(second.PotLastOpenedAt, Is.Null);
            });
        }
    }
}
