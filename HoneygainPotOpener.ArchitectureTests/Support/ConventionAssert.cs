using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace HoneygainPotOpener.ArchitectureTests.Support
{
    internal static class ConventionAssert
    {
        internal static void ContainsNone(string[] values, string pattern, string description)
        {
            string[] violations = values
                .Where(value => System.Text.RegularExpressions.Regex.IsMatch(value, pattern))
                .ToArray();

            Assert.That(
                violations,
                Is.Empty,
                $"{description}. Violating lines: {string.Join(" | ", violations)}");
        }

        internal static void SatisfiesAll(
            IEnumerable<(string Location, bool IsSatisfied, string Requirement)> checks,
            string description)
        {
            string[] violations = checks
                .Where(check => !check.IsSatisfied)
                .Select(check => $"{check.Location} {check.Requirement}")
                .ToArray();

            Assert.That(
                violations,
                Is.Empty,
                $"{description}. Violations: {string.Join(" | ", violations)}");
        }

        internal static void IsNotEmpty<T>(IEnumerable<T> values, string description)
        {
            Assert.That(values, Is.Not.Empty, description);
        }
    }
}
