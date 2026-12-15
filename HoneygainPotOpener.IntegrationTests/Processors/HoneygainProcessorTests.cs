using System;
using System.Collections.Generic;

using Moq;

using NUnit.Framework;

using NuciWeb;
using NuciWeb.Automation;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Processors;

namespace HoneygainPotOpener.IntegrationTests.Processors
{
    [TestFixture]
    public sealed class HoneygainProcessorTests
    {
        private static string CookieSelector
            => Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]");

        private static string RewardSelector
            => Select.ByXPath("//span[text()='Claim reward']/../../../../../button");

        private static string PotSelector
            => Select.ByXPath("//span[text()='Open Lucky Pot']/../../..");

        private static string EmailSelector => Select.ById("email");

        private static string PasswordSelector => Select.ById("password");

        private static string LogInButtonSelector => Select.ByXPath("//form/button");

        private static string DashboardSelector => Select.ById("traffic-legend-container");

        private Mock<IWebProcessor> webProcessor = null!;
        private List<string> interactions = null!;
        private HoneygainProcessor processor = null!;

        [SetUp]
        public void SetUp()
        {
            webProcessor = new Mock<IWebProcessor>(MockBehavior.Strict);
            interactions = [];
            processor = new HoneygainProcessor(
                webProcessor.Object,
                new AccountCredentials("dummy@example.com", "dummy-password"));
        }

