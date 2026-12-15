using NUnit.Framework;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests.Configuration
{
    [TestFixture]
    public sealed class AccountCredentialsTests
    {
        [Test]
        public void GivenValues_WhenCreatingInstance_ThenPropertiesAreRetrieved()
        {
            AccountCredentials credentials = new AccountCredentials("test@example.com", "dummy-password");

            Assert.That(credentials.EmailAddress, Is.EqualTo("test@example.com"));
            Assert.That(credentials.Password, Is.EqualTo("dummy-password"));
        }
    }
}
