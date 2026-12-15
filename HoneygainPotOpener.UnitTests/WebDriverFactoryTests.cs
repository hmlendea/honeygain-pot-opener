using NUnit.Framework;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.UnitTests
{
    [TestFixture]
    public sealed class WebDriverFactoryTests
    {
        [Test]
        public void GivenDebugSettings_WhenConstructingFactory_ThenConstructionSucceeds()
        {
            WebDriverFactory factory = new(new DebugSettings());

            Assert.That(factory, Is.Not.Null);
        }

        [Test]
        public void GivenNullDebugSettings_WhenConstructingFactory_ThenConstructionStillSucceeds()
        {
            WebDriverFactory factory = new(null!);

            Assert.That(factory, Is.Not.Null);
        }

        [Test]
        public void GivenTwoFactories_WhenConstructed_ThenTheyAreDistinctInstances()
        {
            WebDriverFactory first = new(new DebugSettings());
            WebDriverFactory second = new(new DebugSettings());

            Assert.That(first, Is.Not.SameAs(second));
        }
    }
}
