using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

using HoneygainPotOpener.ArchitectureTests.Support;

namespace HoneygainPotOpener.ArchitectureTests
{
    [TestFixture]
    public sealed class SettingsEnumerationAndLoggingConventionTests
    {
        private static readonly string[] DateTimeWithoutProviderPatterns =
        [
            @"\bDateTime\.Parse\s*\(",
            @"\bDateTime\.TryParse\s*\(",
            @"\bDateTimeOffset\.Parse\s*\(",
            @"\bDateTimeOffset\.TryParse\s*\(",
            @"\bDateTime\.ParseExact\s*\([^)]*\)",
            @"\bDateTime\.TryParseExact\s*\([^)]*\)"
        ];

        [Test]
        public void GivenSettingsClasses_WhenChecked_ThenTheyArePublicSealedAndLiveInConfiguration()
        {
            foreach (SourceDocument document in SourceDocuments.Production
                .Where(d => d.Stem.EndsWith("Settings", StringComparison.Ordinal)))
            {
                string ns = document.Unit.Members.OfType<NamespaceDeclarationSyntax>()
                    .Select(n => n.Name.ToString()).FirstOrDefault() ?? string.Empty;

                Assert.That(ns, Does.EndWith(".Configuration"),
                    $"{document.FileName} settings class must live in the Configuration namespace.");

                TypeDeclarationSyntax type = document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>().Single();

                Assert.That(type.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword)), Is.True,
                    $"{document.FileName} must be public.");
                Assert.That(type.Modifiers.Any(m => m.IsKind(SyntaxKind.SealedKeyword)), Is.True,
                    $"{document.FileName} must be sealed.");
            }
        }

        [Test]
        public void GivenAppSettings_WhenChecked_ThenEveryKeyUsesCamelCase()
        {
            string text = ProjectFiles.AppSettingsText;

            foreach (Match match in Regex.Matches(text, @"""([A-Za-z0-9_]+)""\s*:"))
            {
                string key = match.Groups[1].Value;

                Assert.That(
                    Regex.IsMatch(key, @"^[a-z][A-Za-z0-9]*$"),
                    Is.True,
                    $"Configuration key '{key}' must be camelCase.");
            }
        }

        [Test]
        public void GivenSettingsClasses_WhenChecked_ThenNoConfigurationKeyNameDiffersOnlyByCase()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (AttributeSyntax attribute in document.Unit.DescendantNodes().OfType<AttributeSyntax>()
                    .Where(a => a.Name.ToString() == "ConfigurationKeyName"))
                {
                    string argument = attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression.ToString().Trim('"') ?? string.Empty;

                    PropertyDeclarationSyntax? property = attribute.Parent?.Parent as PropertyDeclarationSyntax;

                    if (property is null)
                    {
                        continue;
                    }

                    string propertyName = property.Identifier.Text;

                    Assert.That(
                        string.Equals(argument, propertyName, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(argument, propertyName, StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName}: [ConfigurationKeyName] on '{propertyName}' differs only by case and is forbidden.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenDateTimeParsingUsesAProvider()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string pattern in DateTimeWithoutProviderPatterns)
                {
                    // Calls that include CultureInfo anywhere on the same line are acceptable.
                    foreach (string line in document.Lines.Where(l => Regex.IsMatch(l, pattern)))
                    {
                        Assert.That(
                            line.Contains("CultureInfo", StringComparison.Ordinal),
                            Is.True,
                            $"{document.FileName}: date/time parsing must pass a format provider: {line.Trim()}");
                    }
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenJsonSerializerOptionsAreNotAllocatedPerCall()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (ObjectCreationExpressionSyntax creation in document.Unit.DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
                    .Where(c => c.Type.ToString().EndsWith("JsonSerializerOptions", StringComparison.Ordinal)))
                {
                    SyntaxNode? ancestor = creation.Ancestors().FirstOrDefault();

                    bool isStaticField = creation.Ancestors().OfType<FieldDeclarationSyntax>()
                        .Any(field => field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
                            && field.Modifiers.Any(m => m.IsKind(SyntaxKind.ReadOnlyKeyword)));

                    Assert.That(isStaticField, Is.True,
                        $"{document.FileName}: JsonSerializerOptions must be a static readonly field.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenRegexInstancesCarryATimeout()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (ObjectCreationExpressionSyntax creation in document.Unit.DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
                    .Where(c => c.Type.ToString() == "Regex"))
                {
                    string arguments = creation.ArgumentList?.ToString() ?? string.Empty;

                    bool hasTimeout = creation.ArgumentList?.Arguments.Count >= 3
                        || arguments.Contains("TimeSpan", StringComparison.Ordinal)
                        || arguments.Contains("timeout", StringComparison.OrdinalIgnoreCase);

                    Assert.That(hasTimeout, Is.True,
                        $"{document.FileName}: Regex construction must specify a timeout.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoRegexIsBuiltFromUserInput()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string line in document.Lines.Where(l => l.Contains("new Regex(", StringComparison.Ordinal)))
                {
                    Assert.That(
                        line.Contains("Regex.Escape", StringComparison.Ordinal),
                        Is.True,
                        $"{document.FileName}: Regex built from data must use Regex.Escape: {line.Trim()}");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenStringStartsEndsWithCharUseCharOverloads()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    Regex.IsMatch(document.Text, @"\.(StartsWith|EndsWith)\(""[^""].""\)"),
                    Is.False,
                    $"{document.FileName}: single-character StartsWith/EndsWith checks must use the char overload.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenTryGetValueIsPreferredOverContainsKeyPlusIndexer()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                bool usesContainsKey = document.Text.Contains(".ContainsKey(", StringComparison.Ordinal);
                bool usesIndexerAfter = document.Text.Contains("[", StringComparison.Ordinal);

                Assert.That(usesContainsKey && usesIndexerAfter, Is.False,
                    $"{document.FileName} must prefer TryGetValue over ContainsKey plus indexer.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenKnownSensitiveValuesAreNotLoggedUnmasked()
        {
            string[] sensitiveIdentifiers = ["Password", "password", "Secret", "Token"];

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (InvocationExpressionSyntax invocation in document.Unit.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    string callee = invocation.Expression.ToString();

                    bool isLoggingCall = callee.Contains("logger.", StringComparison.OrdinalIgnoreCase)
                        || callee.Contains("Info(", StringComparison.Ordinal)
                        || callee.Contains("Warn(", StringComparison.Ordinal)
                        || callee.Contains("Error(", StringComparison.Ordinal)
                        || callee.Contains("Fatal(", StringComparison.Ordinal)
                        || callee.Contains("Debug(", StringComparison.Ordinal);

                    if (!isLoggingCall)
                    {
                        continue;
                    }

                    foreach (ArgumentSyntax argument in invocation.ArgumentList.Arguments)
                    {
                        string text = argument.Expression.ToString();

                        foreach (string identifier in sensitiveIdentifiers)
                        {
                            Assert.That(
                                text.Contains(identifier, StringComparison.Ordinal)
                                    && !text.Contains("MyLogInfoKey", StringComparison.Ordinal)
                                    && !text.Contains("LogInfoKey", StringComparison.Ordinal),
                                Is.False,
                                $"{document.FileName}: sensitive value '{identifier}' must be logged through a masked LogInfoKey, not free text.");
                        }
                    }
                }
            }
        }

        [Test]
        public void GivenNuciLogCalls_WhenChecked_ThenAnOperationIsIncluded()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (InvocationExpressionSyntax invocation in document.Unit.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    string callee = invocation.Expression.ToString();

                    // NuciLog calls are the ILogger methods Info/Warn/Error/Fatal/Debug with an Operation first argument.
                    bool isNuciLogCall = Regex.IsMatch(callee, @"(Info|Warn|Error|Fatal|Debug)\s*$")
                        && invocation.ArgumentList.Arguments.Count >= 1;

                    if (!isNuciLogCall)
                    {
                        continue;
                    }

                    string firstArgument = invocation.ArgumentList.Arguments[0].Expression.ToString();

                    Assert.That(
                        firstArgument.Contains("Operation", StringComparison.Ordinal)
                        || firstArgument.Contains("operation", StringComparison.Ordinal),
                        Is.True,
                        $"{document.FileName}: NuciLog call must include an Operation as its first argument: {invocation.ToString()}");
                }
            }
        }

        [Test]
        public void GivenCustomLoggingTypes_WhenChecked_ThenTheyLiveInTheLoggingNamespace()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                bool derivesFromOperationOrLogInfoKey = document.Text.Contains(": Operation", StringComparison.Ordinal)
                    || document.Text.Contains(": LogInfoKey", StringComparison.Ordinal);

                if (!derivesFromOperationOrLogInfoKey)
                {
                    continue;
                }

                string ns = document.Unit.Members.OfType<NamespaceDeclarationSyntax>()
                    .Select(n => n.Name.ToString()).FirstOrDefault() ?? string.Empty;

                Assert.That(ns.EndsWith(".Logging", StringComparison.Ordinal), Is.True,
                    $"{document.FileName}: custom Operation/LogInfoKey types must live in the Logging namespace.");
            }
        }

        [Test]
        public void GivenSensitiveLogInfoKeys_WhenChecked_ThenSensitiveConstructorIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production
                .Where(d => d.Text.Contains("LogInfoKey", StringComparison.Ordinal)))
            {
                foreach (ConstructorDeclarationSyntax constructor in document.Unit.DescendantNodes().OfType<ConstructorDeclarationSyntax>())
                {
                    string initializer = constructor.Initializer?.ToString() ?? string.Empty;

                    bool mentionsSensitive = constructor.ParameterList.Parameters
                        .Any(p => p.Identifier.Text.Contains("ensitive", StringComparison.Ordinal));

                    if (mentionsSensitive)
                    {
                        Assert.That(initializer.Contains("true", StringComparison.Ordinal), Is.True,
                            $"{document.FileName}: sensitive keys must pass true to the base constructor.");
                    }
                }
            }
        }

        [Test]
        public void GivenEnumerations_WhenChecked_ThenNoEnumNamespaceSuffixIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                string ns = document.Unit.Members.OfType<NamespaceDeclarationSyntax>()
                    .Select(n => n.Name.ToString()).FirstOrDefault() ?? string.Empty;

                Assert.That(ns.EndsWith(".Enumerations", StringComparison.Ordinal), Is.False);
                Assert.That(ns.EndsWith(".Enums", StringComparison.Ordinal), Is.False);
            }
        }

        [Test]
        public void GivenEnumerationClasses_WhenChecked_ThenTemplateShapeIsPresent()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                bool isEnumerationClass = document.Text.Contains("IEquatable<", StringComparison.Ordinal)
                    && document.Text.Contains("FromString", StringComparison.Ordinal);

                if (!isEnumerationClass)
                {
                    continue;
                }

                string[] requiredFragments =
                [
                    "GetValues", "Equals", "GetHashCode", "operator ==", "operator !="
                ];

                foreach (string fragment in requiredFragments)
                {
                    Assert.That(
                        document.Text.Contains(fragment, StringComparison.Ordinal),
                        Is.True,
                        $"{document.FileName}: enumeration class must contain '{fragment}'.");
                }
            }
        }

        [Test]
        public void GivenExceptions_WhenChecked_ThenCustomExceptionShapesAreValid()
        {
            foreach (SourceDocument document in SourceDocuments.Production
                .Where(d => d.Stem.EndsWith("Exception", StringComparison.Ordinal)))
            {
                Assert.That(document.Stem.EndsWith("Exception", StringComparison.Ordinal), Is.True);

                TypeDeclarationSyntax type = document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>().Single();

                foreach (ConstructorDeclarationSyntax constructor in type.Members.OfType<ConstructorDeclarationSyntax>())
                {
                    bool hasInnerExceptionOverload = type.Members.OfType<ConstructorDeclarationSyntax>()
                        .Any(other => other.ParameterList.Parameters.Any(p => p.Type?.ToString() == "Exception"));

                    Assert.That(hasInnerExceptionOverload, Is.True,
                        $"{document.FileName}: each constructor must have an inner-exception overload.");
                }
            }
        }

        [Test]
        public void GivenMappingTypes_WhenChecked_ThenMappingConventionsAreFollowed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                bool isMappingFile = document.FileName.Contains("Mapping", StringComparison.Ordinal);

                if (!isMappingFile)
                {
                    Assert.That(
                        document.Text.Contains("ToServiceModel", StringComparison.Ordinal)
                        || document.Text.Contains("ToDataObject", StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName}: mapping methods must live only in *MappingExtensions files.");
                    continue;
                }

                Assert.That(document.Stem.EndsWith("MappingExtensions", StringComparison.Ordinal), Is.True,
                    $"{document.FileName} must be named *MappingExtensions.cs.");

                string ns = document.Unit.Members.OfType<NamespaceDeclarationSyntax>()
                    .Select(n => n.Name.ToString()).FirstOrDefault() ?? string.Empty;

                Assert.That(ns.EndsWith(".Mapping", StringComparison.Ordinal), Is.True,
                    $"{document.FileName} must live in a .Mapping namespace.");
            }
        }

        [Test]
        public void GivenControllers_WhenChecked_ThenControllerConventionsAreFollowed()
        {
            foreach (SourceDocument document in SourceDocuments.Production
                .Where(d => d.Stem.EndsWith("Controller", StringComparison.Ordinal)))
            {
                Assert.That(document.Stem.EndsWith("sController", StringComparison.Ordinal), Is.True,
                    $"{document.FileName} controller name must be a pluralised noun plus Controller.");

                Assert.That(
                    document.Text.Contains("ActionResult<", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} actions must return non-generic ActionResult.");
            }
        }
    }
}
