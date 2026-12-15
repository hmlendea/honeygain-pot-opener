using System;
using System.IO;
using System.Net.Http;
using System.Threading;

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
using HoneygainPotOpener.Processors;
using HoneygainPotOpener.Service;

namespace HoneygainPotOpener
{
    public sealed class Program
    {
        private static int SuccessExitCode => 0;

        private static int FailureExitCode => 1;

        private static void Main()
        {
            IConfiguration config = LoadConfiguration();

            OrchestratorSettings orchestratorSettings = new();
            DebugSettings debugSettings = new();
            config.Bind(nameof(OrchestratorSettings), orchestratorSettings);
            config.Bind(nameof(DebugSettings), debugSettings);

            if (!orchestratorSettings.HasValidConfiguration)
            {
                Console.Error.WriteLine(
                    "The orchestrator URL and API key are missing from the configuration.");

                Environment.ExitCode = FailureExitCode;

                return;
            }

            NuciLoggerSettings loggerSettings = new();
            config.GetSection("nuciLoggerSettings").Bind(loggerSettings);

            HttpClient httpClient = HttpClientCreator.Create();

            try
            {
                IOrchestratorClient orchestratorClient = new OrchestratorClient(
                    orchestratorSettings,
                    httpClient,
                    new NuciLogger(loggerSettings));

                AccountCredentials? credentials = orchestratorClient
                    .GetNextPotAccountAsync(CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();

                if (credentials is null)
                {
                    Console.WriteLine(
                        "All accounts already opened their pot today. Nothing left to do.");

                    Environment.ExitCode = SuccessExitCode;

                    return;
                }

                IWebDriver? webDriver = null;

                try
                {
                    webDriver = new WebDriverFactory(debugSettings).Create();

                    IServiceProvider serviceProvider = BuildServiceProvider(
                        config,
                        orchestratorSettings,
                        debugSettings,
                        credentials,
                        httpClient,
                        loggerSettings,
                        webDriver);

                    RunBot(serviceProvider);
                }
                catch (AggregateException exception)
                {
                    Console.Error.WriteLine(
                        $"Failed to start the web browser driver: {exception.Message}");

                    Environment.ExitCode = FailureExitCode;
                    SaveCrashArtifacts(webDriver, debugSettings, loggerSettings);
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine(
                        $"Failed to start or run the bot: {exception.Message}");

                    Environment.ExitCode = FailureExitCode;
                    SaveCrashArtifacts(webDriver, debugSettings, loggerSettings);
                }
                finally
                {
                    webDriver?.Quit();
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Failed to retrieve the next account from the orchestrator: {exception.Message}");

                Environment.ExitCode = FailureExitCode;
            }
            finally
            {
                httpClient.Dispose();
            }
        }

        private static void RunBot(IServiceProvider serviceProvider)
        {
            ILogger logger = serviceProvider.GetRequiredService<ILogger>();

            logger.Info(Operation.StartUp, "Application started");

            try
            {
                ExecutionReport report = serviceProvider
                    .GetRequiredService<IBotService>()
                    .Run();

                Environment.ExitCode = ResolveExitCode(report);
            }
            catch (AggregateException exception)
            {
                LogFatalExceptions(logger, exception);

                Environment.ExitCode = FailureExitCode;
                SaveCrashArtifactsFromProvider(serviceProvider);
            }
            catch (Exception exception)
            {
                logger.Fatal(Operation.Unknown, OperationStatus.Failure, exception);

                Environment.ExitCode = FailureExitCode;
                SaveCrashArtifactsFromProvider(serviceProvider);
            }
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
                logger.Fatal(Operation.Unknown, OperationStatus.Failure, innerException);
            }
        }

        private static IServiceProvider BuildServiceProvider(
            IConfiguration config,
            OrchestratorSettings orchestratorSettings,
            DebugSettings debugSettings,
            AccountCredentials credentials,
            HttpClient httpClient,
            NuciLoggerSettings loggerSettings,
            IWebDriver webDriver) => new ServiceCollection()
                .AddNuciLoggerSettings(config)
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
                .AddSingleton(TimeProvider.System)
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
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
            }
        }

        private static void SaveCrashScreenshot(
            IWebDriver? webDriver,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings)
        {
            if (webDriver is null ||
                !debugSettings.IsCrashScreenshotEnabled)
            {
                return;
            }

            string filePath = GetDebugFilePath(loggerSettings, debugSettings.CrashScreenshotFileName);

            ((ITakesScreenshot)webDriver)
                .GetScreenshot()
                .SaveAsFile(filePath);
        }

        private static void SaveCrashPage(
            IWebDriver? webDriver,
            DebugSettings debugSettings,
            NuciLoggerSettings loggerSettings)
        {
            if (webDriver is null ||
                !debugSettings.IsCrashPageEnabled)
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
            .AddJsonFile("appsettings.json", true, true)
            .Build();
    }
}
