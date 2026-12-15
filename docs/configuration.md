# Configuration

## Schema

### appsettings.json Structure

```json
{
  "orchestratorSettings": {
    "url": "string",
    "apiKey": "string"
  },
  "debugSettings": {
    "crashScreenshotFileName": "string",
    "crashPageFileName": "string",
    "isDebugMode": "boolean",
    "driverInitializationTimeoutSeconds": "integer"
  },
  "nuciLoggerSettings": {
    "logFilePath": "string",
    "minimumLevel": "string (Debug|Info|Warning|Error|Fatal)",
    "isFileOutputEnabled": "boolean"
  }
}
```

### Section Details

#### orchestratorSettings

| Key | Type | Required | Default | Description |
|-----|------|----------|---------|-------------|
| `url` | string | Yes | `string.Empty` | Base URL of the Honeygain Orchestrator service |
| `apiKey` | string | Yes | `string.Empty` | API key used to authenticate with the Honeygain Orchestrator |

#### debugSettings

| Key | Type | Required | Default | Description |
|-----|------|----------|---------|-------------|
| `crashScreenshotFileName` | string | No | `""` (template: `crash.png`) | Screenshot saved on an unhandled failure next to the log file; blank disables |
| `crashPageFileName` | string | No | `""` (template: `crash.html`) | Page source saved on an unhandled failure next to the log file; blank disables |
| `crashScreenshotFileName` | string | No | `""` (template: `crash.png`) | Screenshot saved on an unhandled failure next to the log file; blank disables |
| `crashPageFileName` | string | No | `""` (template: `crash.html`) | Page source saved on an unhandled failure next to the log file; blank disables |
| `isDebugMode` | boolean | No | `false` | `true` = visible browser, `false` = headless |
| `chromeBinaryPath` | string | No | `""` | Explicit Chromium/Chrome binary; empty = auto-discovered. Set on Raspberry Pi (e.g. `/usr/bin/chromium`) |
| `chromeDriverPath` | string | No | `""` | Explicit `chromedriver` binary; empty = Selenium Manager resolution. Set on Raspberry Pi (e.g. `/usr/lib/chromium/chromedriver`) |
| `firefoxBinaryPath` | string | No | `""` | Explicit Firefox binary (used when `/usr/bin/geckodriver` exists) |
| `driverInitializationTimeoutSeconds` | integer | No | `120` (in template; `0` = factory default 120) | How long to wait for the driver service to become ready |

**Computed (not in config):**
- `IsHeadless` = `!IsDebugMode` (in `DebugSettings` class)
- `IsCrashScreenshotEnabled` = `CrashScreenshotFileName` is not blank
- `IsCrashPageEnabled` = `CrashPageFileName` is not blank
- `IsCrashScreenshotEnabled` = `CrashScreenshotFileName` is not blank
- `IsCrashPageEnabled` = `CrashPageFileName` is not blank

#### nuciLoggerSettings

| Key | Type | Required | Default | Description |
|-----|------|----------|---------|-------------|
| `logFilePath` | string | No | `./logfile.log` | Relative or absolute path |
| `minimumLevel` | string | No | `Info` | `Debug`, `Info`, `Warning`, `Error`, `Fatal` |
| `isFileOutputEnabled` | boolean | No | `true` | Enable file sink |

## Sources

### Current: Single JSON File

**File:** `appsettings.json` in working directory

**Provider:** `Microsoft.Extensions.Configuration.Json`

```csharp
new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
    .Build();
```

- **Optional:** Missing file does not throw
- **Reload on change:** Enabled but ineffective for bound objects

### Not Supported

| Source | Supported |
|--------|-----------|
| Environment variables | No |
| Command-line arguments | No |
| User secrets (development) | No |
| Azure Key Vault | No |
| HashiCorp Vault | No |
| Custom providers | No |

## Precedence

**Single source only** — no precedence chain.

If multiple sources were added, typical precedence (highest first):
1. Command-line arguments
2. Environment variables
3. User secrets
4. `appsettings.{Environment}.json`
5. `appsettings.json`

## Binding

### One-Time Binding at Startup

```csharp
OrchestratorSettings orchestratorSettings = new();
DebugSettings debugSettings = new();

config.Bind(nameof(OrchestratorSettings), orchestratorSettings);
config.Bind(nameof(DebugSettings), debugSettings);
```

- Objects created **before** binding
- Bound **once** during `Program.Main`
- Registered as **singleton instances** in DI
- **No `IOptions<T>` or `IOptionsMonitor<T>`** — direct instances

### Binding Behaviour

