using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using Moq;

using NuciWeb;
using NuciWeb.Automation;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Processors;

namespace HoneygainPotOpener.UnitTests.Processors
{
    [TestFixture]
    public sealed class HoneygainProcessorBranchTests
    {
        private Mock<IWebProcessor> mockWebProcessor = null!;
        private AccountCredentials credentials = null!;
        private HoneygainProcessor processor = null!;
        private List<string> callOrder = null!;

        [SetUp]
        public void SetUp()
        {
            callOrder = [];
            mockWebProcessor = new Mock<IWebProcessor>();
            credentials = new AccountCredentials("test@example.com", "dummy-password");
            processor = new HoneygainProcessor(mockWebProcessor.Object, credentials);

            mockWebProcessor.Setup(processorMock => processorMock.GoToUrl(It.IsAny<string>()))
                .Callback<string>(url => callOrder.Add(string.Concat("GoToUrl:", url)));
            mockWebProcessor.Setup(processorMock => processorMock.WaitForElementToBeVisible(It.IsAny<string>()))
                .Callback<string>(selector => callOrder.Add(string.Concat("WaitVisible:", selector)));
            mockWebProcessor.Setup(processorMock => processorMock.Click(It.IsAny<string>()))
                .Callback<string>(selector => callOrder.Add(string.Concat("Click:", selector)));
            mockWebProcessor.Setup(processorMock => processorMock.SetText(It.IsAny<string>(), It.IsAny<string>()))
                .Callback<string, string>((selector, text) => callOrder.Add(string.Concat("SetText:", selector, "=", text)));
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(It.IsAny<string>()))
                .Callback<string>(selector => callOrder.Add(string.Concat("IsVisible:", selector)))
                .Returns(true);
        }

        [Test]
        public void GivenCookiesVisible_WhenLogIn_ThenExactCallSequenceIsFollowed()
        {
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]"))).Returns(true);

            processor.LogIn();

