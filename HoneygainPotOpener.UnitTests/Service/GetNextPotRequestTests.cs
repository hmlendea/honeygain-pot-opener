using System.Text.Json;

using NUnit.Framework;

using NuciAPI.Requests;

using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests.Service
{
    [TestFixture]
    public sealed class GetNextPotRequestTests
    {
        private static readonly JsonSerializerOptions SerializerOptions = new();

        [Test]
        public void GivenDefaultInstance_WhenInspected_ThenItIsANuciApiRequestWithNullToken()
        {
            GetNextPotRequest request = new();

            Assert.Multiple(() =>
            {
                Assert.That(request, Is.InstanceOf<NuciApiRequest>());
                Assert.That(request.HmacToken, Is.Null);
                Assert.That(request.GetType().Name, Is.EqualTo("GetNextPotRequest"));
            });
        }

        [Test]
        public void GivenDefaultInstance_WhenSerialized_ThenEmptyObjectIsEmitted()
        {
            string json = JsonSerializer.Serialize(new GetNextPotRequest(), SerializerOptions);

            Assert.That(json, Is.EqualTo("{}"));
        }

        [TestCase("")]
        [TestCase("dummy-token")]
        [TestCase("   ")]
        public void GivenHmacToken_WhenSet_ThenValueIsRetrievedVerbatim(string token)
        {
            GetNextPotRequest request = new() { HmacToken = token };

            Assert.That(request.HmacToken, Is.EqualTo(token));
        }

        [Test]
        public void GivenEmptyJsonObject_WhenDeserialized_ThenTokenIsNull()
        {
            GetNextPotRequest? request = JsonSerializer.Deserialize<GetNextPotRequest>("{}", SerializerOptions);

            Assert.That(request!.HmacToken, Is.Null);
        }

        [Test]
        public void GivenTwoInstances_WhenOneIsMutated_ThenTheOtherIsUnaffected()
        {
            GetNextPotRequest first = new() { HmacToken = "first-token" };
            GetNextPotRequest second = new();

            Assert.Multiple(() =>
            {
                Assert.That(first.HmacToken, Is.EqualTo("first-token"));
                Assert.That(second.HmacToken, Is.Null);
            });
        }
    }
}
