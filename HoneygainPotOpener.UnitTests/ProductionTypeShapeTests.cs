using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using NUnit.Framework;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener.UnitTests
{
    [TestFixture]
    public sealed class ProductionTypeShapeTests
    {
        private static Type[] ProductionTypes() =>
        [
            typeof(AccountCredentials),
            typeof(DebugSettings),
            typeof(OrchestratorSettings),
            typeof(MyLogInfoKey),
            typeof(MyOperation),
            typeof(HoneygainProcessor),
            typeof(IHoneygainProcessor),
            typeof(BotService),
            typeof(IBotService),
            typeof(OrchestratorClient),
            typeof(IOrchestratorClient),
            typeof(ExecutionReport),
            typeof(GetNextPotRequest),
            typeof(GetNextPotResponse),
            typeof(UpdatePotLastOpenedAtRequest),
            typeof(WebDriverFactory),
            typeof(Program)
        ];

        [Test]
        public void GivenProductionTypes_WhenInspected_ThenAllArePublic()
        {
            Assert.That(ProductionTypes().All(type => type.IsPublic), Is.True);
        }

        [Test]
        public void GivenProductionClasses_WhenInspected_ThenAllConcreteClassesAreSealed()
        {
            Type[] concrete = ProductionTypes().Where(type => type.IsClass && !type.IsInterface).ToArray();

            Assert.Multiple(() =>
            {
                Assert.That(concrete.All(type => type.IsSealed), Is.True);
                Assert.That(concrete.Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal),
                    Is.EqualTo(new[]
                    {
                        "AccountCredentials", "BotService", "DebugSettings", "ExecutionReport",
                        "GetNextPotRequest", "GetNextPotResponse", "HoneygainProcessor", "MyLogInfoKey",
                        "MyOperation", "OrchestratorClient", "OrchestratorSettings", "Program",
                        "UpdatePotLastOpenedAtRequest", "WebDriverFactory"
                    }));
            });
        }

        [Test]
        public void GivenInterfaces_WhenInspected_ThenTheyExposeOnlyTheirDocumentedMethods()
        {
            Assert.Multiple(() =>
            {
                Assert.That(typeof(IHoneygainProcessor).GetMethods().Select(method => method.Name).OrderBy(name => name, StringComparer.Ordinal),
                    Is.EqualTo(new[] { "ClaimReward", "LogIn", "OpenPot" }));
                Assert.That(typeof(IBotService).GetMethods().Select(method => method.Name),
                    Is.EqualTo(new[] { "RunAsync" }));
                Assert.That(typeof(IOrchestratorClient).GetMethods().Select(method => method.Name).OrderBy(name => name, StringComparer.Ordinal),
                    Is.EqualTo(new[] { "GetNextPotAccountAsync", "UpdatePotLastOpenedAtAsync" }));
            });
        }

        [Test]
        public void GivenProductionAssembly_WhenInspected_ThenItHasNoInternalsVisibleTo()
        {
            Assembly assembly = typeof(AccountCredentials).Assembly;

            Assert.That(assembly.GetCustomAttributes<InternalsVisibleToAttribute>(), Is.Empty);
        }

        [Test]
        public void GivenSettingsTypes_WhenInspected_ThenTheyHaveWritableProperties()
        {
            Assert.Multiple(() =>
            {
                Assert.That(typeof(DebugSettings).GetProperty("IsDebugMode")!.CanWrite, Is.True);
                Assert.That(typeof(DebugSettings).GetProperty("CrashScreenshotFileName")!.CanWrite, Is.True);
                Assert.That(typeof(DebugSettings).GetProperty("CrashPageFileName")!.CanWrite, Is.True);
                Assert.That(typeof(DebugSettings).GetProperty("IsCrashScreenshotEnabled")!.CanWrite, Is.False);
                Assert.That(typeof(DebugSettings).GetProperty("IsCrashPageEnabled")!.CanWrite, Is.False);
                Assert.That(typeof(DebugSettings).GetProperty("IsHeadless")!.CanWrite, Is.False);
                Assert.That(typeof(OrchestratorSettings).GetProperty("HasValidConfiguration")!.CanWrite, Is.False);
                Assert.That(typeof(AccountCredentials).GetProperty("EmailAddress")!.CanWrite, Is.False);
                Assert.That(typeof(AccountCredentials).GetProperty("Password")!.CanWrite, Is.False);
            });
        }

        [Test]
        public void GivenProgramType_WhenInspected_ThenItIsPublicSealedWithNoPublicInstanceMembers()
        {
            Assert.Multiple(() =>
            {
                Assert.That(typeof(Program).IsPublic, Is.True);
                Assert.That(typeof(Program).IsSealed, Is.True);
                Assert.That(typeof(Program).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly), Is.Empty);
            });
        }
    }
}
