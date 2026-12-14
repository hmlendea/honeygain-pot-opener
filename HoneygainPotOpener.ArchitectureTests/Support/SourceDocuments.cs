using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace HoneygainPotOpener.ArchitectureTests.Support
{
    internal static class SourceDocuments
    {
        internal static IReadOnlyList<SourceDocument> Production { get; } = Load("ProductionSources/");

        internal static IReadOnlyList<SourceDocument> UnitTestSources { get; } = Load("TestSources/UnitTests/");

        internal static IReadOnlyList<SourceDocument> IntegrationTestSources { get; } = Load("TestSources/IntegrationTests/");

        internal static IReadOnlyList<SourceDocument> TestSources { get; } =
            UnitTestSources.Concat(IntegrationTestSources).ToArray();

        internal static IReadOnlyList<SourceDocument> All { get; } =
            Production.Concat(TestSources).ToArray();

        private static IReadOnlyList<SourceDocument> Load(string prefix)
        {
            Assembly assembly = typeof(SourceDocuments).Assembly;

            string[] names = assembly.GetManifestResourceNames()
                .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            List<SourceDocument> documents = [];

            foreach (string name in names)
            {
                using Stream stream = assembly.GetManifestResourceStream(name)!;
                using StreamReader reader = new(stream);

                documents.Add(new SourceDocument(name, reader.ReadToEnd()));
            }

            return documents;
        }
    }
}