            Assert.That(callOrder, Is.EqualTo(new[]
            {
                string.Concat("GoToUrl:", HoneygainProcessor.LogInUrl),
                string.Concat("WaitVisible:", Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]")),
                string.Concat("Click:", Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]")),
                string.Concat("SetText:", Select.ById("email"), "=", credentials.EmailAddress),
                string.Concat("SetText:", Select.ById("password"), "=", credentials.Password),
                string.Concat("Click:", Select.ByXPath("//form/button")),
                string.Concat("WaitVisible:", Select.ById("traffic-legend-container"))
            }));
        }

        [Test]
        public void GivenCookiesHidden_WhenLogIn_ThenCookieButtonIsNotClickedAndExactSequenceIsFollowed()
        {
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]"))).Returns(false);

            processor.LogIn();

            Assert.That(callOrder, Is.EqualTo(new[]
            {
                string.Concat("GoToUrl:", HoneygainProcessor.LogInUrl),
                string.Concat("WaitVisible:", Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]")),
                string.Concat("SetText:", Select.ById("email"), "=", credentials.EmailAddress),
                string.Concat("SetText:", Select.ById("password"), "=", credentials.Password),
                string.Concat("Click:", Select.ByXPath("//form/button")),
                string.Concat("WaitVisible:", Select.ById("traffic-legend-container"))
            }));
            mockWebProcessor.Verify(processorMock => processorMock.Click(Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]")), Times.Never);
        }

        [Test]
        public void GivenLogIn_WhenCalledTwice_ThenFullSequenceRepeats()
        {
            processor.LogIn();
            processor.LogIn();

            Assert.That(callOrder.Count(entry => entry.StartsWith("GoToUrl:", StringComparison.Ordinal)), Is.EqualTo(2));
            mockWebProcessor.Verify(processorMock => processorMock.GoToUrl(HoneygainProcessor.LogInUrl), Times.Exactly(2));
            mockWebProcessor.Verify(processorMock => processorMock.SetText(Select.ById("email"), credentials.EmailAddress), Times.Exactly(2));
        }

        [Test]
        public void GivenGoToUrlThrows_WhenLogIn_ThenExceptionPropagatesAndNothingElseRuns()
        {
            InvalidOperationException failure = new("navigation failed");
            mockWebProcessor.Setup(processorMock => processorMock.GoToUrl(It.IsAny<string>())).Throws(failure);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => processor.LogIn())!;

            Assert.Multiple(() =>
            {
                Assert.That(thrown, Is.SameAs(failure));
                Assert.That(callOrder, Is.Empty);
            });
            mockWebProcessor.Verify(processorMock => processorMock.SetText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
            mockWebProcessor.Verify(processorMock => processorMock.Click(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenCookieWaitThrows_WhenLogIn_ThenExceptionPropagatesAndCredentialsAreNotEntered()
        {
            InvalidOperationException failure = new("cookie wait failed");
            mockWebProcessor.Setup(processorMock => processorMock.WaitForElementToBeVisible(Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]"))).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.LogIn());

            mockWebProcessor.Verify(processorMock => processorMock.SetText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
            mockWebProcessor.Verify(processorMock => processorMock.Click(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenCookieClickThrows_WhenLogIn_ThenExceptionPropagatesAndCredentialsAreNotEntered()
        {
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]"))).Returns(true);
            InvalidOperationException failure = new("cookie click failed");
            mockWebProcessor.Setup(processorMock => processorMock.Click(Select.ByXPath("//img[@alt='cookie consent']/../div/button[2]"))).Throws(failure);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => processor.LogIn())!;

            Assert.That(thrown, Is.SameAs(failure));
            mockWebProcessor.Verify(processorMock => processorMock.SetText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenEmailEntryThrows_WhenLogIn_ThenPasswordAndLogInButtonAreSkipped()
        {
            InvalidOperationException failure = new("email entry failed");
            mockWebProcessor.Setup(processorMock => processorMock.SetText(Select.ById("email"), credentials.EmailAddress)).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.LogIn());

            mockWebProcessor.Verify(processorMock => processorMock.SetText(Select.ById("password"), credentials.Password), Times.Never);
            mockWebProcessor.Verify(processorMock => processorMock.Click(Select.ByXPath("//form/button")), Times.Never);
            mockWebProcessor.Verify(processorMock => processorMock.WaitForElementToBeVisible(Select.ById("traffic-legend-container")), Times.Never);
        }

        [Test]
        public void GivenPasswordEntryThrows_WhenLogIn_ThenLogInButtonIsSkipped()
        {
            InvalidOperationException failure = new("password entry failed");
            mockWebProcessor.Setup(processorMock => processorMock.SetText(Select.ById("password"), credentials.Password)).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.LogIn());

            mockWebProcessor.Verify(processorMock => processorMock.SetText(Select.ById("email"), credentials.EmailAddress), Times.Once);
            mockWebProcessor.Verify(processorMock => processorMock.Click(Select.ByXPath("//form/button")), Times.Never);
        }

        [Test]
        public void GivenLogInButtonClickThrows_WhenLogIn_ThenDashboardWaitIsSkipped()
        {
            InvalidOperationException failure = new("button click failed");
            mockWebProcessor.Setup(processorMock => processorMock.Click(Select.ByXPath("//form/button"))).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.LogIn());

            mockWebProcessor.Verify(processorMock => processorMock.WaitForElementToBeVisible(Select.ById("traffic-legend-container")), Times.Never);
        }

        [Test]
        public void GivenDashboardWaitThrows_WhenLogIn_ThenExceptionPropagates()
        {
            InvalidOperationException failure = new("dashboard wait failed");
            mockWebProcessor.Setup(processorMock => processorMock.WaitForElementToBeVisible(Select.ById("traffic-legend-container"))).Throws(failure);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => processor.LogIn())!;

            Assert.That(thrown.Message, Is.EqualTo("dashboard wait failed"));
        }

        [Test]
        public void GivenClaimRewardVisible_WhenClaimReward_ThenVisibilityCheckThenClick()
        {
            processor.ClaimReward();

            Assert.That(callOrder, Is.EqualTo(new[]
            {
                string.Concat("IsVisible:", Select.ByXPath("//span[text()='Claim reward']/../../../../../button")),
                string.Concat("Click:", Select.ByXPath("//span[text()='Claim reward']/../../../../../button"))
            }));
        }

        [Test]
        public void GivenClaimRewardHidden_WhenClaimReward_ThenThrowsWithExactMessageAndDoesNotClick()
        {
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(Select.ByXPath("//span[text()='Claim reward']/../../../../../button"))).Returns(false);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => processor.ClaimReward())!;

            Assert.Multiple(() =>
            {
                Assert.That(thrown.Message, Is.EqualTo("There is no reward available to be claimed at this time."));
                Assert.That(callOrder.Count, Is.EqualTo(0));
            });
            mockWebProcessor.Verify(processorMock => processorMock.Click(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenClaimVisibilityCheckThrows_WhenClaimReward_ThenExceptionPropagatesWithoutClick()
        {
            InvalidOperationException failure = new("visibility check failed");
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(It.IsAny<string>())).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.ClaimReward());

            mockWebProcessor.Verify(processorMock => processorMock.Click(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenClaimClickThrows_WhenClaimReward_ThenExceptionPropagates()
        {
            InvalidOperationException failure = new("claim click failed");
            mockWebProcessor.Setup(processorMock => processorMock.Click(Select.ByXPath("//span[text()='Claim reward']/../../../../../button"))).Throws(failure);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => processor.ClaimReward())!;

            Assert.That(thrown, Is.SameAs(failure));
        }

        [Test]
        public void GivenOpenPotVisible_WhenOpenPot_ThenWaitCheckClickSequence()
        {
            processor.OpenPot();

            Assert.That(callOrder, Is.EqualTo(new[]
            {
                string.Concat("WaitVisible:", Select.ByXPath("//span[text()='Open Lucky Pot']/../../..")),
                string.Concat("IsVisible:", Select.ByXPath("//span[text()='Open Lucky Pot']/../../..")),
                string.Concat("Click:", Select.ByXPath("//span[text()='Open Lucky Pot']/../../.."))
            }));
        }

        [Test]
        public void GivenOpenPotHiddenAfterWait_WhenOpenPot_ThenThrowsWithExactMessageAndDoesNotClick()
        {
            mockWebProcessor.Setup(processorMock => processorMock.IsElementVisible(Select.ByXPath("//span[text()='Open Lucky Pot']/../../.."))).Returns(false);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => processor.OpenPot())!;

            Assert.Multiple(() =>
            {
                Assert.That(thrown.Message, Is.EqualTo("The Lucky Pot cannot be opened at this time."));
                Assert.That(callOrder, Is.EqualTo(new[]
                {
                    string.Concat("WaitVisible:", Select.ByXPath("//span[text()='Open Lucky Pot']/../../.."))
                }));
            });
            mockWebProcessor.Verify(processorMock => processorMock.Click(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenOpenPotWaitThrows_WhenOpenPot_ThenVisibilityCheckAndClickAreSkipped()
        {
            InvalidOperationException failure = new("pot wait failed");
            mockWebProcessor.Setup(processorMock => processorMock.WaitForElementToBeVisible(Select.ByXPath("//span[text()='Open Lucky Pot']/../../.."))).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.OpenPot());

            mockWebProcessor.Verify(processorMock => processorMock.IsElementVisible(It.IsAny<string>()), Times.Never);
            mockWebProcessor.Verify(processorMock => processorMock.Click(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenOpenPotClickThrows_WhenOpenPot_ThenExceptionPropagates()
        {
            InvalidOperationException failure = new("pot click failed");
            mockWebProcessor.Setup(processorMock => processorMock.Click(Select.ByXPath("//span[text()='Open Lucky Pot']/../../.."))).Throws(failure);

            Assert.Throws<InvalidOperationException>(() => processor.OpenPot());
        }

        [Test]
        public void GivenUrls_WhenAccessedRepeatedly_ThenValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That(HoneygainProcessor.HomePageUrl, Is.EqualTo("https://honeygain.com"));
                Assert.That(HoneygainProcessor.HomePageUrl, Is.EqualTo(HoneygainProcessor.HomePageUrl));
                Assert.That(HoneygainProcessor.DashboardUrl, Is.EqualTo("https://dashboard.honeygain.com"));
                Assert.That(HoneygainProcessor.LogInUrl, Is.EqualTo(string.Concat(HoneygainProcessor.DashboardUrl, "/login")));
                Assert.That(HoneygainProcessor.LogInUrl, Does.Not.Contain("honeygain.com/login/"));
            });
        }

        [TestCase("", "")]
        [TestCase("solaire@example.org", "")]
        [TestCase("", "dummy-password")]
        [TestCase(null, "dummy-password")]
        [TestCase("test@example.com", null)]
        public void GivenBlankCredentials_WhenLogIn_ThenValuesArePassedThroughVerbatim(string? emailAddress, string? password)
        {
            HoneygainProcessor subject = new(mockWebProcessor.Object, new AccountCredentials(emailAddress!, password!));

            subject.LogIn();

            mockWebProcessor.Verify(processorMock => processorMock.SetText(Select.ById("email"), emailAddress), Times.Once);
            mockWebProcessor.Verify(processorMock => processorMock.SetText(Select.ById("password"), password), Times.Once);
        }

        [Test]
        public void GivenNullWebProcessor_WhenLogIn_ThenNullReferenceExceptionIsThrown()
        {
            HoneygainProcessor subject = new(null!, credentials);

            Assert.Throws<NullReferenceException>(() => subject.LogIn());
        }

        [Test]
        public void GivenNullCredentials_WhenLogIn_ThenNullReferenceExceptionIsThrownAfterCookieHandling()
        {
            HoneygainProcessor subject = new(mockWebProcessor.Object, null!);

            Assert.Throws<NullReferenceException>(() => subject.LogIn());
        }

        [Test]
        public void GivenNullCredentials_WhenClaimRewardAndOpenPot_ThenTheyStillWorkWithoutCredentials()
        {
            HoneygainProcessor subject = new(mockWebProcessor.Object, null!);

            Assert.Multiple(() =>
            {
                Assert.That(() => subject.ClaimReward(), Throws.Nothing);
                Assert.That(() => subject.OpenPot(), Throws.Nothing);
            });
        }
    }
}