        [Test]
        public void GivenProcessor_WhenCheckingTheUrls_ThenTheExpectedAddressesAreExposed()
        {
            Assert.Multiple(() =>
            {
                Assert.That(HoneygainProcessor.HomePageUrl, Is.EqualTo("https://honeygain.com"));
                Assert.That(HoneygainProcessor.DashboardUrl, Is.EqualTo("https://dashboard.honeygain.com"));
                Assert.That(HoneygainProcessor.LogInUrl, Is.EqualTo("https://dashboard.honeygain.com/login"));
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GivenCookieConsent_WhenLoggingIn_ThenTheConsentIsHandledBeforeTheCredentials(bool hasCookies)
        {
            ConfigureSuccessfulLogIn(hasCookies);

            processor.LogIn();

            Assert.That(interactions, Is.EqualTo(BuildLogInInteractions(hasCookies)));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenAnUnavailableCookieBanner_WhenLoggingIn_ThenTheFailurePropagates()
        {
            InvalidOperationException exception = new("Cookies not reachable.");
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(CookieSelector))
                .Callback(() => interactions.Add("Wait for cookies"))
                .Throws(exception);

            Assert.That(() => processor.LogIn(), Throws.TypeOf<InvalidOperationException>());
            Assert.That(interactions, Is.EqualTo(new[] { "Navigate", "Wait for cookies" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenACookieDismissalFailure_WhenLoggingIn_ThenTheFailurePropagates()
        {
            InvalidOperationException exception = new("Dismissal failed.");
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(CookieSelector))
                .Callback(() => interactions.Add("Wait for cookies"));
            webProcessor.Setup(processor => processor.IsElementVisible(CookieSelector))
                .Callback(() => interactions.Add("Inspect cookies"))
                .Returns(true);
            webProcessor.Setup(processor => processor.Click(CookieSelector))
                .Callback(() => interactions.Add("Accept cookies"))
                .Throws(exception);

            Assert.That(() => processor.LogIn(), Throws.TypeOf<InvalidOperationException>());
            Assert.That(
                interactions,
                Is.EqualTo(new[] { "Navigate", "Wait for cookies", "Inspect cookies", "Accept cookies" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenNavigationToTheLoginPage_WhenLoggingIn_ThenTheRequestIsForwarded()
        {
            ConfigureSuccessfulLogIn(false);

            processor.LogIn();

            Assert.Multiple(() =>
            {
                Assert.That(interactions[0], Is.EqualTo("Navigate"));
                Assert.That(HoneygainProcessor.LogInUrl, Does.EndWith("/login"));
            });
        }

        [Test]
        public void GivenEmptyCredentials_WhenLoggingIn_ThenTheEmptyValuesAreEntered()
        {
            HoneygainProcessor subject = new(
                webProcessor.Object,
                new AccountCredentials(string.Empty, string.Empty));
            ConfigureLogIn(string.Empty, string.Empty);

            subject.LogIn();

            Assert.That(interactions, Is.EqualTo(BuildLogInInteractions(false)));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenARewardIsOffered_WhenClaiming_ThenTheRewardIsClicked()
        {
            ConfigureReward(true);

            processor.ClaimReward();

            Assert.That(interactions, Is.EqualTo(new[] { "Inspect reward", "Claim reward" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenNoRewardIsOffered_WhenClaiming_ThenAnInvalidOperationExceptionIsThrown()
        {
            ConfigureReward(false);

            Assert.That(
                () => processor.ClaimReward(),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(interactions, Is.EqualTo(new[] { "Inspect reward" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenARewardClickFailure_WhenClaiming_ThenTheFailurePropagates()
        {
            InvalidOperationException exception = new("Click blocked.");
            webProcessor.Setup(processor => processor.IsElementVisible(RewardSelector))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(true);
            webProcessor.Setup(processor => processor.Click(RewardSelector))
                .Callback(() => interactions.Add("Claim reward"))
                .Throws(exception);

            Assert.That(() => processor.ClaimReward(), Throws.TypeOf<InvalidOperationException>());
            Assert.That(interactions, Is.EqualTo(new[] { "Inspect reward", "Claim reward" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenAPotIsReady_WhenOpening_ThenThePotIsClicked()
        {
            ConfigurePot(true);

            processor.OpenPot();

            Assert.That(interactions, Is.EqualTo(new[] { "Wait for pot", "Inspect pot", "Open pot" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenNoPotIsReady_WhenOpening_ThenAnInvalidOperationExceptionIsThrown()
        {
            ConfigurePot(false);

            Assert.That(
                () => processor.OpenPot(),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(interactions, Is.EqualTo(new[] { "Wait for pot", "Inspect pot" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenPotClickFailure_WhenOpening_ThenTheFailurePropagates()
        {
            InvalidOperationException exception = new("Pot click failed.");
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(PotSelector))
                .Callback(() => interactions.Add("Wait for pot"));
            webProcessor.Setup(processor => processor.IsElementVisible(PotSelector))
                .Callback(() => interactions.Add("Inspect pot"))
                .Returns(true);
            webProcessor.Setup(processor => processor.Click(PotSelector))
                .Callback(() => interactions.Add("Open pot"))
                .Throws(exception);

            Assert.That(() => processor.OpenPot(), Throws.TypeOf<InvalidOperationException>());
            Assert.That(interactions, Is.EqualTo(new[] { "Wait for pot", "Inspect pot", "Open pot" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenAPotThatNeverAppears_WhenOpening_ThenTheFailurePropagatesBeforeClicking()
        {
            InvalidOperationException exception = new("Pot never appeared.");
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(PotSelector))
                .Callback(() => interactions.Add("Wait for pot"))
                .Throws(exception);

            Assert.That(() => processor.OpenPot(), Throws.TypeOf<InvalidOperationException>());
            Assert.That(interactions, Is.EqualTo(new[] { "Wait for pot" }));
            webProcessor.VerifyAll();
        }

        [Test]
        public void GivenFullDashboard_WhenRunningAllSteps_ThenEveryStepIsExecutedInOrder()
        {
            ConfigureFullRun(true, true, true);

            processor.LogIn();
            processor.ClaimReward();
            processor.OpenPot();

            List<string> expected = BuildLogInInteractions(true);
            expected.AddRange(["Inspect reward", "Claim reward", "Wait for pot", "Inspect pot", "Open pot"]);
            Assert.That(interactions, Is.EqualTo(expected));
            webProcessor.VerifyAll();
        }

        private void ConfigureSuccessfulLogIn(bool hasCookies)
        {
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(CookieSelector))
                .Callback(() => interactions.Add("Wait for cookies"));
            webProcessor.Setup(processor => processor.IsElementVisible(CookieSelector))
                .Callback(() => interactions.Add("Inspect cookies"))
                .Returns(hasCookies);

            if (hasCookies)
            {
                webProcessor.Setup(processor => processor.Click(CookieSelector))
                    .Callback(() => interactions.Add("Accept cookies"));
            }

            webProcessor.Setup(processor => processor.SetText(EmailSelector, "dummy@example.com"))
                .Callback(() => interactions.Add("Enter email"));
            webProcessor.Setup(processor => processor.SetText(PasswordSelector, "dummy-password"))
                .Callback(() => interactions.Add("Enter password"));
            webProcessor.Setup(processor => processor.Click(LogInButtonSelector))
                .Callback(() => interactions.Add("Submit login"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(DashboardSelector))
                .Callback(() => interactions.Add("Wait for dashboard"));
        }

        private void ConfigureLogIn(string emailAddress, string password)
        {
            webProcessor.Setup(processor => processor.GoToUrl(HoneygainProcessor.LogInUrl))
                .Callback(() => interactions.Add("Navigate"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(CookieSelector))
                .Callback(() => interactions.Add("Wait for cookies"));
            webProcessor.Setup(processor => processor.IsElementVisible(CookieSelector))
                .Callback(() => interactions.Add("Inspect cookies"))
                .Returns(false);
            webProcessor.Setup(processor => processor.SetText(EmailSelector, emailAddress))
                .Callback(() => interactions.Add("Enter email"));
            webProcessor.Setup(processor => processor.SetText(PasswordSelector, password))
                .Callback(() => interactions.Add("Enter password"));
            webProcessor.Setup(processor => processor.Click(LogInButtonSelector))
                .Callback(() => interactions.Add("Submit login"));
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(DashboardSelector))
                .Callback(() => interactions.Add("Wait for dashboard"));
        }

        private void ConfigureReward(bool isVisible)
        {
            webProcessor.Setup(processor => processor.IsElementVisible(RewardSelector))
                .Callback(() => interactions.Add("Inspect reward"))
                .Returns(isVisible);

            if (isVisible)
            {
                webProcessor.Setup(processor => processor.Click(RewardSelector))
                    .Callback(() => interactions.Add("Claim reward"));
            }
        }

        private void ConfigurePot(bool isVisible)
        {
            webProcessor.Setup(processor => processor.WaitForElementToBeVisible(PotSelector))
                .Callback(() => interactions.Add("Wait for pot"));
            webProcessor.Setup(processor => processor.IsElementVisible(PotSelector))
                .Callback(() => interactions.Add("Inspect pot"))
                .Returns(isVisible);

            if (isVisible)
            {
                webProcessor.Setup(processor => processor.Click(PotSelector))
                    .Callback(() => interactions.Add("Open pot"));
            }
        }

        private void ConfigureFullRun(bool hasCookies, bool hasReward, bool hasPot)
        {
            ConfigureSuccessfulLogIn(hasCookies);
            ConfigureReward(hasReward);
            ConfigurePot(hasPot);
        }

        private static List<string> BuildLogInInteractions(bool hasCookies)
        {
            List<string> expected = ["Navigate", "Wait for cookies", "Inspect cookies"];

            if (hasCookies)
            {
                expected.Add("Accept cookies");
            }

            expected.AddRange(["Enter email", "Enter password", "Submit login", "Wait for dashboard"]);

            return expected;
        }
    }
}
