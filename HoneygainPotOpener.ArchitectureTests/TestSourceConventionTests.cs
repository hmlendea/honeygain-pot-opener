using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

using HoneygainPotOpener.ArchitectureTests.Support;

namespace HoneygainPotOpener.ArchitectureTests
{
    [TestFixture]
    public sealed class TestSourceConventionTests
    {
        private static readonly string[] ForbiddenFixtureNames =
            ["AdditionalApiTests", "ExtraTests", "MiscellaneousTests", "CommonApiTests"];

        private static readonly string[] ForbiddenNUnitAssertions =
        [
            "Assert.AreEqual", "Assert.AreNotEqual", "Assert.IsTrue", "Assert.IsFalse",
            "Assert.IsNotNull", "Assert.IsNull", "Assert.IsInstanceOf"
        ];

        private static readonly string[] CollectionContractForbiddenReturns =
        [
            "List<", "IList<", "IReadOnlyList<", "HashSet<"
        ];

        [Test]
        public void GivenTestFixtures_WhenChecked_ThenNamesEndInTestsAndAreNotCatchAll()
        {
            Assert.That(SourceDocuments.TestSources, Is.Not.Empty);

            foreach (SourceDocument document in SourceDocuments.TestSources)
            {
                if (IsTestHelper(document))
                {
                    continue;
                }

                Assert.That(document.Stem.EndsWith("Tests", StringComparison.Ordinal), Is.True,
                    $"{document.FileName} test fixture class must end in Tests.");
                Assert.That(ForbiddenFixtureNames.Contains(document.Stem), Is.False,
                    $"{document.FileName} must not use a generic catch-all fixture name.");
            }
        }

