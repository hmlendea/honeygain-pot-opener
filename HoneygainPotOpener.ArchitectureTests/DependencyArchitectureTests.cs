using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.NUnit;
using NUnit.Framework;

using NuciWeb.Automation;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using Architecture = ArchUnitNET.Domain.Architecture;

namespace HoneygainPotOpener.ArchitectureTests
{
    [TestFixture]
    public sealed class DependencyArchitectureTests
    {
        private static readonly Architecture architecture = new ArchLoader()
            .LoadAssemblies(
                typeof(Program).Assembly,
                typeof(IWebProcessor).Assembly)
            .Build();

        [Test]
        public void GivenProductionAssembly_WhenLoaded_ThenItContainsProductionTypes()
        {
            Assert.That(
                Classes().That().ResideInAssembly(typeof(Program).Assembly).GetObjects(architecture),
                Is.Not.Empty,
                "The production assembly must contribute types to the architecture.");
        }

        [Test]
        public void GivenTestAssembly_WhenChecked_ThenItIsExcludedFromTheArchitecture()
        {
            IEnumerable<string> assemblyNames = Classes()
                .That().ResideInAssembly(typeof(Program).Assembly)
                .GetObjects(architecture)
                .Select(type => type.Assembly.Name);

            Assert.That(
                assemblyNames.Any(name => name.Contains("Tests", StringComparison.Ordinal)),
                Is.False,
                "Test types must be excluded from production dependency rules.");
        }

