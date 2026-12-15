using System;
using System.Text.Json;

using NUnit.Framework;

using NuciAPI.Responses;

using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class GetNextPotResponseTests
    {
        private static readonly JsonSerializerOptions SerializerOptions = new();

        private static readonly Guid AccountId = Guid.Parse("00000000-0000-0000-0000-000000000001");

        private static readonly DateTimeOffset PotOpenedAt = new(2026, 12, 15, 10, 30, 0, TimeSpan.FromHours(2));

        [Test]
        public void GivenDefaultInstance_WhenInspected_ThenDefaultsAreEmptyAndSuccessful()
        {
            GetNextPotResponse response = new();

            Assert.Multiple(() =>
            {
                Assert.That(response, Is.InstanceOf<NuciApiSuccessResponse>());
                Assert.That(response.IsSuccessful, Is.True);
                Assert.That(response.AccountId, Is.EqualTo(Guid.Empty));
                Assert.That(response.Email, Is.Empty);
                Assert.That(response.Password, Is.Empty);
                Assert.That(response.PotLastOpenedAt, Is.Null);
                Assert.That(response.Code, Is.EqualTo(NuciApiResponseCodes.SuccessCodes.Default));
                Assert.That(response.Message, Is.Not.Empty);
            });
        }

        [Test]
        public void GivenInstance_WhenAllPropertiesAreSet_ThenValuesAreRetrieved()
        {
            GetNextPotResponse response = new()
            {
                AccountId = AccountId,
                Email = "test@example.com",
                Password = "dummy-password",
                PotLastOpenedAt = PotOpenedAt,
                Code = "FETCHED",
                Message = "Custom message",
                HmacToken = "dummy-token"
            };

            Assert.Multiple(() =>
            {
                Assert.That(response.AccountId, Is.EqualTo(AccountId));
                Assert.That(response.Email, Is.EqualTo("test@example.com"));
                Assert.That(response.Password, Is.EqualTo("dummy-password"));
                Assert.That(response.PotLastOpenedAt, Is.EqualTo(PotOpenedAt));
                Assert.That(response.Code, Is.EqualTo("FETCHED"));
                Assert.That(response.Message, Is.EqualTo("Custom message"));
                Assert.That(response.HmacToken, Is.EqualTo("dummy-token"));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void GivenBlankEmailOrPassword_WhenSet_ThenStoredVerbatim(string? value)
        {
            GetNextPotResponse response = new() { Email = value!, Password = value! };

            Assert.Multiple(() =>
            {
                Assert.That(response.Email, Is.EqualTo(value));
                Assert.That(response.Password, Is.EqualTo(value));
            });
        }

        [Test]
        public void GivenSerializedPopulatedInstance_WhenDeserialized_ThenRoundTripPreservesValues()
        {
            GetNextPotResponse response = new()
            {
                AccountId = AccountId,
                Email = "solaire@example.org",
                Password = "dummy-password",
                PotLastOpenedAt = PotOpenedAt,
                Code = "FETCHED"
            };

            string json = JsonSerializer.Serialize(response, SerializerOptions);
            GetNextPotResponse? restored = JsonSerializer.Deserialize<GetNextPotResponse>(json, SerializerOptions);

            Assert.Multiple(() =>
            {
                Assert.That(restored, Is.Not.Null);
                Assert.That(restored!.AccountId, Is.EqualTo(AccountId));
                Assert.That(restored.Email, Is.EqualTo("solaire@example.org"));
                Assert.That(restored.Password, Is.EqualTo("dummy-password"));
                Assert.That(restored.PotLastOpenedAt, Is.EqualTo(PotOpenedAt));
                Assert.That(restored.PotLastOpenedAt!.Value.Offset, Is.EqualTo(TimeSpan.FromHours(2)));
            });
        }

        [Test]
        public void GivenPopulatedInstance_WhenSerialized_ThenWireNamesAreUsed()
        {
            GetNextPotResponse response = new()
            {
                AccountId = AccountId,
                Email = "test@example.com",
                Password = "dummy-password",
                PotLastOpenedAt = PotOpenedAt
            };

            string json = JsonSerializer.Serialize(response, SerializerOptions);

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"accountId\""));
                Assert.That(json, Does.Contain("\"email\""));
                Assert.That(json, Does.Contain("\"password\""));
                Assert.That(json, Does.Contain("\"potLastOpenedAt\""));
                Assert.That(json, Does.Contain("00000000-0000-0000-0000-000000000001"));
                Assert.That(json, Does.Contain("2026-12-15T10:30:00+02:00"));
            });
        }

        [Test]
        public void GivenCompleteJson_WhenDeserialized_ThenAllFieldsArePopulated()
        {
            string json = "{\"success\":true,\"code\":\"SUCCESS\",\"accountId\":\"00000000-0000-0000-0000-000000000001\",\"email\":\"test@example.com\",\"password\":\"dummy-password\",\"potLastOpenedAt\":\"2026-12-15T10:30:00Z\"}";
            GetNextPotResponse? response = JsonSerializer.Deserialize<GetNextPotResponse>(json, SerializerOptions);

            Assert.Multiple(() =>
            {
                Assert.That(response!.AccountId, Is.EqualTo(AccountId));
                Assert.That(response.Email, Is.EqualTo("test@example.com"));
                Assert.That(response.Password, Is.EqualTo("dummy-password"));
                Assert.That(response.PotLastOpenedAt, Is.EqualTo(new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.Zero)));
                Assert.That(response.IsSuccessful, Is.True);
            });
        }

        [Test]
        public void GivenEmptyJsonObject_WhenDeserialized_ThenDefaultsRemain()
        {
            GetNextPotResponse? response = JsonSerializer.Deserialize<GetNextPotResponse>("{}", SerializerOptions);

            Assert.Multiple(() =>
            {
                Assert.That(response, Is.Not.Null);
                Assert.That(response!.Email, Is.Empty);
                Assert.That(response.Password, Is.Empty);
                Assert.That(response.AccountId, Is.EqualTo(Guid.Empty));
                Assert.That(response.PotLastOpenedAt, Is.Null);
            });
        }

        [TestCase("{}")]
        [TestCase("{\"email\":\"test@example.com\"}")]
        [TestCase("{\"password\":\"dummy-password\"}")]
        public void GivenPartialJson_WhenDeserialized_ThenMissingFieldsKeepDefaults(string json)
        {
            GetNextPotResponse? response = JsonSerializer.Deserialize<GetNextPotResponse>(json, SerializerOptions);

            Assert.That(response, Is.Not.Null);
            Assert.That(response!.PotLastOpenedAt, Is.Null);
        }

        [TestCase("{\"accountId\":\"not-a-guid\"}")]
        [TestCase("{\"potLastOpenedAt\":\"not-a-date\"}")]
        [TestCase("{\"email\":42}")]
        public void GivenInvalidFieldTypes_WhenDeserialized_ThenJsonExceptionIsThrown(string json)
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GetNextPotResponse>(json, SerializerOptions));
        }

        [Test]
        public void GivenCapitalisedJsonNames_WhenDeserialized_ThenCaseSensitiveNamesDoNotBind()
        {
            string json = "{\"Email\":\"test@example.com\",\"Password\":\"dummy-password\",\"AccountId\":\"00000000-0000-0000-0000-000000000001\"}";
            GetNextPotResponse? response = JsonSerializer.Deserialize<GetNextPotResponse>(json, SerializerOptions);

            Assert.Multiple(() =>
            {
                Assert.That(response!.Email, Is.Empty);
                Assert.That(response.Password, Is.Empty);
                Assert.That(response.AccountId, Is.EqualTo(Guid.Empty));
            });
        }

        [TestCase("\"2026-12-15T10:30:00\"")]
        [TestCase("\"2026-12-15T10:30:00+02:00\"")]
        [TestCase("\"2026-12-15T10:30:00.500Z\"")]
        public void GivenPotTimestamp_WhenDeserialized_ThenValueIsParsed(string potLastOpenedAt)
        {
            string json = string.Concat("{\"potLastOpenedAt\":", potLastOpenedAt, "}");
            GetNextPotResponse? response = JsonSerializer.Deserialize<GetNextPotResponse>(json, SerializerOptions);

            Assert.That(response!.PotLastOpenedAt, Is.Not.Null);
        }

        [Test]
        public void GivenDefaultInstance_WhenSerialized_ThenPotTimestampIsNullAndAccountIsEmpty()
        {
            string json = JsonSerializer.Serialize(new GetNextPotResponse(), SerializerOptions);

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"potLastOpenedAt\":null"));
                Assert.That(json, Does.Contain("00000000-0000-0000-0000-000000000000"));
            });
        }
    }
}
