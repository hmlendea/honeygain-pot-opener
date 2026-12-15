using NUnit.Framework;

using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests
{
    [TestFixture]
    public sealed class InterfaceConformanceTests
    {
        [Test]
        public void GivenProductionTypes_WhenInspected_ThenTheyImplementTheirContracts()
        {
            Assert.Multiple(() =>
            {
                Assert.That(typeof(IHoneygainProcessor).IsAssignableFrom(typeof(HoneygainProcessor)), Is.True);
                Assert.That(typeof(IHoneygainProcessor).IsAssignableFrom(typeof(OrchestratorClient)), Is.False);
                Assert.That(typeof(IBotService).IsAssignableFrom(typeof(BotService)), Is.True);
                Assert.That(typeof(IOrchestratorClient).IsAssignableFrom(typeof(OrchestratorClient)), Is.True);
                Assert.That(typeof(IHoneygainProcessor).IsAssignableFrom(typeof(BotService)), Is.False);
            });
        }

        [Test]
        public void GivenConcreteTypes_WhenInspected_ThenTheyAreSealedComparableContracts()
        {
            Assert.Multiple(() =>
            {
                Assert.That(typeof(HoneygainProcessor).IsSealed, Is.True);
                Assert.That(typeof(BotService).IsSealed, Is.True);
                Assert.That(typeof(OrchestratorClient).IsSealed, Is.True);
                Assert.That(typeof(ExecutionReport).IsSealed, Is.True);
                Assert.That(typeof(GetNextPotRequest).IsSealed, Is.True);
                Assert.That(typeof(GetNextPotResponse).IsSealed, Is.True);
                Assert.That(typeof(UpdatePotLastOpenedAtRequest).IsSealed, Is.True);
            });
        }
    }
}