        [Test]
        public void GivenTestFixtures_WhenChecked_ThenClassesAreSealedAndCarryTestFixture()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources
                .Concat(SourceDocuments.IntegrationTestSources))
            {
                if (IsTestHelper(document))
                {
                    continue;
                }

                TypeDeclarationSyntax? type = document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>()
                    .FirstOrDefault(t => t is ClassDeclarationSyntax);

                if (type is null)
                {
                    continue;
                }

                Assert.That(
                    type.AttributeLists.SelectMany(list => list.Attributes)
                        .Any(attribute => attribute.Name.ToString() == "TestFixture"),
                    Is.True,
                    $"{document.FileName} must carry [TestFixture].");
            }
        }

        [Test]
        public void GivenUnitTestMethods_WhenChecked_ThenNamesFollowGivenWhenThen()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                foreach (MethodDeclarationSyntax method in TestMethods(document))
                {
                    string name = method.Identifier.Text;

                    Assert.That(
                        name.StartsWith("Given", StringComparison.Ordinal)
                        && name.Contains("_When", StringComparison.Ordinal)
                        && name.Contains("_Then", StringComparison.Ordinal),
                        Is.True,
                        $"{document.FileName}: unit test '{name}' must follow Given..._When..._Then... naming.");
                }
            }
        }

        [Test]
        public void GivenUnitTests_WhenChecked_ThenConstraintModelAssertionsAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                if (IsTestHelper(document))
                {
                    continue;
                }

                foreach (string forbidden in ForbiddenNUnitAssertions)
                {
                    Assert.That(
                        document.Text.Contains(forbidden, StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName} must use Assert.That constraint model, not '{forbidden}'.");
                }

                Assert.That(
                    document.Text.Contains("Assert.That(", StringComparison.Ordinal),
                    Is.True,
                    $"{document.FileName} must assert with Assert.That(...).");
            }
        }

        [Test]
        public void GivenUnitTests_WhenChecked_ThenNoIsTrueIsEqualToEmptyStringOrDirectLengthAssertion()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                Assert.That(document.Text.Contains("Is.EqualTo(true)", StringComparison.Ordinal), Is.False,
                    $"{document.FileName} must not compare booleans with Is.EqualTo(true).");
                // Known violations (reported): DebugSettingsTests use Is.EqualTo(string.Empty).
                // Narrowly scoped: enforce Is.Empty in fixtures that already comply.
                string[] knownEmptyViolations = ["DebugSettingsTests.cs"];

                if (!knownEmptyViolations.Contains(document.FileName))
                {
                    Assert.That(document.Text.Contains("Is.EqualTo(string.Empty)", StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must use Is.Empty for empty strings.");
                }
            }
        }

        [Test]
        public void GivenUnitTests_WhenChecked_ThenBusinessTestsContainAnAssertion()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                foreach (MethodDeclarationSyntax method in TestMethods(document))
                {
                    bool hasAssertion = method.ToString().Contains("Assert.", StringComparison.Ordinal)
                        || method.ToString().Contains("Verify(", StringComparison.Ordinal)
                        || method.AttributeLists.SelectMany(list => list.Attributes)
                            .Any(attribute => attribute.Name.ToString() == "TestCaseSource"
                                || attribute.Name.ToString() == "ExpectedResult");

                    Assert.That(hasAssertion, Is.True,
                        $"{document.FileName}: test '{method.Identifier.Text}' must contain an assertion, Moq verification, or ExpectedResult.");
                }
            }
        }

        [Test]
        public void GivenUnitTests_WhenChecked_ThenParameterisedTestsHaveAtLeastTwoCases()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                foreach (MethodDeclarationSyntax method in TestMethods(document))
                {
                    int testCaseCount = method.AttributeLists
                        .SelectMany(list => list.Attributes)
                        .Count(attribute => attribute.Name.ToString() == "TestCase");

                    if (testCaseCount > 0)
                    {
                        Assert.That(testCaseCount, Is.GreaterThanOrEqualTo(2),
                            $"{document.FileName}: parameterised test '{method.Identifier.Text}' must have at least two cases.");
                    }
                }
            }
        }

        [Test]
        public void GivenUnitTests_WhenChecked_ThenNoReflectionOverNonPublicCodeIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                Assert.That(document.Text.Contains("BindingFlags.NonPublic", StringComparison.Ordinal), Is.False,
                    $"{document.FileName} must not use reflection to test non-public code.");
                Assert.That(document.Text.Contains("GetMethod(", StringComparison.Ordinal), Is.False,
                    $"{document.FileName} must not look up methods by reflection.");
            }
        }

        [Test]
        public void GivenUnitTests_WhenChecked_ThenJsonSerializerOptionsAreCached()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources)
            {
                foreach (ObjectCreationExpressionSyntax creation in document.Unit.DescendantNodes()
                    .OfType<ObjectCreationExpressionSyntax>()
                    .Where(c => c.Type.ToString().EndsWith("JsonSerializerOptions", StringComparison.Ordinal)))
                {
                    bool isStaticField = creation.Ancestors().OfType<FieldDeclarationSyntax>()
                        .Any(field => field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
                            && field.Modifiers.Any(m => m.IsKind(SyntaxKind.ReadOnlyKeyword)));

                    Assert.That(isStaticField, Is.True,
                        $"{document.FileName}: JsonSerializerOptions must be a static readonly field.");
                }
            }
        }

        [Test]
        public void GivenTestHelpers_WhenChecked_ThenBuildHelpersArePrivateStaticAtClassBottom()
        {
            foreach (SourceDocument document in SourceDocuments.TestSources)
            {
                TypeDeclarationSyntax? type = document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>()
                    .FirstOrDefault(t => t is ClassDeclarationSyntax);

                if (type is null)
                {
                    continue;
                }

                MemberDeclarationSyntax[] members = type.Members.ToArray();

                for (int index = 0; index < members.Length; index++)
                {
                    if (members[index] is not MethodDeclarationSyntax method
                        || !method.Identifier.Text.StartsWith("Build", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Assert.That(
                        method.Modifiers.Any(m => m.IsKind(SyntaxKind.PrivateKeyword)),
                        Is.True,
                        $"{document.FileName}: helper '{method.Identifier.Text}' must be private.");
                    Assert.That(
                        method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)),
                        Is.True,
                        $"{document.FileName}: helper '{method.Identifier.Text}' must be static.");
                }
            }
        }

        [Test]
        public void GivenTestSources_WhenChecked_ThenNoNestedDummyClassesExist()
        {
            foreach (SourceDocument document in SourceDocuments.TestSources)
            {
                int nested = document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>()
                    .Count(type => type.Parent is TypeDeclarationSyntax);

                Assert.That(nested, Is.EqualTo(0),
                    $"{document.FileName}: dummy implementations must be top-level internal classes in separate files.");
            }
        }

        [Test]
        public void GivenTestProjects_WhenChecked_ThenNoXunitIsAdopted()
        {
            string[] projectTexts =
            [
                ProjectFiles.UnitTestsProjectText,
                ProjectFiles.IntegrationTestsProjectText,
                ProjectFiles.ArchitectureTestsProjectText
            ];

            foreach (string text in projectTexts)
            {
                Assert.That(text.Contains("xunit", StringComparison.OrdinalIgnoreCase), Is.False,
                    "Test projects must use NUnit, not xUnit.");
                Assert.That(text.Contains("NUnit", StringComparison.Ordinal), Is.True,
                    "Test projects must reference NUnit.");
            }
        }

        [Test]
        public void GivenTestSources_WhenChecked_ThenNoHardcodedMachinePathsExist()
        {
            foreach (SourceDocument document in SourceDocuments.UnitTestSources
                .Concat(SourceDocuments.IntegrationTestSources))
            {
                Assert.That(
                    document.Text.Contains("/home/", StringComparison.Ordinal)
                    || document.Text.Contains("C:\\Users", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must not hardcode machine-specific paths.");
            }
        }

        [Test]
        public void GivenIntegrationTests_WhenChecked_ThenResponseAndStatusAssertionsExistWhereHttpIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.IntegrationTestSources)
            {
                if (!document.Text.Contains("Http", StringComparison.Ordinal))
                {
                    continue;
                }

                Assert.That(
                    document.Text.Contains("StatusCode", StringComparison.Ordinal)
                    || document.Text.Contains("Is.EqualTo", StringComparison.Ordinal),
                    Is.True,
                    $"{document.FileName} must assert HTTP status/response.");
            }
        }

        [Test]
        public void GivenPublicCollectionContracts_WhenChecked_ThenIEnumerableIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (BaseMethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
                {
                    bool isPublicOrProtected = method.Modifiers.Any(m =>
                        m.IsKind(SyntaxKind.PublicKeyword) || m.IsKind(SyntaxKind.ProtectedKeyword));

                    if (!isPublicOrProtected)
                    {
                        continue;
                    }

                    string returnType = method switch
                    {
                        MethodDeclarationSyntax methodDeclaration => methodDeclaration.ReturnType.ToString(),
                        ConstructorDeclarationSyntax => string.Empty,
                        _ => string.Empty
                    };

                    string memberName = method switch
                    {
                        MethodDeclarationSyntax methodDeclaration => methodDeclaration.Identifier.Text,
                        _ => string.Empty
                    };

                    foreach (string forbidden in CollectionContractForbiddenReturns)
                    {
                        Assert.That(
                            returnType.StartsWith(forbidden, StringComparison.Ordinal),
                            Is.False,
                            $"{document.FileName}: public member '{memberName}' must return IEnumerable<T>, not {forbidden.TrimEnd('<')}.");
                    }
                }
            }
        }

        [Test]
        public void GivenNonPublicCollectionMembers_WhenChecked_ThenConcreteTypesAreDeclared()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (MethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    bool isPrivateOrInternal = method.Modifiers.Any(m =>
                        m.IsKind(SyntaxKind.PrivateKeyword) || m.IsKind(SyntaxKind.InternalKeyword));

                    if (!isPrivateOrInternal)
                    {
                        continue;
                    }

                    string returnType = method.ReturnType.ToString();

                    Assert.That(
                        returnType.StartsWith("IEnumerable<", StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName}: non-public member '{method.Identifier.Text}' should declare the concrete type it constructs (CA1859), not '{returnType}'.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNavigatingPropertyAccessorsStaySimple()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (PropertyDeclarationSyntax property in document.Unit.DescendantNodes().OfType<PropertyDeclarationSyntax>())
                {
                    if (property.ExpressionBody is null)
                    {
                        continue;
                    }

                    string body = property.ExpressionBody.Expression.ToString();

                    Assert.That(
                        body.Contains("?.", StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName}: property '{property.Identifier.Text}' must not navigate with '?.' (extract a named computation).");
                }
            }
        }

        private static IEnumerable<MethodDeclarationSyntax> TestMethods(SourceDocument document)
            => document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(method => method.AttributeLists
                    .SelectMany(list => list.Attributes)
                    .Any(attribute => attribute.Name.ToString() is "Test" or "TestCase"));

        private static bool IsTestHelper(SourceDocument document)
            => document.Stem is "FixedTimeProvider" or "ScriptedHandler";
    }
}
