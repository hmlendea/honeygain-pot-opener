using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;

namespace HoneygainPotOpener.ArchitectureTests.Support
{
    internal static class ProjectFiles
    {
        internal const string MsBuildNamespace = "http://schemas.microsoft.com/developer/msbuild/2003";

        internal static string ProductionProjectText { get; } = Read("ProjectFiles/HoneygainPotOpener.csproj");

        internal static string UnitTestsProjectText { get; } =
            Read("ProjectFiles/HoneygainPotOpener.UnitTests.csproj");

        internal static string IntegrationTestsProjectText { get; } =
            Read("ProjectFiles/HoneygainPotOpener.IntegrationTests.csproj");

        internal static string ArchitectureTestsProjectText { get; } =
            Read("ProjectFiles/HoneygainPotOpener.ArchitectureTests.csproj");

        internal static string SolutionText { get; } = Read("ProjectFiles/HoneygainPotOpener.slnx");

        internal static string AppSettingsText { get; } = Read("ProjectFiles/appsettings.json");

        internal static XDocument ToXml(string content) => XDocument.Parse(content);

        internal static string ElementValue(XDocument document, string elementName)
        {
            XElement? element = document.Descendants()
                .FirstOrDefault(node => node.Name.LocalName == elementName);

            return element?.Value ?? string.Empty;
        }

        internal static string[] PackageReferences(XDocument document)
            => document.Descendants()
                .Where(node => node.Name.LocalName == "PackageReference")
                .Select(node => node.Attribute("Include")?.Value ?? string.Empty)
                .ToArray();

        internal static string[] TargetFrameworks(XDocument document)
            => document.Descendants()
                .Where(node => node.Name.LocalName == "TargetFramework" || node.Name.LocalName == "TargetFrameworks")
                .Select(node => node.Value)
                .ToArray();

        private static string Read(string logicalName)
        {
            Assembly assembly = typeof(ProjectFiles).Assembly;

            using Stream stream = assembly.GetManifestResourceStream(logicalName)
                ?? throw new InvalidOperationException($"The embedded resource '{logicalName}' is unavailable.");

            using StreamReader reader = new(stream);

            return reader.ReadToEnd();
        }
    }
}
