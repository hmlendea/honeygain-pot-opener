# Host and Composition

## Overview

The composition root (`Program.cs`) is the single location where concrete implementations are selected, service lifetimes are defined, and the process lifecycle is managed. It is the only component that references `SeleniumWebProcessor`, `NuciLogger`, and `WebDriverFactory` directly.

## Program.cs Deep Dive

### Responsibilities

1. **Configuration Loading** — Loads `appsettings.json` with optional file and change monitoring
2. **Settings Binding** — Binds `OrchestratorSettings` and `DebugSettings` once at startup
3. **Credential Validation** — Rejects a run with incomplete credentials before creating a browser
4. **WebDriver Initialisation** — Creates `IWebDriver` before DI container construction
5. **Service Registration** — Registers all services with explicit lifetimes
6. **Startup Logging** — Records `Operation.StartUp` via `NuciLogger`
7. **Orchestration Invocation** — Resolves and calls `IBotService.RunAsync()` and reads its `ExecutionReport`
8. **Exit Code Assignment** — Sets the `Main` return value from the report outcome
9. **Error Handling** — Catches exceptions, logs fatal events, and sets a failure exit code
10. **Resource Cleanup** — Calls `webDriver.Quit()` in `finally`

### Code Walkthrough

```csharp
public static async Task<int> Main()
{
    // 1. Load configuration
    IConfiguration configuration = LoadConfiguration();

    // 2. Create and bind settings objects
    OrchestratorSettings orchestratorSettings = LoadOrchestratorSettings(configuration);
    DebugSettings debugSettings = LoadDebugSettings(configuration);
    NuciLoggerSettings loggerSettings = LoadLoggerSettings(configuration);
    ILogger logger = new NuciLogger(loggerSettings);

    // 3. Reject incomplete credentials before starting a browser
    if (!orchestratorSettings.HasValidConfiguration)
    {
        Console.Error.WriteLine(
            "The Honeygain account credentials are missing from the configuration.");

        return FailureExitCode;
    }

    using HttpClient httpClient = HttpClientCreator.Create();

    return await RetrieveCredentialsAndRunAsync(
        configuration,
        orchestratorSettings,
        debugSettings,
        loggerSettings,
        logger,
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
        // 4. Initialise WebDriver BEFORE DI container
        webDriver = await webDriverFactory.CreateAsync(CancellationToken.None).ConfigureAwait(false);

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
    catch (Exception exception)
    {
        Console.Error.WriteLine(
            $"Failed to start or run the bot: {exception.Message}");

        return FailureExitCode;
    }
    finally
    {
        // 5. Always quit driver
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

private static IConfiguration LoadConfiguration() => new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", true, true)  // optional, reloadOnChange
    .Build();
```

### Service Lifetime Decisions

| Service | Lifetime | Rationale |
|---------|----------|-----------|
| `OrchestratorSettings` | Singleton | Bound once, credentials stable for process |
| `DebugSettings` | Singleton | Bound once, headless mode fixed for process |
| `ILogger` → `NuciLogger` | Singleton | Single logger instance, shared context |
| `IWebDriver` | Singleton | One browser session per process |
| `IWebProcessor` → `SeleniumWebProcessor` | Transient | Allows future per-operation isolation; currently retained by singleton processor |
| `IHoneygainProcessor` → `HoneygainProcessor` | Singleton | Maintains consistent state across operations |
| `IBotService` → `BotService` | Singleton | Single orchestration instance |

### Critical Implementation Details

#### WebDriver Initialisation Before DI
```csharp
IWebDriver webDriver = await new WebDriverFactory(debugSettings).CreateAsync(CancellationToken.None);
// ... then ServiceCollection
```
- Fails fast if no browser/driver available
- Driver instance registered as singleton in container
- Manual `Quit()` required in `finally` (not managed by DI)

#### Configuration Binding Once
```csharp
config.Bind(nameof(OrchestratorSettings), orchestratorSettings);
config.Bind(nameof(DebugSettings), debugSettings);
```
- `reloadOnChange: true` in `AddJsonFile` has no effect on already-bound objects
- Settings are immutable for the process lifetime

#### No ServiceProvider Disposal
```csharp
// No: serviceProvider.Dispose();
// Only:
webDriver.Quit();
```
- `IServiceProvider` not disposed — relies on process exit
- Only `IWebDriver` explicitly cleaned up

#### Exit Code Reflects Execution
```csharp
return ResolveExitCode(report);
```
- `0` when `ExecutionReport.IsSuccessful` is `true`
- `1` when an unexpected operation failed or an exception escaped the guard
- `1` when orchestrator settings are incomplete or account retrieval fails, reported before any browser is created; `0` when the orchestrator responds `404` (nothing left to do)

### Configuration Structure

```json
{
  "orchestratorSettings": {
    "url": "[[HONEYGAIN_ORCHESTRATOR_URL]]",
    "apiKey": "[[HONEYGAIN_ORCHESTRATOR_API_KEY]]"
  },
  "debugSettings": {
    "isDebugMode": false
  },
  "nuciLoggerSettings": {
    "logFilePath": "./logfile.log",
    "minimumLevel": "Info",
    "isFileOutputEnabled": true
  }
}
```

### Dependencies

**Direct References:**
- `Microsoft.Extensions.Configuration` / `Configuration.Json` / `Configuration.Binder` / `Configuration.FileExtensions`
- `Microsoft.Extensions.DependencyInjection`
- `NuciLog`, `NuciLog.Core`
- `NuciWeb.Automation`, `NuciWeb.Automation.Selenium`
- `OpenQA.Selenium` (for `IWebDriver`)
- Internal: `Configuration`, `Service`, `Processors`, `Logging`

**No References To:**
- `HoneygainProcessor` concrete type (uses `IHoneygainProcessor`)
- `SeleniumWebProcessor` concrete type (uses `IWebProcessor`)
- `NuciLogger` concrete type (uses `ILogger`)

### Testing

No unit tests for `Program.cs` (static entry point). Integration testing would require:
- Real browser/WebDriver
- Real Honeygain credentials
- Full end-to-end execution

### Modification Guidance

| Change | Location | Considerations |
|--------|----------|----------------|
| Add new service | `Program.cs` registration | Choose correct lifetime; add to constructor of consumers |
| Change WebDriver initialisation | `Program.cs` before DI | Must happen before container; handle failures |
| Add configuration section | `appsettings.json` + new settings class | Bind in `Program.cs`; register as singleton |
| Change logger implementation | `Program.cs` `.AddSingleton<ILogger, NewLogger>()` | Must implement `NuciLog.Core.ILogger` |
| Add command-line args | `Main()` | Parse before config; override config values |
| Change exit code policy | `Program.ResolveExitCode` | Update scheduler documentation with the codes |

### Related Documentation

- [Architecture (Detailed)](./architecture.md#program-composition-root)
- [Repository Structure](./repository-structure.md#honeygainpotopener-main-application)
- [Configuration](./configuration.md)
- [Flows: Startup and Rendering](./flows/startup-and-rendering.md)