| Scenario | Result |
|----------|--------|
| Missing section | Properties remain default (`string.Empty`/`false`) |
| Missing property | Property remains default |
| Type mismatch | Binding error (exception at bind time) |
| Extra properties in JSON | Ignored |
| `reloadOnChange: true` | Fires reload token but no listeners |

## Validation

### Current: Startup Orchestrator Settings Check

- No data annotations on settings classes and no `IValidatableObject` implementation
- `OrchestratorSettings.HasValidConfiguration` reports whether both the URL and API key are non-blank
- `Program.Main` evaluates the check after binding, then retrieves the next account from the orchestrator, and only then creates a browser
- Incomplete orchestrator settings produce a diagnostic message on standard error, exit code 1, and no orchestrator call or browser session
- An orchestrator `404` response means that every account already opened its pot today: the process exits with code 0 and no browser is created
- Other value-specific failures (for example, an invalid API key or retrieved credentials) still surface at the point of use

### Further Validation (Future)

```csharp
// Option 1: IValidatableObject
public sealed class OrchestratorSettings : IValidatableObject
{
    public string Url { get; set; }
    public string ApiKey { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (string.IsNullOrWhiteSpace(Url))
            yield return new ValidationResult("Url is required", [nameof(Url)]);
        if (string.IsNullOrWhiteSpace(ApiKey))
            yield return new ValidationResult("ApiKey is required", [nameof(ApiKey)]);
    }
}
```

## Reload Behaviour

### Current: No Effective Reload

```csharp
// JSON provider configured with reloadOnChange: true
.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
```

**But:**
- `OrchestratorSettings` and `DebugSettings` are bound to **plain objects**
- No `IOptionsMonitor<T>` registration
- No change callbacks registered
- **Changes to file during execution are ignored**

### To Enable Reload (Future)

```csharp
// In Program.cs
services.AddOptions<OrchestratorSettings>()
    .Bind(config.GetSection("orchestratorSettings"))
    .ValidateDataAnnotations();

// In consumer
public class BotService(
    IOptionsMonitor<OrchestratorSettings> settingsMonitor,
    ...)
{
    // settingsMonitor.CurrentValue reflects latest config
    // settingsMonitor.OnChange(...) for callbacks
}
```

## Secret Management

### Current: Plain Text File

```json
{
  "orchestratorSettings": {
    "url": "https://orchestrator.example.com",
    "apiKey": "actual-api-key"
  }
}
```

### Risks

| Risk | Mitigation |
|------|------------|
| Accidental commit | `.gitignore` should exclude `appsettings.json` (but doesn't — uses placeholders) |
| File permissions | Operator must `chmod 600` |
| Log exposure | API key and retrieved password never logged (only email) |
| Memory dump | API key and retrieved credentials in managed heap |

### Operator Responsibilities

1. Use placeholder values in repository: `[[HONEYGAIN_ORCHESTRATOR_URL]]`, `[[HONEYGAIN_ORCHESTRATOR_API_KEY]]`
2. Replace with real values in deployment
3. Restrict file permissions: `chmod 600 appsettings.json`
4. Never commit a real API key

### Future Improvements

| Approach | Packages Required |
|----------|-------------------|
| Environment variables | `Microsoft.Extensions.Configuration.EnvironmentVariables` |
| User secrets (dev) | `Microsoft.Extensions.Configuration.UserSecrets` |
| Azure Key Vault | `Azure.Extensions.AspNetCore.Configuration.Secrets` |
| HashiCorp Vault | `VaultSharp.Extensions.Configuration` |
| Encrypted file | Custom provider or `Microsoft.Extensions.Configuration.KeyPerFile` |

## Example Configurations

### Minimal (Production)

```json
{
  "orchestratorSettings": {
    "url": "https://orchestrator.example.com",
    "apiKey": "secure-api-key"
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

### Debug (Development)

```json
{
  "orchestratorSettings": {
    "url": "https://orchestrator.example.com",
    "apiKey": "secure-api-key"
  },
  "debugSettings": {
    "isDebugMode": true
  },
  "nuciLoggerSettings": {
    "logFilePath": "./logfile.log",
    "minimumLevel": "Debug",
    "isFileOutputEnabled": true
  }
}
```

### No File Logging

```json
{
  "orchestratorSettings": {
    "url": "https://orchestrator.example.com",
    "apiKey": "secure-api-key"
  },
  "debugSettings": {
    "isDebugMode": false
  },
  "nuciLoggerSettings": {
    "isFileOutputEnabled": false
  }
}
```

## Related Documentation

- [Behaviour: Inspect, Edit, Delete](./behaviour/inspect-edit-delete.md)
- [Components: Host and Composition](./components/host-and-composition.md)
- [Flows: Startup and Rendering](./flows/startup-and-rendering.md)
- [Security](./security.md)
- [Privacy](../PRIVACY.md)