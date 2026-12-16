[![Donate](https://img.shields.io/badge/-%E2%99%A5%20Donate-%23ff69b4)](https://hmlendea.go.ro/funding)
[![Latest Release](https://img.shields.io/github/v/release/hmlendea/honeygain-pot-opener)](https://github.com/hmlendea/honeygain-pot-opener/releases/latest)
[![Build Status](https://github.com/hmlendea/honeygain-pot-opener/actions/workflows/dotnet.yml/badge.svg)](https://github.com/hmlendea/honeygain-pot-opener/actions/workflows/dotnet.yml)
[![Security Scan](https://github.com/hmlendea/honeygain-pot-opener/actions/workflows/security.yml/badge.svg)](https://github.com/hmlendea/honeygain-pot-opener/actions/workflows/security.yml)
[![License](https://img.shields.io/github/license/hmlendea/honeygain-pot-opener)](https://github.com/hmlendea/honeygain-pot-opener/blob/master/LICENSE)

# Honeygain Pot Opener

A .NET console application that authenticates with Honeygain, claims an available achievement reward, and attempts to open the daily Lucky Pot automatically.

## 📑 Table of Contents

- [Capabilities](#capabilities)
- [Usage](#usage)
- [Known Limitations](#known-limitations)
- [System Requirements](#system-requirements)
- [Installation](#installation)
  - [Manual Installation](#manual-installation)
- [Configuration](#configuration)
  - [Configuration Files](#configuration-files)
  - [Settings](#settings)
  - [Reload Behaviour](#reload-behaviour)
  - [Secret Management](#secret-management)
- [Compatibility](#compatibility)
- [Integrations](#integrations)
- [Authentication and Authorisation](#authentication-and-authorisation)
- [Privacy and Data](#privacy-and-data)
  - [Data Locations](#data-locations)
- [Development](#development)
  - [Requirements](#requirements)
  - [Setup](#setup)
  - [Build](#build)
  - [Run](#run)
  - [Test](#test)
  - [Continuous Integration](#continuous-integration)
  - [Release](#release)
  - [Dependencies](#dependencies)
- [GitHub Actions](#github-actions)
- [Project Structure](#project-structure)
  - [Projects and Packages](#projects-and-packages)
  - [Directories](#directories)
- [Architecture](#architecture)
- [Deployment](#deployment)
- [Documentation](#documentation)
- [Troubleshooting](#troubleshooting)
- [FAQ](#faq)
- [Contributing](#contributing)
- [Code of Conduct](#code-of-conduct)
- [Security](#security)
- [Support](#support)
- [Project Engagement](#project-engagement)
- [License](#license)

## ✨ Capabilities

- Retrieves the next account to open the pot for from the Honeygain Orchestrator and authenticates with the Honeygain dashboard by using its credentials.
- Reports a successfully opened pot back to the Honeygain Orchestrator.
- Accepts the Honeygain cookie consent prompt when it is displayed.
- Claims an available achievement reward and continues when no reward can be claimed.
- Attempts to open the daily Lucky Pot after authentication.
- Records structured start, authentication, reward, and pot operation events through NuciLog.

## 🚀 Usage

Populate the orchestrator URL and API key settings in `appsettings.json`, then execute one automation pass from the repository root:

```bash
dotnet run --project HoneygainPotOpener/HoneygainPotOpener.csproj
```

The application exits after the reward and Lucky Pot operations have been attempted. It returns exit code `0` when no unexpected operation fails or when the orchestrator reports that no account is left to open a pot for today; an unavailable reward is expected. Login, Lucky Pot, pot timestamp update, configuration, and guarded runtime failures return exit code `1`.

## ⚠️ Known Limitations

- The application performs one automation pass per invocation and does not include a scheduler.
- Lucky Pot availability is determined by Honeygain and the operation cannot proceed when the dashboard does not present the corresponding control.
- Dashboard automation depends on the current Honeygain element identifiers and text, so interface revisions can require selector modifications.

## 🖥️ System Requirements

| Component | Minimum | Recommended |
|-----------|---------|-------------|
| Honeygain | An active account | N/A |
| Browser automation | A locally available Selenium-compatible browser and driver | N/A |
| Operating system | Linux, macOS, or Windows on an architecture with a published release archive | N/A |

## 📦 Installation

[![Obtain it from GitHub](https://raw.githubusercontent.com/hmlendea/readme-assets/master/badges/stores/github.png)](https://github.com/hmlendea/honeygain-pot-opener/releases)

### Manual Installation

1. Download the archive for your operating system and processor architecture from the [latest release](https://github.com/hmlendea/honeygain-pot-opener/releases/latest). Published archives support Linux (`arm`, `arm64`, and `x64`), macOS (`arm64` and `x64`), and Windows (`arm64` and `x64`).
2. Extract the archive to a local directory.
3. Populate the orchestrator URL and API key settings in the extracted `appsettings.json`.
4. Ensure that a compatible browser and WebDriver are available.
5. Execute the application from the extraction directory so that it can access its configuration and relative log path.

## ⚙️ Configuration

The application reads `appsettings.json` from its working directory. Replace the orchestrator placeholders before execution and revise the remaining defaults when required.

### Configuration Files

| File | Scope | Purpose |
|------|-------|---------|
| `appsettings.json` | Application | Configures the Honeygain Orchestrator connection, browser visibility, and logging. |

### Settings

The subsequent settings are recognised:
| Section | Key | Type | Default | Required | Description |
|---------|-----|------|---------|----------|-------------|
| `orchestratorSettings` | `url` | `string` | Placeholder value | Yes | Base URL of the Honeygain Orchestrator service. |
| `orchestratorSettings` | `apiKey` | `string` | Placeholder value | Yes | API key used to authenticate with the Honeygain Orchestrator. |
| `debugSettings` | `crashScreenshotFileName` | `string` | `crash.png` | No | File name for a browser screenshot saved on an unhandled failure; blank disables it. |
| `debugSettings` | `crashPageFileName` | `string` | `crash.html` | No | File name for the browser page source saved on an unhandled failure; blank disables it. |
| `debugSettings` | `isDebugMode` | `boolean` | `false` | No | Displays the automated browser when enabled; otherwise, automation is headless. |
| `nuciLoggerSettings` | `logFilePath` | `string` | `./logfile.log` | No | Destination for file-based logs. |
| `nuciLoggerSettings` | `minimumLevel` | `string` | `Info` | No | Minimum recorded logging level. |
| `nuciLoggerSettings` | `isFileOutputEnabled` | `boolean` | `true` | No | Activates file-based log production. |

### Reload Behaviour

Settings are bound when the application starts. Restart the application after modifying `appsettings.json` so that the subsequent automation pass uses the revised values.

### Secret Management

The orchestrator API key is read directly from `appsettings.json`. Keep populated configuration files local, restrict their file permissions, and never commit genuine API keys.

## 🧩 Compatibility

| Component | Supported Versions | Notes |
|-----------|--------------------|-------|
| .NET | 10.0 | Required when compiling or executing from source. |
| Linux | `arm`, `arm64`, `x64` | Published v1.1.2 release archives are available. |
| macOS | `arm64`, `x64` | Published v1.1.2 release archives are available. |
| Windows | `arm64`, `x64` | Published v1.1.2 release archives are available. |

## 🔌 Integrations

| Integration | Compatibility | Purpose | Required |
|-------------|---------------|---------|----------|
| Honeygain dashboard | Current web interface | Authenticates, claims an available achievement reward, and opens the Lucky Pot. | Yes |
| Honeygain Orchestrator | `GET /Accounts/next-pot`, `PUT /Accounts/{email}/pot-last-opened-at` | Retrieves the next account to open the pot for and records its pot opening timestamp. | Yes |

## 🔐 Authentication and Authorisation

The application authenticates with the Honeygain Orchestrator by using the API key configured in `appsettings.json` to retrieve the next account's e-mail address and password, and then authenticates directly with the Honeygain login form by using those retrieved credentials. It does not define additional local roles or access scopes.

## 🛡️ Privacy and Data

Honeygain Pot Opener retrieves Honeygain credentials from the Honeygain Orchestrator for authentication and records the retrieved e-mail address in operation logs when file output is enabled.

For the detailed description of how the application handles privacy and personal data, see [PRIVACY.md](./PRIVACY.md).

| Data | Purpose | Storage | Retention | Optional |
|------|---------|---------|-----------|----------|
| Honeygain e-mail address and password | Honeygain authentication | Retrieved from the Honeygain Orchestrator at startup; transmitted to the Honeygain login form during execution; retained only in process memory | Process lifetime only | No |
| Orchestrator API key | Honeygain Orchestrator authentication | Local `appsettings.json`; transmitted to the Honeygain Orchestrator during execution | Retained until the user modifies or deletes the configuration file | No |
| Honeygain e-mail address in operation logs | Associates automation events with the retrieved account | Configured NuciLog destinations, including `./logfile.log` by default | No automatic retention policy is defined | File storage can be deactivated |

### Data Locations

| Platform or Scope | Location | Contents |
|-------------------|----------|----------|
| Application working directory | `./appsettings.json` | Orchestrator URL, API key, and runtime configuration. |
| Application working directory | `./logfile.log` | Operational records when file production is enabled. |

## 🛠️ Development

### Requirements

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A Honeygain Orchestrator service with at least one account whose pot has not been opened today
- A Selenium-compatible browser and corresponding WebDriver

### Setup

Clone the repository and restore its dependencies:

```bash
git clone https://github.com/hmlendea/honeygain-pot-opener.git
cd honeygain-pot-opener
dotnet restore
```

Populate the orchestrator URL and API key placeholders in `appsettings.json` before executing the application.

### Build

```bash
dotnet build --no-restore
```

### Run

```bash
dotnet run --project HoneygainPotOpener/HoneygainPotOpener.csproj
```

### Test

```bash
dotnet test --no-build --verbosity normal
```

### Continuous Integration

The [.github/workflows/dotnet.yml](https://github.com/hmlendea/honeygain-pot-opener/blob/master/.github/workflows/dotnet.yml) workflow restores dependencies, compiles the solution, and invokes `dotnet test` with .NET 10.x on Linux, macOS, and Windows for pushes and pull requests to `master`.

### Release

Releases are produced by the [Release workflow](https://github.com/hmlendea/honeygain-pot-opener/blob/master/.github/workflows/github-release.yml), which runs when a release is published on GitHub. The workflow derives the version from the release tag, determines the .NET version from `HoneygainPotOpener/HoneygainPotOpener.csproj`, builds the packaged artefacts through the upstream .NET release helper retrieved from `https://raw.githubusercontent.com/hmlendea/dotnet-release-scripts/refs/heads/master/dotnet/10.0.sh`, and attaches the resulting archives to the GitHub release.

To publish a release, create a tag and publish a GitHub release for it:

```bash
git tag v1.1.3
git push origin v1.1.3
```

**Note:** The release helper is retrieved and executed remotely by the workflow. Please review any external scripts before relying on them in your environment!

### Dependencies

| Package | Version | Scope | Purpose |
|---------|---------|-------|---------|
| `Microsoft.Extensions.Configuration` | `10.0.13` | Runtime | Provides the configuration abstraction. |
| `Microsoft.Extensions.Configuration.Binder` | `10.0.13` | Runtime | Binds configuration sections to settings objects. |
| `Microsoft.Extensions.Configuration.FileExtensions` | `10.0.13` | Runtime | Supplies file-based configuration support. |
| `Microsoft.Extensions.Configuration.Json` | `10.0.13` | Runtime | Reads settings from `appsettings.json`. |
| `Microsoft.Extensions.DependencyInjection` | `10.0.13` | Runtime | Constructs and resolves application services. |
| `NuciLog` | `1.2.1` | Runtime | Integrates NuciLog with application configuration. |
| `NuciLog.Core` | `3.1.0` | Runtime | Provides structured application logging. |
| `NuciWeb` | `4.1.0` | Runtime | Provides web selector utilities. |
| `NuciWeb.Automation` | `1.0.1` | Runtime | Provides browser automation abstractions. |
| `NuciWeb.Automation.Selenium` | `1.0.3` | Runtime | Implements browser automation through Selenium. |

Dependabot is configured in `.github/dependabot.yml`. It opens automated pull requests to update NuGet package references. Dependency changes are validated by the `.NET` workflow.

## ⚙️ GitHub Actions

| Workflow | Purpose | What it does |
|----------|---------|--------------|
| [ .NET ](https://github.com/hmlendea/honeygain-pot-opener/blob/master/.github/workflows/dotnet.yml) | Continuous integration | Restores dependencies, builds the solution, and runs all tests on Linux, macOS, and Windows for pushes and pull requests to `master`. |
| [ Dependabot ](https://github.com/hmlendea/honeygain-pot-opener/blob/master/.github/dependabot.yml) | Automated dependency updates | Opens pull requests to update NuGet package references daily; the `.NET` and `Security` workflows apply to those pull requests. |
| [ GitHub Release ](https://github.com/hmlendea/honeygain-pot-opener/blob/master/.github/workflows/github-release.yml) | Release publication | Builds the per-platform release archives for the published release tag and attaches them to the GitHub release. |
| [ Security ](https://github.com/hmlendea/honeygain-pot-opener/blob/master/.github/workflows/security.yml) | Automated security scanning | Checks dependencies for known vulnerabilities and runs CodeQL static analysis for C# on pushes and pull requests to `master`, and on a weekly schedule. |

## 🗂️ Project Structure

The solution contains the console application and separate unit, integration, and architecture test projects.

### Projects and Packages

| Project | Type | Purpose |
|---------|------|---------|
| `HoneygainPotOpener/` | Console application | Authenticates with Honeygain and performs the reward and Lucky Pot operations. |
| `HoneygainPotOpener.UnitTests/` | Unit tests | Tests configuration, logging, processors, and services. |
| `HoneygainPotOpener.IntegrationTests/` | Integration tests | Tests service-level integration behaviour. |
| `HoneygainPotOpener.ArchitectureTests/` | Architecture tests | Verifies architectural constraints. |

### Directories

| Directory | Purpose |
|-----------|---------|
| `docs/` | Detailed architecture, behaviour, configuration, operations, and testing documentation. |
| `.github/workflows/` | Continuous-integration workflow definitions. |

## 🏗️ Architecture

Honeygain Pot Opener is a dependency-injected, synchronous console pipeline with a composition root, an orchestration service, and a browser-integration adapter.

See the [architecture documentation](./ARCHITECTURE.md) for the system context, principal components, runtime flows, ownership boundaries, dependencies, constraints, and extension points.

## 🚢 Deployment

Honeygain Pot Opener is a self-hosted console application. Operators deploy a published release archive or build the application from source, provide local configuration, and invoke one automation pass from the extraction or working directory.

## 📚 Documentation

The repository contains detailed documentation for architecture, behaviour, configuration, operations, testing, and maintenance.

| Resource | Description |
|----------|-------------|
| [Documentation index](./docs/INDEX.md) | Catalogue of the repository documentation. |
| [Quick start](./docs/quick-start.md) | Getting started guidance. |
| [Configuration](./docs/configuration.md) | Configuration schema and runtime behaviour. |
| [Testing](./docs/testing.md) | Test strategy and organisation. |
| [Build and deployment](./docs/build-and-deployment.md) | Build, release, and deployment details. |

## 🩺 Troubleshooting

| Symptom | Probable Cause | Resolution |
|---------|----------------|------------|
| Browser initialisation fails | No compatible browser and WebDriver can be initialised. | Install a compatible browser and corresponding WebDriver, then ensure they are accessible to the application. |
| No account is processed | The orchestrator responded `404`, meaning that every account already opened its pot today, or the orchestrator settings are invalid. | No action is required for the `404` case; otherwise verify `orchestratorSettings` in `appsettings.json`. |
| Authentication does not reach the dashboard | Retrieved credentials are invalid, or Honeygain revised its login interface. | Verify the account in the Honeygain Orchestrator, enable `debugSettings.isDebugMode`, and inspect the visible browser and logs. |
| No reward is claimed | Honeygain does not present a claimable achievement reward. | No action is required; the application records a warning, omits a success event for that operation, and continues to the Lucky Pot. |
| The Lucky Pot is not opened | The pot is unavailable or Honeygain revised its dashboard interface. | Confirm availability in the dashboard, enable debug mode, and inspect the operation log. |

## ❓ FAQ

See the [Frequently Asked Questions](./docs/faq.md) for responses to frequently raised inquiries.

## 🤝 Contributing

You are welcome to submit any suggestion, feedback, or modification to this project.

When doing so, please:
- Maintain cross-platform compatibility
- Submit focused pull requests that conform to the existing code style
- Maintain your branch synchronised with `master`
- Revise the documentation when functionality changes
- Properly test all modifications, including edge cases and error conditions
- Include tests for additional or modified functionality
- Raise a new [issue](https://github.com/hmlendea/honeygain-pot-opener/issues) for problems or suggestions

See the [contributing guidelines](./CONTRIBUTING.md) for details on how to report issues, suggest enhancements, and submit changes.

## 📜 Code of Conduct

See the [Code of Conduct](./CODE_OF_CONDUCT.md) for the standards of conduct expected in all project spaces.

## 🔒 Security

Honeygain Pot Opener follows the current GitHub Release security policy for private, coordinated vulnerability reporting.

For information on reporting security vulnerabilities, see the [Security Policy](./SECURITY.md).

## 💬 Support

For support, please [open an issue](https://github.com/hmlendea/honeygain-pot-opener/issues).

## 💝 Project Engagement

Discovered a problem or have a suggestion? [Open an issue](https://github.com/hmlendea/honeygain-pot-opener/issues)!

If you find this project useful, consider funding it or starring ⭐️ it on GitHub!

[![Donate](https://raw.githubusercontent.com/hmlendea/readme-assets/master/donate_generic.png)](https://hmlendea.go.ro/funding)

## 📄 License

This project is being distributed under the `GNU General Public License v3.0`.
See [LICENSE](./LICENSE) for additional information.
