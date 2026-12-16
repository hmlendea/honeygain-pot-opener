using System;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HoneygainPotOpener.ArchitectureTests.Support
{
    internal sealed class SourceDocument
    {
        internal SourceDocument(string logicalName, string text)
        {
            LogicalName = logicalName.Replace('\\', '/');
            Text = text;
            FileName = LogicalName[(LogicalName.LastIndexOf('/') + 1)..];
            Stem = FileName.EndsWith(".cs", StringComparison.Ordinal)
                ? FileName[..^3]
                : FileName;

            Tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Latest));
            Unit = (CompilationUnitSyntax)Tree.GetRoot();
        }

        internal string LogicalName { get; }

        internal string FileName { get; }

        internal string Stem { get; }

        internal string Text { get; }

        internal SyntaxTree Tree { get; }

        internal CompilationUnitSyntax Unit { get; }

        internal string[] Lines
            => Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }
}
