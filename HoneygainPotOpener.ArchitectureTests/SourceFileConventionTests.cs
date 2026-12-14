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
    public sealed class SourceFileConventionTests
    {
        private static readonly string[] CatchAllTypeNames = ["Helpers", "Utils", "Common", "Misc", "Shared"];

        private static readonly string[] ForbiddenNamespaceSuffixes =
            [".Interfaces", ".Services", ".Utilities", ".Helpers", ".Utils", ".Common", ".Misc"];

        [Test]
        public void GivenProductionSources_WhenChecked_ThenTheCollectionIsNotEmpty()
        {
            Assert.That(SourceDocuments.Production, Is.Not.Empty);
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenEveryFileDeclaresExactlyOneTypeMatchingItsName()
        {
            Assert.That(SourceDocuments.Production, Is.Not.Empty);

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                TypeDeclarationSyntax[] declarations = Declarations(document).ToArray();

                Assert.That(
                    declarations.Length,
                    Is.EqualTo(1),
                    $"{document.FileName} must contain exactly one declared type, including nested declarations.");

                Assert.That(
                    declarations[0].Identifier.Text,
                    Is.EqualTo(document.Stem),
                    $"{document.FileName} must match its declared type identifier (case-sensitive, without arity).");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenTheyUseBlockNamespaces()
        {
            Assert.That(SourceDocuments.Production, Is.Not.Empty);

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Unit.Members.OfType<FileScopedNamespaceDeclarationSyntax>(),
                    Is.Empty,
                    $"{document.FileName} must use a block namespace.");

                Assert.That(
                    document.Unit.Members.OfType<NamespaceDeclarationSyntax>().Count(),
                    Is.EqualTo(1),
                    $"{document.FileName} must declare exactly one block namespace.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenTheyContainNoTopLevelStatements()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Unit.Members.OfType<GlobalStatementSyntax>(),
                    Is.Empty,
                    $"{document.FileName} contains top-level statements.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoNestedTypesAreDeclared()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    Declarations(document).Count(declaration => declaration.Parent is TypeDeclarationSyntax),
                    Is.EqualTo(0),
                    $"{document.FileName} must not contain nested types.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNamespaceMatchesItsFolder()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                string expected = BuildExpectedNamespace(document);
                string actual = document.Unit.Members
                    .OfType<NamespaceDeclarationSyntax>()
                    .Select(declaration => declaration.Name.ToString())
                    .FirstOrDefault() ?? string.Empty;

                Assert.That(actual, Is.EqualTo(expected), $"{document.FileName} namespace must match its folder.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNamespaceSuffixesAreNotGeneric()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                string ns = document.Unit.Members
                    .OfType<NamespaceDeclarationSyntax>()
                    .Select(declaration => declaration.Name.ToString())
                    .FirstOrDefault() ?? string.Empty;

                foreach (string suffix in ForbiddenNamespaceSuffixes)
                {
                    Assert.That(
                        ns.EndsWith(suffix, StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName} must not use the '{suffix}' namespace suffix.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoCatchAllTypeNamesAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    CatchAllTypeNames.Contains(document.Stem),
                    Is.False,
                    $"{document.FileName} must not use a catch-all type name.");
            }
        }

        [Test]
        public void GivenSourceFiles_WhenChecked_ThenNoGlobalUsingsAreDeclared()
        {
            Assert.That(SourceDocuments.All, Is.Not.Empty);

            foreach (SourceDocument document in SourceDocuments.All)
            {
                Assert.That(
                    document.Unit.Usings.Any(usingDirective => usingDirective.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword)),
                    Is.False,
                    $"{document.FileName} must not declare global usings.");

                Assert.That(
                    document.FileName,
                    Is.Not.EqualTo("GlobalUsings.cs"),
                    "GlobalUsings.cs must not exist; usings are declared per file.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenExactlyOneBlankLinePrecedesTheNamespace()
        {
            Assert.That(SourceDocuments.Production, Is.Not.Empty);

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                string[] lines = document.Lines;
                int namespaceIndex = Array.FindIndex(
                    lines,
                    line => line.StartsWith("namespace ", StringComparison.Ordinal));

                Assert.That(namespaceIndex, Is.GreaterThanOrEqualTo(0), $"{document.FileName} must declare a namespace.");

                if (namespaceIndex == 0)
                {
                    continue;
                }

                Assert.That(
                    lines[namespaceIndex - 1].Trim(),
                    Is.Empty,
                    $"{document.FileName} requires a blank line before the namespace.");

                Assert.That(
                    namespaceIndex < 2 || lines[namespaceIndex - 2].Trim().Length != 0,
                    Is.True,
                    $"{document.FileName} requires exactly one blank line before the namespace.");
            }
        }

        [Test]
        public void GivenSourceFiles_WhenChecked_ThenNoFileScopedNamespaceSyntaxIsPresent()
        {
            foreach (SourceDocument document in SourceDocuments.All)
            {
                Assert.That(
                    document.Text,
                    Does.Not.Match(@"namespace\s+[\w.]+\s*;"),
                    $"{document.FileName} must not use a file-scoped namespace.");
            }
        }

        private static string BuildExpectedNamespace(SourceDocument document)
        {
            string relative = document.LogicalName.Replace("ProductionSources/", string.Empty, StringComparison.Ordinal);
            string[] segments = relative.Split('/');

            if (segments.Length <= 1)
            {
                return "HoneygainPotOpener";
            }

            return $"HoneygainPotOpener.{string.Join(".", segments[..^1])}";
        }

        private static IEnumerable<TypeDeclarationSyntax> Declarations(SourceDocument document)
            => document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>();
    }
}
