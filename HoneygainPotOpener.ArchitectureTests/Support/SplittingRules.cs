using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HoneygainPotOpener.ArchitectureTests.Support
{
    internal static class SplittingRules
    {
        internal const int ConditionalThreshold = 72;

        internal const int ArgumentThreshold = 96;

        private static readonly string[] BooleanOperatorEndings = ["&&", "||"];

        private static readonly string[] ClosingParenthesisLines = [")", ");"];

        internal static string Describe(string fileName, int lineNumber)
            => string.Create(
                CultureInfo.InvariantCulture,
                $"{fileName}:{lineNumber}");

        internal static string[] Lines(SourceDocument document)
            => document.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        internal static IReadOnlyList<string> LinesEndingWithExpressionBodyArrow(SourceDocument document)
            => Lines(document)
                .Select((line, index) => (line, index))
                .Where(item => item.line.TrimEnd().EndsWith("=>", StringComparison.Ordinal))
                .Where(item => !item.line.TrimEnd().EndsWith("=> new()", StringComparison.Ordinal))
                .Select(item => Describe(document.FileName, item.index + 1))
                .ToArray();

        internal static IReadOnlyList<string> OversizedBooleanClauseLines(SourceDocument document)
            => Lines(document)
                .Select((line, index) => (line, index))
                .Where(item => BooleanOperatorEndings.Any(op => item.line.TrimEnd().EndsWith(op, StringComparison.Ordinal)))
                .Where(item => item.line.Trim().Length >= ConditionalThreshold)
                .Select(item => Describe(document.FileName, item.index + 1))
                .ToArray();

        internal static IReadOnlyList<string> IsolatedClosingParenthesisLines(SourceDocument document)
            => Lines(document)
                .Select((line, index) => (line, index))
                .Where(item => ClosingParenthesisLines.Contains(item.line.Trim()))
                .Select(item => Describe(document.FileName, item.index + 1))
                .ToArray();

        internal static IReadOnlyList<string> MisalignedIndentationLines(SourceDocument document)
        {
            List<string> violations = [];
            string[] lines = Lines(document);

            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index];

                if (line.Length == 0 || string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                if (line.Contains('\t'))
                {
                    violations.Add(Describe(document.FileName, index + 1));
                    continue;
                }

                int indentation = line.Length - line.TrimStart().Length;

                if (indentation % 4 != 0)
                {
                    violations.Add(Describe(document.FileName, index + 1));
                }
            }

            return violations;
        }
    }
}