        [Test]
        public void GivenConfigurationTypes_WhenChecked_ThenTheyDoNotDependOnServiceTypes()
        {
            Classes().That().ResideInNamespace(typeof(OrchestratorSettings).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(BotService).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenConfigurationTypes_WhenChecked_ThenTheyDoNotDependOnProcessorTypes()
        {
            Classes().That().ResideInNamespace(typeof(OrchestratorSettings).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(HoneygainProcessor).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenConfigurationTypes_WhenChecked_ThenTheyDoNotDependOnLoggingTypes()
        {
            Classes().That().ResideInNamespace(typeof(OrchestratorSettings).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(MyOperation).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenLoggingTypes_WhenChecked_ThenTheyDoNotDependOnServiceTypes()
        {
            Classes().That().ResideInNamespace(typeof(MyOperation).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(BotService).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenLoggingTypes_WhenChecked_ThenTheyDoNotDependOnProcessorTypes()
        {
            Classes().That().ResideInNamespace(typeof(MyOperation).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(HoneygainProcessor).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenLoggingTypes_WhenChecked_ThenTheyDoNotDependOnConfigurationTypes()
        {
            Classes().That().ResideInNamespace(typeof(MyOperation).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(OrchestratorSettings).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenServiceLayer_WhenChecked_ThenItDoesNotDependOnProcessorImplementations()
        {
            Classes().That().ResideInNamespace(typeof(BotService).Namespace!)
                .Should().NotDependOnAny(Classes().That().Are(typeof(HoneygainProcessor)))
                .Check(architecture);
        }

        [Test]
        public void GivenServiceTypes_WhenChecked_ThenTheyDependOnTheProcessorContract()
        {
            Classes().That().Are(typeof(BotService))
                .Should().DependOnAny(Types().That().Are(typeof(IHoneygainProcessor)))
                .Check(architecture);
        }

        [Test]
        public void GivenConcreteProcessor_WhenChecked_ThenItDependsOnTheWebProcessorContract()
        {
            Classes().That().Are(typeof(HoneygainProcessor))
                .Should().DependOnAny(Types().That().HaveName("IWebProcessor"))
                .Check(architecture);
        }

        [Test]
        public void GivenConcreteProcessor_WhenChecked_ThenItDependsOnAccountCredentials()
        {
            Classes().That().Are(typeof(HoneygainProcessor))
                .Should().DependOnAny(Types().That().Are(typeof(AccountCredentials)))
                .Check(architecture);
        }

        [Test]
        public void GivenProcessorLayer_WhenChecked_ThenItDoesNotDependOnTheServiceLayer()
        {
            Classes().That().ResideInNamespace(typeof(HoneygainProcessor).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(BotService).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenProcessorLayer_WhenChecked_ThenItDoesNotDependOnLoggingTypes()
        {
            Classes().That().ResideInNamespace(typeof(HoneygainProcessor).Namespace!)
                .Should().NotDependOnAny(Classes().That().ResideInNamespace(typeof(MyOperation).Namespace!))
                .Check(architecture);
        }

        [Test]
        public void GivenCompositionRoot_WhenChecked_ThenItDependsOnTheServiceLayer()
        {
            Classes().That().Are(typeof(Program))
                .Should().DependOnAny(Types().That().Are(typeof(BotService)))
                .Check(architecture);
        }

        [Test]
        public void GivenCompositionRoot_WhenChecked_ThenItDependsOnConfigurationTypes()
        {
            Classes().That().Are(typeof(Program))
                .Should().DependOnAny(Types().That().Are(typeof(OrchestratorSettings), typeof(DebugSettings)))
                .Check(architecture);
        }

        [Test]
        public void GivenProductionAssembly_WhenChecked_ThenItContainsNoTestTypes()
        {
            IEnumerable<System.Type> types = typeof(Program).Assembly.GetTypes();

            Assert.That(
                types.Any(type => type.Namespace?.Contains("Tests", StringComparison.Ordinal) == true),
                Is.False,
                "The production assembly must not contain test types.");
        }

        [Test]
        public void GivenProductionAssembly_WhenChecked_ThenItDeclaresNoInternalsVisibleTo()
        {
            object[] attributes = typeof(Program).Assembly.GetCustomAttributes(
                typeof(InternalsVisibleToAttribute),
                false);

            Assert.That(attributes, Is.Empty, "Production code must not declare InternalsVisibleTo.");
        }

        [Test]
        public void GivenProductionAssembly_WhenChecked_ThenItDeclaresNoDependencyOnPersistenceFrameworks()
        {
            IEnumerable<string> dependencies = Classes()
                .That().ResideInAssembly(typeof(Program).Assembly)
                .GetObjects(architecture)
                .SelectMany(type => type.Dependencies)
                .Select(dependency => dependency.Target.FullName);

            string[] forbiddenFragments =
            [
                "EntityFramework", "DynamoDB", "Dapper", "MediatR", "AspNetCore"
            ];

            foreach (string fragment in forbiddenFragments)
            {
                Assert.That(
                    dependencies.Any(name => name.Contains(fragment, StringComparison.Ordinal)),
                    Is.False,
                    $"Production code must not depend on '{fragment}'.");
            }
        }

        [Test]
        public void GivenProductionAssembly_WhenChecked_ThenItContainsNoControllersHandlersOrRepositories()
        {
            IEnumerable<string> names = typeof(Program).Assembly.GetTypes()
                .Select(type => type.Name);

            string[] forbiddenSuffixes = ["Controller", "Handler", "Repository"];

            foreach (string suffix in forbiddenSuffixes)
            {
                Assert.That(
                    names.Any(name => name.EndsWith(suffix, StringComparison.Ordinal)),
                    Is.False,
                    $"Production code must not contain '{suffix}' types (no web or persistence layer exists in this application).");
            }
        }

        [Test]
        public void GivenTopLevelNamespaces_WhenChecked_ThenNoDependencyCyclesExist()
        {
            string[] namespaces =
            [
                typeof(OrchestratorSettings).Namespace!,
                typeof(MyOperation).Namespace!,
                typeof(HoneygainProcessor).Namespace!,
                typeof(BotService).Namespace!,
                "HoneygainPotOpener"
            ];

            foreach (string source in namespaces)
            {
                foreach (string target in namespaces)
                {
                    if (string.Equals(source, target, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Assert.That(
                        HasDependency(source, target) && HasDependency(target, source),
                        Is.False,
                        $"Dependency cycle between '{source}' and '{target}'.");
                }
            }
        }

        private static bool HasDependency(string sourceNamespace, string targetNamespace)
        {
            IEnumerable<IType> sources = Classes().That().ResideInNamespace(sourceNamespace)
                .GetObjects(architecture);

            IEnumerable<IType> targets = Classes().That().ResideInNamespace(targetNamespace)
                .GetObjects(architecture);

            HashSet<string> targetNames = targets.Select(target => target.FullName).ToHashSet();

            return sources
                .SelectMany(source => source.Dependencies.Select(dependency => dependency.Target.FullName))
                .Any(name => targetNames.Contains(name));
        }
    }
}
