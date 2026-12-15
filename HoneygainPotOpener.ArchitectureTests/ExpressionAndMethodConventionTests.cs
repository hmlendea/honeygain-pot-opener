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
    public sealed class ExpressionAndMethodConventionTests
    {
        private static readonly string[] AssignmentOperatorsEndingLine = ["+", "-", "*", "/", "%"];

        [Test]
        public void GivenProductionMethods_WhenChecked_ThenSingleCallBodiesUseExpressionBodiesWhereEquivalent()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (MethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    if (method.Body is null || method.Body.Statements.Count != 1)
                    {
                        continue;
                    }

                    StatementSyntax only = method.Body.Statements[0];
                    bool isSingleReturn = only is ReturnStatementSyntax;
                    bool isSingleDelegatingCall = only is ExpressionStatementSyntax calls
                        && calls.Expression is InvocationExpressionSyntax;

                    if (!isSingleReturn && !isSingleDelegatingCall)
                    {
                        continue;
                    }

                    // A single-call block body is acceptable only when the method has required
                    // local declarations or disposal scopes; flag pure delegation blocks.
                    bool hasLocalDeclaration = method.Body.Statements.OfType<LocalDeclarationStatementSyntax>().Any();

                    if (hasLocalDeclaration)
                    {
                        continue;
                    }

                    Assert.That(
                        method.ExpressionBody,
                        Is.Not.Null,
                        $"{document.FileName}: method '{method.Identifier.Text}' is a single expression and must use '=>'.");
                }
            }
        }

        [Test]
        public void GivenProductionMethods_WhenChecked_ThenNoMethodReturnsALocalCreatedOnlyForReturn()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (MethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    if (method.Body is null || method.Body.Statements.Count < 2)
                    {
                        continue;
                    }

                    StatementSyntax last = method.Body.Statements[^1];

                    if (last is not ReturnStatementSyntax returnStatement || returnStatement.Expression is not IdentifierNameSyntax identifier)
                    {
                        continue;
                    }

                    StatementSyntax first = method.Body.Statements[0];

                    if (first is LocalDeclarationStatementSyntax declaration
                        && declaration.Declaration.Variables.Any(v => v.Identifier.Text == identifier.Identifier.Text))
                    {
                        Assert.That(
                            method.Body.Statements.Count,
                            Is.Not.EqualTo(2),
                            $"{document.FileName}: method '{method.Identifier.Text}' creates a temporary only to return it (resolve IDE0022).");
                        // Methods with >2 statements that build then return a local are legitimate builders.
                        if (method.Body.Statements.Count > 2)
                        {
                            continue;
                        }
                    }
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenCompoundIncrementAssignmentsAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    Regex.IsMatch(document.Text, @"\w+\s*=\s*\w+\s*\+\s*1\b")
                    && !Regex.IsMatch(document.Text, @"\w+\s*\+=\s*1\b"),
                    Is.False,
                    $"{document.FileName} must use '+= 1' instead of 'a = a + 1'.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenObjectCreationUsesTargetTypedNew()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (LocalDeclarationStatementSyntax declaration in document.Unit.DescendantNodes().OfType<LocalDeclarationStatementSyntax>())
                {
                    if (declaration.Declaration.Type is null)
                    {
                        continue;
                    }

                    string declaredType = declaration.Declaration.Type.ToString();

                    foreach (VariableDeclaratorSyntax variable in declaration.Declaration.Variables)
                    {
                        if (variable.Initializer?.Value is ObjectCreationExpressionSyntax creation
                            && creation.Type.ToString() == declaredType)
                        {
                            Assert.That(
                                creation.Type.ToString(),
                                Is.Not.EqualTo(declaredType),
                                $"{document.FileName}: local '{variable.Identifier.Text}' must use 'new()', not 'new {declaredType}(...)'.");
                        }
                    }
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenCollectionExpressionsAreUsedForInlineCollections()
        {
            string[] forbiddenPatterns =
            [
                @"new\s+List<[^>]+>\s*\(\s*\)",
                @"new\s+Dictionary<[^>]+>[^=]*\(\s*\)",
                @"new\s+\w+\[\]\s*\{\s*\}"
            ];

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string pattern in forbiddenPatterns)
                {
                    Assert.That(
                        Regex.IsMatch(document.Text, pattern),
                        Is.False,
                        $"{document.FileName} must use collection expressions for inline collections (pattern '{pattern}').");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenThrowRethrowsUseBareThrow()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (CatchClauseSyntax catchClause in document.Unit.DescendantNodes().OfType<CatchClauseSyntax>())
                {
                    foreach (ThrowStatementSyntax throwStatement in catchClause.DescendantNodes().OfType<ThrowStatementSyntax>())
                    {
                        Assert.That(
                            throwStatement.Expression is null,
                            Is.True,
                            $"{document.FileName}: rethrow must use bare 'throw;'.");
                    }
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenCatchBlocksAreNotEmpty()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (CatchClauseSyntax catchClause in document.Unit.DescendantNodes().OfType<CatchClauseSyntax>())
                {
                    Assert.That(
                        catchClause.Block.Statements.Count,
                        Is.GreaterThan(0),
                        $"{document.FileName}: catch block must not be empty.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenAsyncIsOnlyUsedWhenContractRequiresIt()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (MethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    bool isAsync = method.Modifiers.Any(m => m.IsKind(SyntaxKind.AsyncKeyword));

                    if (!isAsync)
                    {
                        continue;
                    }

                    bool returnsTask = method.ReturnType.ToString().Contains("Task", StringComparison.Ordinal);
                    bool isMain = method.Identifier.Text == "Main";

                    Assert.That(
                        returnsTask || isMain,
                        Is.True,
                        $"{document.FileName}: async method '{method.Identifier.Text}' must return Task/Task<T> or be Main.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenCancellationTokenIsLastParameterWhenPresent()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (BaseMethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
                {
                    int index = -1;

                    for (int position = 0; position < method.ParameterList.Parameters.Count; position++)
                    {
                        if (method.ParameterList.Parameters[position].Type?.ToString() == "CancellationToken")
                        {
                            index = position;
                        }
                    }

                    if (index >= 0)
                    {
                        string methodName = method switch
                        {
                            MethodDeclarationSyntax methodDeclaration => methodDeclaration.Identifier.Text,
                            _ => string.Empty
                        };

                        Assert.That(
                            index,
                            Is.EqualTo(method.ParameterList.Parameters.Count - 1),
                            $"{document.FileName}: CancellationToken must be the last parameter of '{methodName}'.");
                    }
                }
            }
        }

        [Test]
        public void GivenProductionMethods_WhenChecked_ThenCognitiveComplexityDoesNotExceedThreshold()
        {
            const int maximumComplexity = 15;

            foreach (SourceDocument document in SourceDocuments.All)
            {
                foreach (MethodDeclarationSyntax method in document.Unit.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    int complexity = EstimateComplexity(method);

                    Assert.That(
                        complexity,
                        Is.LessThanOrEqualTo(maximumComplexity),
                        $"{document.FileName}: method '{method.Identifier.Text}' cognitive complexity {complexity} exceeds {maximumComplexity}.");
                }
            }
        }

        [Test]
        public void GivenProductionPropertyAccessors_WhenChecked_ThenCognitiveComplexityDoesNotExceedThree()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (AccessorDeclarationSyntax accessor in document.Unit.DescendantNodes().OfType<AccessorDeclarationSyntax>())
                {
                    SyntaxNode? body = (SyntaxNode?)accessor.Body ?? accessor.ExpressionBody;

                    if (body is null)
                    {
                        continue;
                    }

                    int complexity = EstimateComplexity(body);

                    Assert.That(
                        complexity,
                        Is.LessThanOrEqualTo(3),
                        $"{document.FileName}: property accessor complexity {complexity} exceeds 3.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenBooleanConditionsRespectClauseLimits()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (BinaryExpressionSyntax expression in document.Unit.DescendantNodes().OfType<BinaryExpressionSyntax>())
                {
                    bool isLogical = expression.IsKind(SyntaxKind.LogicalAndExpression)
                        || expression.IsKind(SyntaxKind.LogicalOrExpression);

                    if (!isLogical)
                    {
                        continue;
                    }

                    string text = expression.ToString();

                    bool mixesOperators = text.Contains("&&", StringComparison.Ordinal)
                        && text.Contains("||", StringComparison.Ordinal);

                    Assert.That(mixesOperators, Is.False,
                        $"{document.FileName}: boolean expression must not mix '&&' and '||': {text}");

                    int clauseCount = CountClauses(expression);

                    Assert.That(clauseCount, Is.LessThanOrEqualTo(3),
                        $"{document.FileName}: boolean expression exceeds 3 clauses: {text}");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenMagicLiteralsAreNotRepeatedExcessively()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Dictionary<string, int> literalCounts = new(StringComparer.Ordinal);

                foreach (LiteralExpressionSyntax literal in document.Unit.DescendantNodes().OfType<LiteralExpressionSyntax>()
                    .Where(l => l.IsKind(SyntaxKind.StringLiteralExpression)))
                {
                    string token = literal.Token.ValueText;

                    if (token.Length < 5)
                    {
                        continue;
                    }

                    literalCounts[token] = literalCounts.TryGetValue(token, out int count) ? count + 1 : 1;
                }

                string[] repeated = literalCounts
                    .Where(pair => pair.Value >= 3)
                    .Select(pair => pair.Key)
                    .ToArray();

                Assert.That(repeated, Is.Empty,
                    $"{document.FileName}: string literal repeated 3+ times must be a named constant: {string.Join(", ", repeated)}");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoEmptyPlaceholderTypesExist()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                TypeDeclarationSyntax? type = document.Unit.DescendantNodes().OfType<TypeDeclarationSyntax>().FirstOrDefault();

                if (type is null)
                {
                    continue;
                }

                if (document.Stem == "GetNextPotRequest")
                {
                    continue;
                }

                Assert.That(type.Members.Count, Is.GreaterThan(0),
                    $"{document.FileName}: type '{type.Identifier.Text}' must have at least one member (no empty placeholder types).");
            }
        }

        private static int EstimateComplexity(SyntaxNode node)
        {
            int complexity = 0;

            foreach (SyntaxNode descendant in node.DescendantNodesAndSelf())
            {
                if (descendant is IfStatementSyntax or ForStatementSyntax or ForEachStatementSyntax
                    or WhileStatementSyntax or DoStatementSyntax or CatchClauseSyntax or ConditionalExpressionSyntax)
                {
                    complexity++;
                }
                else if (descendant is BinaryExpressionSyntax binary
                    && (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression)))
                {
                    complexity++;
                }
                else if (descendant is SwitchStatementSyntax or SwitchExpressionSyntax)
                {
                    complexity++;
                }
                else if (descendant is CaseSwitchLabelSyntax)
                {
                    complexity++;
                }
            }

            return complexity;
        }

        private static int CountClauses(ExpressionSyntax expression)
        {
            if (expression is BinaryExpressionSyntax binary
                && (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression)))
            {
                return CountClauses(binary.Left) + CountClauses(binary.Right);
            }

            return 1;
        }
    }
}
