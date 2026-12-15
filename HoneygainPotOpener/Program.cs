using System;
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
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine(
                        $"Failed to start or run the bot: {exception.Message}");

                    Environment.ExitCode = FailureExitCode;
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
            }
            catch (Exception exception)
            {
                logger.Fatal(Operation.Unknown, OperationStatus.Failure, exception);

                Environment.ExitCode = FailureExitCode;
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

        private static IConfiguration LoadConfiguration() => new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", true, true)
            .Build();
    }
}
