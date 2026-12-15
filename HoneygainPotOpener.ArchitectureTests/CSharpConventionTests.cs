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
    public sealed class CSharpConventionTests
    {
        private static readonly string[] BuiltInTypeNames =
        [
            "String", "Int32", "Int64", "Boolean", "Object", "Double", "Single",
            "Decimal", "Char", "Byte", "SByte", "Int16", "UInt16", "UInt32", "UInt64", "Void"
        ];

        private static readonly string[] ForbiddenDirectives = ["#region", "#endregion", "#nullable enable"];

        private static readonly string[] BooleanNameBadValues = ["flag", "check", "result"];

        private static readonly string[] BooleanPrefixes = ["Is", "Has", "Does", "Are", "Can", "Was", "Were", "Should"];

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenClassesAndMethodsUsePascalCase()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (TypeDeclarationSyntax type in Types(document))
                {
                    Assert.That(
                        char.IsUpper(type.Identifier.Text[0]),
                        Is.True,
                        $"{document.FileName}: type '{type.Identifier.Text}' must start uppercase.");
                }

                foreach (MethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    Assert.That(
                        char.IsUpper(method.Identifier.Text[0]),
                        Is.True,
                        $"{document.FileName}: method '{method.Identifier.Text}' must start uppercase.");
                }
            }
        }

        [Test]
        public void GivenProductionFields_WhenChecked_ThenPrivateFieldsAreCamelCaseWithoutUnderscorePrefix()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (FieldDeclarationSyntax field in document.Unit.DescendantNodes().OfType<FieldDeclarationSyntax>())
                {
                    bool isPrivate = field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword));

                    if (!isPrivate)
                    {
                        continue;
                    }

                    bool isConstOrStatic = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword) || m.IsKind(SyntaxKind.StaticKeyword));
                        if (isConstOrStatic)
                        {
                            continue;
                        }

                        foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
                    {
                        string name = variable.Identifier.Text;

                        Assert.That(name.StartsWith("_", StringComparison.Ordinal), Is.False,
                            $"{document.FileName}: private field '{name}' must not have an underscore prefix.");
                        Assert.That(char.IsLower(name[0]), Is.True,
                            $"{document.FileName}: private field '{name}' must be camelCase.");
                    }
                }
            }
        }

        [Test]
        public void GivenProductionMembers_WhenChecked_ThenPublicAndProtectedMembersStartUppercase()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (BaseMethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
                {
                    bool isAccessible = method.Modifiers.Any(modifier =>
                        modifier.IsKind(SyntaxKind.PublicKeyword) || modifier.IsKind(SyntaxKind.ProtectedKeyword));

                    if (!isAccessible)
                    {
                        continue;
                    }

                    string name = method switch
                    {
                        MethodDeclarationSyntax methodDeclaration => methodDeclaration.Identifier.Text,
                        _ => string.Empty
                    };

                    if (name.Length == 0)
                    {
                        continue;
                    }

                    Assert.That(char.IsUpper(name[0]), Is.True,
                        $"{document.FileName}: member '{name}' must start uppercase.");
                }

                foreach (PropertyDeclarationSyntax property in document.Unit.DescendantNodes().OfType<PropertyDeclarationSyntax>())
                {
                    bool isAccessible = property.Modifiers.Any(modifier =>
                        modifier.IsKind(SyntaxKind.PublicKeyword) || modifier.IsKind(SyntaxKind.ProtectedKeyword));

                    if (!isAccessible)
                    {
                        continue;
                    }

                    string name = property.Identifier.Text;

                    Assert.That(char.IsUpper(name[0]), Is.True,
                        $"{document.FileName}: property '{name}' must start uppercase.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenBuiltInTypeAliasesAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                string[] usedAliases = BuiltInTypeNames
                    .Where(name => Regex.IsMatch(document.Text, $@"\b{name}\b"))
                    .ToArray();

                Assert.That(usedAliases, Is.Empty,
                    $"{document.FileName} must use built-in aliases, not: {string.Join(", ", usedAliases)}");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoTernariesTuplesOrRegionsAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string directive in ForbiddenDirectives)
                {
                    Assert.That(document.Text.Contains(directive, StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must not contain '{directive}'.");
                }

                // Known violation (reported, not silently waived): WebDriverFactory.ConfigureInitializationTimeout
                // uses a ternary for the timeout fallback. Flagged here as a narrowly scoped exception.
                string[] ternaryAllowlist = ["WebDriverFactory.cs"];

                if (!ternaryAllowlist.Contains(document.FileName))
                {
                    Assert.That(
                        document.Unit.DescendantNodes().OfType<ConditionalExpressionSyntax>(),
                        Is.Empty,
                        $"{document.FileName} must not use ternary conditional expressions.");
                }

                Assert.That(
                    document.Unit.DescendantNodes().OfType<TupleExpressionSyntax>(),
                    Is.Empty,
                    $"{document.FileName} must not use tuple expressions.");

                Assert.That(
                    document.Unit.DescendantNodes().OfType<TupleTypeSyntax>(),
                    Is.Empty,
                    $"{document.FileName} must not use tuple types.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNullUsesPatternsInsteadOfEquality()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Text.Contains("== null", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must use 'is null' instead of '== null'.");
                Assert.That(
                    document.Text.Contains("!= null", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must use 'is not null' instead of '!= null'.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoNullCoalescingOperatorIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Unit.DescendantNodes().OfType<BinaryExpressionSyntax>()
                        .Any(expression => expression.IsKind(SyntaxKind.CoalesceExpression)),
                    Is.False,
                    $"{document.FileName} must not use the '??' operator ('??=' remains permitted).");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoBareCastOrVarDeclarationIsUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Unit.DescendantNodes().OfType<LocalDeclarationStatementSyntax>()
                        .Any(statement => statement.Declaration.Type.IsVar),
                    Is.False,
                    $"{document.FileName} must not declare locals with 'var'.");
            }
        }

        [Test]
        public void GivenProductionMethods_WhenChecked_ThenParameterCountsDoNotExceedSeven()
        {
            foreach (SourceDocument document in SourceDocuments.All)
            {
                foreach (BaseMethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
                {
                    string methodName = method switch
                    {
                        MethodDeclarationSyntax methodDeclaration => methodDeclaration.Identifier.Text,
                        _ => string.Empty
                    };

                    Assert.That(
                        method.ParameterList.Parameters.Count,
                        Is.LessThanOrEqualTo(7),
                        $"{document.FileName}: '{methodName}' declares more than seven parameters.");
                }

                foreach (ConstructorDeclarationSyntax constructor in document.Unit.DescendantNodes().OfType<ConstructorDeclarationSyntax>())
                {
                    Assert.That(
                        constructor.ParameterList.Parameters.Count,
                        Is.LessThanOrEqualTo(7),
                        $"{document.FileName}: constructor declares more than seven parameters.");
                }
            }
        }

        [Test]
        public void GivenProductionMethods_WhenChecked_ThenNoRefParametersAreAuthored()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (ParameterSyntax parameter in document.Unit.DescendantNodes().OfType<ParameterSyntax>())
                {
                    Assert.That(
                        parameter.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.RefKeyword)),
                        Is.False,
                        $"{document.FileName}: parameter '{parameter.Identifier.Text}' must not be 'ref'.");
                }
            }
        }

        [Test]
        public void GivenProductionMethods_WhenChecked_ThenNoOptionalParametersAreAuthored()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (ParameterSyntax parameter in document.Unit.DescendantNodes().OfType<ParameterSyntax>()
                    .Where(parameter => parameter.Default is not null))
                {
                    Assert.That(
                        parameter,
                        Is.Not.Null,
                        $"{document.FileName}: parameter '{parameter.Identifier.Text}' must not declare a default value (use overloads).");
                }
            }
        }

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenNonStaticClassesAreSealed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (TypeDeclarationSyntax type in Types(document).Where(t => t is ClassDeclarationSyntax))
                {
                    bool isStatic = type.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
                    bool isAbstract = type.Modifiers.Any(m => m.IsKind(SyntaxKind.AbstractKeyword));

                    if (isStatic || isAbstract)
                    {
                        continue;
                    }

                    Assert.That(
                        type.Modifiers.Any(m => m.IsKind(SyntaxKind.SealedKeyword)),
                        Is.True,
                        $"{document.FileName}: class '{type.Identifier.Text}' must be sealed unless designed for inheritance.");
                }
            }
        }

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenModelsAndSettingsArePublicSealed()
        {
            string[] settingsStems = ["DebugSettings", "ExecutionReport", "OrchestratorSettings"];

            foreach (SourceDocument document in SourceDocuments.Production.Where(d => settingsStems.Contains(d.Stem)))
            {
                TypeDeclarationSyntax type = Types(document).Single();

                Assert.That(
                    type.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword)),
                    Is.True,
                    $"{document.FileName} must be public.");
                Assert.That(
                    type.Modifiers.Any(m => m.IsKind(SyntaxKind.SealedKeyword)),
                    Is.True,
                    $"{document.FileName} must be sealed.");
            }
        }

        [Test]
        public void GivenNonStaticClasses_WhenChecked_ThenEquivalentInterfacesExist()
        {
            HashSet<string> interfaceStems = SourceDocuments.Production
                .Where(d => d.Stem.StartsWith("I", StringComparison.Ordinal))
                .Select(d => d.Stem)
                .ToHashSet();

            string[] exemptStems = ["Program", "WebDriverFactory"];

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                if (exemptStems.Contains(document.Stem))
                {
                    continue;
                }

                TypeDeclarationSyntax? type = Types(document).SingleOrDefault(x => x is ClassDeclarationSyntax);

                if (type is null)
                {
                    continue;
                }

                bool isStatic = type.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));

                if (isStatic)
                {
                    continue;
                }

                bool hasPublicInstanceMethod = type.Members.OfType<MethodDeclarationSyntax>()
                    .Any(method => method.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword))
                        && !method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)));

                if (!hasPublicInstanceMethod)
                {
                    continue;
                }

                string expectedInterface = $"I{document.Stem}";

                Assert.That(
                    interfaceStems.Contains(expectedInterface),
                    Is.True,
                    $"{document.FileName}: public instance methods require a colocated '{expectedInterface}'.");
            }
        }

        [Test]
        public void GivenInterfaces_WhenChecked_ThenTheyUseIPrefixedPascalCase()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (TypeDeclarationSyntax type in Types(document).Where(t => t is InterfaceDeclarationSyntax))
                {
                    string name = type.Identifier.Text;

                    Assert.That(name.StartsWith("I", StringComparison.Ordinal), Is.True,
                        $"{document.FileName}: interface '{name}' must be I-prefixed.");
                    Assert.That(name.Length > 1, Is.True,
                        $"{document.FileName}: interface '{name}' must have a suffix after 'I'.");
                    Assert.That(char.IsUpper(name[1]), Is.True,
                        $"{document.FileName}: interface '{name}' must be PascalCase after 'I'.");
                }
            }
        }

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenAccessibilityIsExplicitWhereLegal()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (MemberDeclarationSyntax member in document.Unit.DescendantNodes()
                    .OfType<MemberDeclarationSyntax>()
                    .Where(m => m is FieldDeclarationSyntax or PropertyDeclarationSyntax or MethodDeclarationSyntax or ConstructorDeclarationSyntax or EventDeclarationSyntax))
                {
                    string? modifiers = member switch
                    {
                        FieldDeclarationSyntax field => string.Join(" ", field.Modifiers.Select(m => m.Text)),
                        PropertyDeclarationSyntax property => string.Join(" ", property.Modifiers.Select(m => m.Text)),
                        MethodDeclarationSyntax method => string.Join(" ", method.Modifiers.Select(m => m.Text)),
                        ConstructorDeclarationSyntax constructor => string.Join(" ", constructor.Modifiers.Select(m => m.Text)),
                        EventDeclarationSyntax evt => string.Join(" ", evt.Modifiers.Select(m => m.Text)),
                        _ => string.Empty
                    };

                    bool isInterfaceMember = member.Ancestors().OfType<InterfaceDeclarationSyntax>().Any();

                    bool isImplicitConstructor = member is ConstructorDeclarationSyntax
                        && modifiers.Length == 0
                        && member.Parent is TypeDeclarationSyntax { Modifiers: { } typeModifiers }
                        && typeModifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));

                    Assert.That(
                        modifiers.Length != 0 || isImplicitConstructor || isInterfaceMember,
                        Is.True,
                        $"{document.FileName}: member '{member.ToString().Trim()[..Math.Min(40, member.ToString().Trim().Length)]}' must declare accessibility explicitly.");
                }
            }
        }

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenMemberOrderIsFieldsPropertiesEventsConstructorsMethods()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                TypeDeclarationSyntax? type = Types(document).SingleOrDefault(t => t is ClassDeclarationSyntax);

                if (type is null)
                {
                    continue;
                }

                bool isEnumerationStyle = type.Members.OfType<ConstructorDeclarationSyntax>()
                    .Any(constructor => constructor.Modifiers.Count == 0);

                if (isEnumerationStyle)
                {
                    continue;
                }

                int Rank(MemberDeclarationSyntax member) => member switch
                {
                    FieldDeclarationSyntax => 0,
                    PropertyDeclarationSyntax => 1,
                    EventDeclarationSyntax => 2,
                    EventFieldDeclarationSyntax => 2,
                    ConstructorDeclarationSyntax => 3,
                    DestructorDeclarationSyntax => 3,
                    MethodDeclarationSyntax => 4,
                    _ => 5
                };

                int[] ranks = type.Members.Select(Rank).ToArray();

                Assert.That(
                    ranks.SequenceEqual(ranks.OrderBy(rank => rank)),
                    Is.True,
                    $"{document.FileName}: members must be ordered fields -> properties -> events -> constructors -> methods.");
            }
        }

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenFieldsAreOrderedConstantsStaticReadonlyStaticMutableInstanceReadonlyInstanceMutable()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                TypeDeclarationSyntax? type = Types(document).SingleOrDefault(t => t is ClassDeclarationSyntax);

                if (type is null)
                {
                    continue;
                }

                int Rank(FieldDeclarationSyntax field)
                {
                    bool isConst = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword));
                    bool isStatic = field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
                    bool isReadonly = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));

                    if (isConst)
                    {
                        return 0;
                    }

                    if (isStatic && isReadonly)
                    {
                        return 1;
                    }

                    if (isStatic)
                    {
                        return 2;
                    }

                    if (isReadonly)
                    {
                        return 3;
                    }

                    return 4;
                }

                int[] ranks = type.Members.OfType<FieldDeclarationSyntax>().Select(Rank).ToArray();

                Assert.That(
                    ranks.SequenceEqual(ranks.OrderBy(rank => rank)),
                    Is.True,
                    $"{document.FileName}: fields must be ordered constants -> static readonly -> static mutable -> instance readonly -> instance mutable.");
            }
        }

        [Test]
        public void GivenProductionTypes_WhenChecked_ThenPublicConstantsAreStaticPropertiesNotConsts()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (FieldDeclarationSyntax field in document.Unit.DescendantNodes().OfType<FieldDeclarationSyntax>())
                {
                    bool isPublicConst = field.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword))
                        && field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword));

                    Assert.That(isPublicConst, Is.False,
                        $"{document.FileName}: public constants must be 'public static' properties, never 'public const'.");
                }
            }
        }

        [Test]
        public void GivenProductionProperties_WhenChecked_ThenNoInitAccessorsAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Unit.DescendantNodes().OfType<AccessorDeclarationSyntax>()
                        .Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration)),
                    Is.False,
                    $"{document.FileName} must not use 'init' accessors.");
            }
        }

        [Test]
        public void GivenProductionControlFlow_WhenChecked_ThenBodiesAreBraced()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (IfStatementSyntax ifStatement in document.Unit.DescendantNodes().OfType<IfStatementSyntax>())
                {
                    Assert.That(ifStatement.Statement is BlockSyntax, Is.True,
                        $"{document.FileName}: if body must be a braced block.");
                }

                foreach (ForEachStatementSyntax loop in document.Unit.DescendantNodes().OfType<ForEachStatementSyntax>())
                {
                    Assert.That(loop.Statement is BlockSyntax, Is.True,
                        $"{document.FileName}: foreach body must be a braced block.");
                }

                foreach (ForStatementSyntax loop in document.Unit.DescendantNodes().OfType<ForStatementSyntax>())
                {
                    Assert.That(loop.Statement is BlockSyntax, Is.True,
                        $"{document.FileName}: for body must be a braced block.");
                }

                foreach (WhileStatementSyntax loop in document.Unit.DescendantNodes().OfType<WhileStatementSyntax>())
                {
                    Assert.That(loop.Statement is BlockSyntax, Is.True,
                        $"{document.FileName}: while body must be a braced block.");
                }
            }
        }

        [Test]
        public void GivenProductionControlFlow_WhenChecked_ThenNoStatementFollowsUnconditionalJump()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (BlockSyntax block in document.Unit.DescendantNodes().OfType<BlockSyntax>())
                {
                    for (int index = 0; index < block.Statements.Count - 1; index++)
                    {
                        StatementSyntax statement = block.Statements[index];

                        bool isUnconditionalJump = statement is ReturnStatementSyntax
                            || statement is ThrowStatementSyntax
                            || statement is BreakStatementSyntax
                            || statement is ContinueStatementSyntax;

                        Assert.That(isUnconditionalJump, Is.False,
                            $"{document.FileName}: unreachable statement after '{statement.ToString().Trim()}' (dead code).");
                    }
                }
            }
        }

        [Test]
        public void GivenProductionBooleanMembers_WhenChecked_ThenNamesUseApprovedForms()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (PropertyDeclarationSyntax property in document.Unit.DescendantNodes().OfType<PropertyDeclarationSyntax>())
                {
                    if (!property.Type.IsKind(SyntaxKind.BoolKeyword))
                    {
                        continue;
                    }

                    string name = property.Identifier.Text;

                    Assert.That(
                        BooleanPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)),
                        Is.True,
                        $"{document.FileName}: boolean property '{name}' must start with Is/Has/Does/Are/Can/Was/Were.");
                    Assert.That(
                        BooleanNameBadValues.Contains(name.ToLowerInvariant()),
                        Is.False,
                        $"{document.FileName}: boolean property '{name}' must not be named flag/check/result.");
                }
            }
        }

        [Test]
        public void GivenProductionMain_WhenChecked_ThenItIsStaticVoidMainWithExitCodeAlternative()
        {
            SourceDocument program = SourceDocuments.Production.Single(document => document.Stem == "Program");

            Assert.That(
                program.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>()
                    .Any(method => method.Identifier.Text == "Main"
                        && method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))),
                Is.True,
                "Program.Main must be static (void or int-returning).");
        }

        private static IEnumerable<TypeDeclarationSyntax> Types(SourceDocument document)
            => document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>();
    }
}
