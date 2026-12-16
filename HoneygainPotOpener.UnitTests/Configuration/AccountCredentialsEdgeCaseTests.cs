using NUnit.Framework;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests.Configuration
{
    [TestFixture]
    public sealed class AccountCredentialsEdgeCaseTests
    {
        [TestCase(null, "dummy-password")]
        [TestCase("", "dummy-password")]
        [TestCase("   ", "dummy-password")]
        [TestCase("test@example.com", null)]
        [TestCase("test@example.com", "")]
        [TestCase("test@example.com", "   ")]
        [TestCase(null, null)]
        [TestCase("", "")]
        public void GivenBlankValues_WhenCreatingInstance_ThenValuesAreStoredVerbatim(string? emailAddress, string? password)
        {
            AccountCredentials credentials = new(emailAddress!, password!);

            Assert.That(credentials.EmailAddress, Is.EqualTo(emailAddress));
            Assert.That(credentials.Password, Is.EqualTo(password));
        }

        [TestCase("test@example.com", "dummy-password")]
        [TestCase("solaire@example.org", "password123")]
        [TestCase("vasile.ciupitu@example.net", "pässwörd-42")]
        [TestCase("  padded@example.com  ", "  padded password  ")]
        [TestCase("Angetenar", "x")]
        public void GivenValues_WhenCreatingInstance_ThenValuesAreNotTrimmedOrAltered(string emailAddress, string password)
        {
            AccountCredentials credentials = new(emailAddress, password);

            Assert.Multiple(() =>
            {
                Assert.That(credentials.EmailAddress, Is.EqualTo(emailAddress));
                Assert.That(credentials.Password, Is.EqualTo(password));
            });
        }

        [Test]
        public void GivenTwoInstancesWithSameValues_WhenCompared_ThenTheyAreNotTheSameInstance()
        {
            AccountCredentials first = new("test@example.com", "dummy-password");
            AccountCredentials second = new("test@example.com", "dummy-password");

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.Not.SameAs(second));
                Assert.That(first, Is.Not.EqualTo(second));
                Assert.That(first, Is.EqualTo(first));
            });
        }

        [Test]
        public void GivenInstance_WhenComparedWithNullOrOtherType_ThenNotEqual()
        {
            AccountCredentials credentials = new("test@example.com", "dummy-password");

            Assert.Multiple(() =>
            {
                Assert.That(credentials, Is.Not.EqualTo((AccountCredentials?)null));
                Assert.That(credentials, Is.Not.EqualTo((object)"test@example.com"));
                Assert.That(credentials, Is.Not.EqualTo((object)42));
            });
        }

        [Test]
        public void GivenVeryLongValues_WhenCreatingInstance_ThenValuesAreStoredCompletely()
        {
            string emailAddress = new string('a', 1024) + "@example.com";
            string password = new string('p', 4096);
            AccountCredentials credentials = new(emailAddress, password);

            Assert.Multiple(() =>
            {
                Assert.That(credentials.EmailAddress, Is.EqualTo(emailAddress));
                Assert.That(credentials.EmailAddress.Length, Is.EqualTo(1036));
                Assert.That(credentials.Password, Is.EqualTo(password));
                Assert.That(credentials.Password.Length, Is.EqualTo(4096));
            });
        }

        [Test]
        public void GivenSeparateInstances_WhenCreated_ThenTheyDoNotShareState()
        {
            AccountCredentials first = new("test@example.com", "first-password");
            AccountCredentials second = new("solaire@example.org", "second-password");

            Assert.Multiple(() =>
            {
                Assert.That(first.EmailAddress, Is.EqualTo("test@example.com"));
                Assert.That(first.Password, Is.EqualTo("first-password"));
                Assert.That(second.EmailAddress, Is.EqualTo("solaire@example.org"));
                Assert.That(second.Password, Is.EqualTo("second-password"));
            });
        }
    }
}
