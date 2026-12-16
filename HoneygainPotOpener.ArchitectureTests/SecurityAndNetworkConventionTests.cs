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
    public sealed class SecurityAndNetworkConventionTests
    {
        private static readonly string[] SecretVariableFragments =
            ["apiKey", "secret", "token", "password", "passwd", "pwd", "passphrase"];

        private static readonly string[] ForbiddenHashAlgorithms =
            ["MD5", "SHA1", "MD5CryptoServiceProvider", "SHA1CryptoServiceProvider", "DESCryptoServiceProvider", "TripleDES"];

        private static readonly string[] ForbiddenTlsProtocols =
            ["SslProtocols.Ssl2", "SslProtocols.Ssl3", "SslProtocols.Tls", "SslProtocols.Tls11"];

        private static readonly string[] ForbiddenDeserializers =
            ["BinaryFormatter", "NetDataContractSerializer", "SoapFormatter", "LosFormatter", "ObjectStateFormatter"];

        private static readonly string[] HttpClientCreationFragments =
            ["new HttpClient(", "HttpClientFactory", "new HttpClientHandler"];

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoHardcodedSecretsExist()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (VariableDeclaratorSyntax variable in document.Unit.DescendantNodes().OfType<VariableDeclaratorSyntax>())
                {
                    string name = variable.Identifier.Text;

                    bool isSecretNamed = SecretVariableFragments.Any(fragment =>
                        name.Contains(fragment, StringComparison.OrdinalIgnoreCase));

                    if (!isSecretNamed)
                    {
                        continue;
                    }

                    string initializer = variable.Initializer?.Value.ToString() ?? string.Empty;

                    bool isStringLiteral = initializer.StartsWith("\"", StringComparison.Ordinal);

                    Assert.That(isStringLiteral, Is.False,
                        $"{document.FileName}: secret-named variable '{name}' must not be assigned a string literal.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoWeakHashAlgorithmsAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string algorithm in ForbiddenHashAlgorithms)
                {
                    Assert.That(document.Text.Contains(algorithm, StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must not use weak hash/cipher '{algorithm}'.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoInsecureTlsProtocolsAreEnabled()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string protocol in ForbiddenTlsProtocols)
                {
                    Assert.That(document.Text.Contains(protocol, StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must not enable '{protocol}'.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoCertificateValidationIsBypassed()
        {
            string[] forbiddenFragments =
            [
                "DangerousAcceptAnyServerCertificateValidator",
                "ServerCertificateCustomValidationCallback",
                "return true; // certificate"
            ];

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string fragment in forbiddenFragments)
                {
                    Assert.That(document.Text.Contains(fragment, StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must not bypass TLS certificate validation ('{fragment}').");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoInsecureDeserializersAreUsed()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string deserializer in ForbiddenDeserializers)
                {
                    Assert.That(document.Text.Contains(deserializer, StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must not use insecure deserialiser '{deserializer}'.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoInsecureRandomIsUsedForSecrets()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string line in document.Lines.Where(l => l.Contains("new Random(", StringComparison.Ordinal)))
                {
                    string lower = line.ToLowerInvariant();

                    bool isSecurityContext = lower.Contains("token") || lower.Contains("secret")
                        || lower.Contains("password") || lower.Contains("key");

                    Assert.That(isSecurityContext, Is.False,
                        $"{document.FileName}: System.Random must not generate security-sensitive values: {line.Trim()}");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoUnsafeCodeBlocksExist()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Unit.DescendantNodes().OfType<UnsafeStatementSyntax>(),
                    Is.Empty,
                    $"{document.FileName} must not contain unsafe code blocks.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoProcessStartWithUserDataExists()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Text.Contains("Process.Start", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must not start OS processes (fixed commands only).");
                Assert.That(
                    document.Text.Contains("ProcessStartInfo", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must not compose process start information.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoSqlStringCompositionExists()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                string lower = document.Text.ToLowerInvariant();

                bool mentionsSql = lower.Contains("select ") || lower.Contains("insert into") || lower.Contains("delete from");

                Assert.That(mentionsSql, Is.False,
                    $"{document.FileName} must not compose SQL queries from strings.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoDynamicCodeExecutionExists()
        {
            string[] forbiddenFragments =
            [
                "CSharpCodeProvider", "CSharpScript", "Assembly.Load", "Activator.CreateInstance"
            ];

            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string fragment in forbiddenFragments)
                {
                    Assert.That(document.Text.Contains(fragment, StringComparison.Ordinal), Is.False,
                        $"{document.FileName} must not compile/execute code from '{fragment}'.");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenClearTextProtocolsAreNotUsedExceptLocalhost()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string line in document.Lines.Where(l => l.Contains("\"http://", StringComparison.Ordinal)))
                {
                    Assert.That(
                        line.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                        || line.Contains("127.0.0.1", StringComparison.Ordinal),
                        Is.True,
                        $"{document.FileName}: clear-text http is permitted only for loopback: {line.Trim()}");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenHttpClientIsNotConstructedDirectly()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                foreach (string fragment in HttpClientCreationFragments)
                {
                    Assert.That(
                        document.Text.Contains(fragment, StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName}: HTTP must go through NuciWeb.HTTP (forbidden '{fragment}').");
                }
            }
        }

        [Test]
        public void GivenProductionProject_WhenChecked_ThenNuciWebHttpIsReferencedForNetworking()
        {
            Assert.That(
                ProjectFiles.ProductionProjectText.Contains("NuciWeb", StringComparison.Ordinal),
                Is.True,
                "Networking must use NuciWeb.HTTP from the hmlendea NuGet packages.");
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenUserAgentCanvasUsesUserAgentFetcher()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                bool referencesFetcher = document.Text.Contains("UserAgentFetcher", StringComparison.Ordinal);
                bool referencesFetcherContract = document.Text.Contains("IUserAgentFetcher", StringComparison.Ordinal);

                foreach (string line in document.Lines.Where(l => l.Contains("user-agent", StringComparison.OrdinalIgnoreCase)))
                {
                    Assert.That(
                        referencesFetcher || referencesFetcherContract,
                        Is.True,
                        $"{document.FileName}: user-agent values must come from UserAgentFetcher: {line.Trim()}");
                    Assert.That(
                        line.Contains("Mozilla/5.0", StringComparison.Ordinal),
                        Is.False,
                        $"{document.FileName}: user-agent values must not be hardcoded: {line.Trim()}");
                }
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoHardcodedIpAddressesExist()
        {
            string[] ipPatternLines = DocumentLinesWithIpv4(SourceDocuments.Production);

            foreach (string line in ipPatternLines)
            {
                Assert.That(
                    line.Contains("127.", StringComparison.Ordinal)
                    || line.Contains("192.168.", StringComparison.Ordinal)
                    || line.Contains("0.0.0.0", StringComparison.Ordinal),
                    Is.True,
                    $"Hardcoded IP address must only be a documented exemption: {line.Trim()}");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenNoPathGetTempFileNameExists()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Text.Contains("GetTempFileName(", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must not create temporary files with Path.GetTempFileName().");
            }
        }

        [Test]
        public void GivenProductionSources_WhenChecked_ThenStackTracesAreNotExposedToClients()
        {
            foreach (SourceDocument document in SourceDocuments.Production)
            {
                Assert.That(
                    document.Text.Contains("UseDeveloperExceptionPage", StringComparison.Ordinal),
                    Is.False,
                    $"{document.FileName} must not ship development exception pages.");
            }
        }

        private static string[] DocumentLinesWithIpv4(IEnumerable<SourceDocument> documents)
        {
            List<string> lines = [];

            foreach (SourceDocument document in documents)
            {
                foreach (string line in document.Lines)
                {
                    if (System.Text.RegularExpressions.Regex.IsMatch(line, @"\b\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}\b"))
                    {
                        lines.Add(line);
                    }
                }
            }

            return lines.ToArray();
        }
    }
}
