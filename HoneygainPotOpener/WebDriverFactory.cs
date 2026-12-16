using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using NuciWeb.HTTP;

using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Firefox;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener
{
    public sealed class WebDriverFactory : IWebDriverFactory
    {
        private const int DefaultBrowserHeight = 1080;

        private const int DefaultBrowserWidth = 1920;

        private const int DefaultDriverInitializationTimeoutSeconds = 120;

        private const int DefaultPageLoadTimeoutSeconds = 90;

        private readonly DebugSettings debugSettings;

        private readonly IUserAgentFetcher userAgentFetcher;

        public WebDriverFactory(DebugSettings debugSettings)
            : this(debugSettings, new UserAgentFetcher())
        {
        }

        public WebDriverFactory(DebugSettings debugSettings, IUserAgentFetcher userAgentFetcher)
        {
            this.debugSettings = debugSettings;
            this.userAgentFetcher = userAgentFetcher;
        }

        public async Task<IWebDriver> CreateAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists("/usr/bin/geckodriver"))
            {
                return CreateFirefoxDriver();
            }

            string userAgent = await userAgentFetcher.GetUserAgent().ConfigureAwait(false);

            return CreateChromeDriver(userAgent);
        }

        private IWebDriver CreateFirefoxDriver()
        {
            FirefoxOptions options = new()
            {
                PageLoadStrategy = PageLoadStrategy.None
            };

            options.SetPreference("privacy.firstparty.isolate", false);
            options.AddArgument($"--width={DefaultBrowserWidth}");
            options.AddArgument($"--height={DefaultBrowserHeight}");

            if (debugSettings.IsHeadless)
            {
                Environment.SetEnvironmentVariable("MOZ_HEADLESS", "1");
                Environment.SetEnvironmentVariable("MOZ_DISABLE_CONTENT_SANDBOX", "1");
                Environment.SetEnvironmentVariable("MOZ_DISABLE_GFX_SANDBOX", "1");

                options.AddArgument("--headless");
                options.SetPreference("permissions.default.image", 2);

                options.SetPreference("media.navigator.enabled", false);
                options.SetPreference("media.navigator.video.enabled", false);
            }

            if (!string.IsNullOrWhiteSpace(debugSettings.FirefoxBinaryPath))
            {
                options.BinaryLocation = debugSettings.FirefoxBinaryPath;
            }

            FirefoxDriverService service = FirefoxDriverService.CreateDefaultService();
            service.SuppressInitialDiagnosticInformation = true;
            service.HideCommandPromptWindow = true;
            service.LogLevel = FirefoxDriverLogLevel.Error;

            ConfigureInitializationTimeout(service);

            FirefoxDriver driver = new(
                service,
                options,
                TimeSpan.FromSeconds(DefaultPageLoadTimeoutSeconds));

            ConfigureDriver(driver);

            return driver;
        }

        private IWebDriver CreateChromeDriver(string userAgent)
        {
            ChromeOptions options = new()
            {
                PageLoadStrategy = PageLoadStrategy.None
            };

            options.AddExcludedArgument("--enable-logging");
            options.AddArgument("--silent");
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-dev-shm-usage");
            options.AddArgument("--disable-gpu");
            options.AddArgument("--disable-software-rasterizer");
            options.AddArgument("--disable-translate");
            options.AddArgument("--disable-infobars");
            options.AddArgument("--disable-logging");
            options.AddArgument("--disable-extensions");
            options.AddArgument("--mute-audio");
            options.AddArgument("--no-first-run");
            options.AddArgument("--no-default-browser-check");
            options.AddArgument($"--window-size={DefaultBrowserWidth},{DefaultBrowserHeight}");
            options.AddArgument($"--user-agent={userAgent}");

            if (debugSettings.IsHeadless)
            {
                options.AddArgument("--headless=new");
                options.AddArgument("--blink-settings=imagesEnabled=false");
                options.AddUserProfilePreference("profile.default_content_setting_values.images", 2);
            }

            if (!string.IsNullOrWhiteSpace(debugSettings.ChromeBinaryPath))
            {
                options.BinaryLocation = debugSettings.ChromeBinaryPath;
            }

            ChromeDriverService service = CreateChromeDriverService();

            ChromeDriver driver = new(
                service,
                options,
                TimeSpan.FromSeconds(DefaultPageLoadTimeoutSeconds));

            ConfigureDriver(driver);

            return driver;
        }

        private ChromeDriverService CreateChromeDriverService()
        {
            ChromeDriverService service = CreateChromeDriverServiceFromConfiguredPath();
            service.SuppressInitialDiagnosticInformation = true;
            service.HideCommandPromptWindow = true;

            ConfigureInitializationTimeout(service);

            return service;
        }

        private ChromeDriverService CreateChromeDriverServiceFromConfiguredPath()
        {
            if (string.IsNullOrWhiteSpace(debugSettings.ChromeDriverPath))
            {
                return ChromeDriverService.CreateDefaultService();
            }

            return ChromeDriverService.CreateDefaultService(
                Path.GetDirectoryName(debugSettings.ChromeDriverPath),
                Path.GetFileName(debugSettings.ChromeDriverPath));
        }

        private void ConfigureInitializationTimeout(DriverService service)
        {
            int timeoutSeconds = debugSettings.DriverInitializationTimeoutSeconds;

            if (timeoutSeconds <= 0)
            {
                timeoutSeconds = DefaultDriverInitializationTimeoutSeconds;
            }

            service.InitializationTimeout = TimeSpan.FromSeconds(timeoutSeconds);
        }

        private static void ConfigureDriver(IWebDriver driver)
        {
            driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(DefaultPageLoadTimeoutSeconds);

            driver.Manage().Window.Position = new Point(0, 0);
            driver.Manage().Window.Size = new Size(DefaultBrowserWidth, DefaultBrowserHeight);
        }
    }
}
