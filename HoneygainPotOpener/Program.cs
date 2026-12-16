using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using NuciLog;
using NuciLog.Configuration;
using NuciLog.Core;

using NuciWeb.Automation;
using NuciWeb.Automation.Selenium;
using NuciWeb.HTTP;

using OpenQA.Selenium;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener
{
    public sealed class Program
    {
        private const string AppSettingsFileName = "appsettings.json";

        private const int FailureExitCode = 1;

        private const string LoggerSettingsSectionName = "nuciLoggerSettings";

        private const int SuccessExitCode = 0;

        public static async Task<int> Main()
        {
            IConfiguration configuration = LoadConfiguration();
            OrchestratorSettings orchestratorSettings = LoadOrchestratorSettings(configuration);

            if (!orchestratorSettings.HasValidConfiguration)
            {
                Console.Error.WriteLine(
                    "The orchestrator URL and API key are missing from the configuration.");

                return FailureExitCode;
            }

            DebugSettings debugSettings = LoadDebugSettings(configuration);
            NuciLoggerSettings loggerSettings = LoadLoggerSettings(configuration);
            ILogger logger = new NuciLogger(loggerSettings);

            using HttpClient httpClient = HttpClientCreator.Create();

            return await RetrieveCredentialsAndRunAsync(
                configuration,
                orchestratorSettings,
                debugSettings,
                loggerSettings,
                logger,
                httpClient).ConfigureAwait(false);
        }

        private static async Task<int> RetrieveCredentialsAndRunAsync(
            IConfiguration configuration,
            OrchestratorSettings orchestratorSettings,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings,
            ILogger logger,
            HttpClient httpClient)
        {
            IOrchestratorClient orchestratorClient = new OrchestratorClient(
                orchestratorSettings,
                httpClient,
                logger);

            AccountCredentials? credentials;

            try
            {
                credentials = await orchestratorClient
                    .GetNextPotAccountAsync(CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Failed to retrieve the next account from the orchestrator: {exception.Message}");

                return FailureExitCode;
            }

            if (credentials is null)
            {
                Console.WriteLine("All accounts already opened their pot today. Nothing left to do.");

                return SuccessExitCode;
            }

            return await ExecuteAsync(
                configuration,
                orchestratorSettings,
                debugSettings,
                loggerSettings,
                credentials,
                httpClient).ConfigureAwait(false);
        }

        private static async Task<int> ExecuteAsync(
            IConfiguration configuration,
            OrchestratorSettings orchestratorSettings,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings,
            AccountCredentials credentials,
            HttpClient httpClient)
        {
            IWebDriverFactory webDriverFactory = new WebDriverFactory(debugSettings);

            IWebDriver? webDriver = null;

            try
            {
                webDriver = await webDriverFactory
                    .CreateAsync(CancellationToken.None)
                    .ConfigureAwait(false);

                IServiceProvider serviceProvider = BuildServiceProvider(
                    configuration,
                    orchestratorSettings,
                    debugSettings,
                    loggerSettings,
                    credentials,
                    httpClient,
                    webDriver);

                return await RunBotAsync(serviceProvider).ConfigureAwait(false);
            }
            catch (AggregateException exception)
            {
                Console.Error.WriteLine(
                    $"Failed to start the web browser driver: {exception.Message}");

                SaveCrashArtifacts(webDriver, debugSettings, loggerSettings);

                return FailureExitCode;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Failed to start or run the bot: {exception.Message}");

                SaveCrashArtifacts(webDriver, debugSettings, loggerSettings);

                return FailureExitCode;
            }
            finally
            {
                webDriver?.Quit();
            }
        }

        private static async Task<int> RunBotAsync(IServiceProvider serviceProvider)
        {
            ILogger logger = serviceProvider.GetRequiredService<ILogger>();

            logger.Info(Operation.StartUp, OperationStatus.Started, "Application started");

            try
            {
                ExecutionReport report = await serviceProvider
                    .GetRequiredService<IBotService>()
                    .RunAsync()
                    .ConfigureAwait(false);

                return ResolveExitCode(report);
            }
            catch (AggregateException exception)
            {
                LogFatalExceptions(logger, exception);
            }
            catch (Exception exception)
            {
                logger.Fatal(Operation.StartUp, OperationStatus.Failure, exception);
            }

            SaveCrashArtifactsFromProvider(serviceProvider);

            return FailureExitCode;
        }

        private static int ResolveExitCode(ExecutionReport report)
        {
            int exitCode = FailureExitCode;

            if (report.IsSuccessful)
            {
                exitCode = SuccessExitCode;
            }

            return exitCode;
        }

        private static void LogFatalExceptions(ILogger logger, AggregateException exception)
        {
            foreach (Exception innerException in exception.InnerExceptions)
            {
                logger.Fatal(Operation.StartUp, OperationStatus.Failure, innerException);
            }
        }

        private static IServiceProvider BuildServiceProvider(
            IConfiguration configuration,
            OrchestratorSettings orchestratorSettings,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings,
            AccountCredentials credentials,
            HttpClient httpClient,
            IWebDriver webDriver) => new ServiceCollection()
                .AddNuciLoggerSettings(configuration)
                .AddSingleton(TimeProvider.System)
                .AddSingleton(orchestratorSettings)
                .AddSingleton(debugSettings)
                .AddSingleton(loggerSettings)
                .AddSingleton(credentials)
                .AddSingleton(httpClient)
                .AddSingleton<ILogger, NuciLogger>()
                .AddSingleton(webDriver)
                .AddTransient<IWebProcessor, SeleniumWebProcessor>()
                .AddSingleton<IHoneygainProcessor, HoneygainProcessor>()
                .AddSingleton<IOrchestratorClient, OrchestratorClient>()
                .AddSingleton<IBotService, BotService>()
                .BuildServiceProvider();

        private static void SaveCrashArtifactsFromProvider(IServiceProvider serviceProvider)
        {
            IWebDriver? webDriver = serviceProvider.GetService<IWebDriver>();
            DebugSettings debugSettings = serviceProvider.GetRequiredService<DebugSettings>();
            NuciLoggerSettings loggerSettings = serviceProvider.GetRequiredService<NuciLoggerSettings>();

            SaveCrashArtifacts(webDriver, debugSettings, loggerSettings);
        }

        private static void SaveCrashArtifacts(
            IWebDriver? webDriver,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings)
        {
            TryRunCrashAction(() => SaveCrashScreenshot(webDriver, debugSettings, loggerSettings));
            TryRunCrashAction(() => SaveCrashPage(webDriver, debugSettings, loggerSettings));
        }

        private static void TryRunCrashAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
            }
        }

        private static void SaveCrashScreenshot(
            IWebDriver? webDriver,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings)
        {
            if (webDriver is null || !debugSettings.IsCrashScreenshotEnabled)
            {
                return;
            }

            string filePath = GetDebugFilePath(loggerSettings, debugSettings.CrashScreenshotFileName);
            ITakesScreenshot screenshotDriver = (ITakesScreenshot)webDriver;

            screenshotDriver.GetScreenshot().SaveAsFile(filePath);
        }

        private static void SaveCrashPage(
            IWebDriver? webDriver,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings)
        {
            if (webDriver is null || !debugSettings.IsCrashPageEnabled)
            {
                return;
            }

            string filePath = GetDebugFilePath(loggerSettings, debugSettings.CrashPageFileName);

            File.WriteAllText(filePath, webDriver.PageSource);
        }

        private static string GetDebugFilePath(NuciLoggerSettings loggerSettings, string fileName)
        {
            string? directory = Path.GetDirectoryName(loggerSettings.LogFilePath);

            if (directory is null)
            {
                directory = string.Empty;
            }

            return Path.Combine(directory, fileName);
        }

        private static IConfiguration LoadConfiguration() => new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(AppSettingsFileName, true, true)
            .Build();

        private static OrchestratorSettings LoadOrchestratorSettings(IConfiguration configuration)
        {
            OrchestratorSettings settings = new();

            configuration.GetSection(OrchestratorSettings.SectionName).Bind(settings);

            return settings;
        }

        private static DebugSettings LoadDebugSettings(IConfiguration configuration)
        {
            DebugSettings settings = new();

            configuration.GetSection(DebugSettings.SectionName).Bind(settings);

            return settings;
        }

        private static NuciLoggerSettings LoadLoggerSettings(IConfiguration configuration)
        {
            NuciLoggerSettings settings = new();

            configuration.GetSection(LoggerSettingsSectionName).Bind(settings);

            return settings;
        }
    }
}
