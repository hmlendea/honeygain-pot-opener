# Build and Deployment

## Build

### Prerequisites

| Tool | Version | Install |
|------|---------|---------|
| .NET SDK | 10.0 | `dotnet --version` |
| Git | Any | `git --version` |

### Commands

```bash
# Restore dependencies
dotnet restore HoneygainPotOpener.slnx

# Build (Debug)
dotnet build HoneygainPotOpener.slnx -c Debug

# Build (Release)
dotnet build HoneygainPotOpener.slnx -c Release

# Run tests
dotnet test HoneygainPotOpener.slnx -c Release --no-build

# Publish (framework-dependent)
dotnet publish HoneygainPotOpener/HoneygainPotOpener.csproj -c Release -o ./publish

# Publish (self-contained, Linux x64)
dotnet publish HoneygainPotOpener/HoneygainPotOpener.csproj -c Release -r linux-x64 --self-contained -o ./publish/linux-x64

# Publish (self-contained, Windows x64)
dotnet publish HoneygainPotOpener/HoneygainPotOpener.csproj -c Release -r win-x64 --self-contained -o ./publish/win-x64
```

### Build Output

**Framework-dependent:**
```
publish/
├── HoneygainPotOpener.dll
├── HoneygainPotOpener.deps.json
├── HoneygainPotOpener.runtimeconfig.json
├── appsettings.json
└── [NuGet dependencies...]
```

**Self-contained:**
```
publish/linux-x64/
├── HoneygainPotOpener          # Native executable
├── HoneygainPotOpener.dll
├── appsettings.json
└── [All .NET runtime + dependencies...]
```

## Configuration for Deployment

### Required Files

| File | Source | Notes |
|------|--------|-------|
| `appsettings.json` | Template in repo | Replace placeholders with real values |
| `HoneygainPotOpener` (or `.exe`) | Build output | Executable |
| `*.dll`, `*.json`, `*.deps.json` | Build output | All files in publish directory |

### appsettings.json Template (Repository)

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

### Deployment appsettings.json (Production)

```json
{
  "orchestratorSettings": {
    "url": "https://orchestrator.example.com",
    "apiKey": "actual-api-key"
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

**File Permissions:**
```bash
chmod 600 appsettings.json
chmod 755 HoneygainPotOpener  # Linux executable
```

## Runtime Requirements

### Linux

```bash
# Ubuntu/Debian
apt-get update && apt-get install -y \
    chromium-browser \
    libgtk-3-0 \
    libnss3 \
    libasound2 \
    libxss1 \
    libgconf-2-4 \
    libx11-xcb1 \
    libxcomposite1 \
    libxcursor1 \
    libxdamage1 \
    libxi6 \
    libxtst6 \
    libnss3 \
    libcups2 \
    libxrandr2 \
    libatk1.0-0 \
    libatk-bridge2.0-0 \
    libpango-1.0-0 \
    libcairo2 \
    libgdk-pixbuf2.0-0

# Verify Chrome
chromium-browser --version
```

### Windows

- Chrome or Edge installed (WebDriverFactory auto-discovers)
- No additional runtime if self-contained

### macOS

```bash
brew install --cask google-chrome
```

## Deployment Models

### 1. Scheduled Task (Cron / systemd Timer / Task Scheduler)

**Linux (systemd):**

```ini
# /etc/systemd/system/honeygain-pot-opener.service
[Unit]
Description=Honeygain Pot Opener
After=network.target

[Service]
Type=oneshot
User=honeygain
WorkingDirectory=/opt/honeygain-pot-opener
ExecStart=/opt/honeygain-pot-opener/HoneygainPotOpener
Environment=DOTNET_ENVIRONMENT=Production

# /etc/systemd/system/honeygain-pot-opener.timer
[Unit]
Description=Run Honeygain Pot Opener daily

[Timer]
OnCalendar=daily
Persistent=true

[Install]
WantedBy=timers.target
```

```bash
systemctl daemon-reload
systemctl enable --now honeygain-pot-opener.timer
```

**Linux (cron):**

```bash
# crontab -e for honeygain user
0 6 * * * /opt/honeygain-pot-opener/HoneygainPotOpener >> /var/log/honeygain-pot-opener.log 2>&1
```

**Windows (Task Scheduler):**
- Trigger: Daily at 6:00 AM
- Action: `C:\opt\honeygain-pot-opener\HoneygainPotOpener.exe`
- Start in: `C:\opt\honeygain-pot-opener\`
- Run whether user logged on or not

### 2. Container (Docker)

**Dockerfile:**

```dockerfile
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY HoneygainPotOpener.slnx .
COPY HoneygainPotOpener/HoneygainPotOpener.csproj HoneygainPotOpener/
RUN dotnet restore HoneygainPotOpener.slnx
COPY . .
RUN dotnet publish HoneygainPotOpener/HoneygainPotOpener.csproj -c Release -r linux-x64 --self-contained -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0
WORKDIR /app
RUN apt-get update && apt-get install -y chromium && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
COPY appsettings.json .
RUN chmod 600 appsettings.json && chmod +x HoneygainPotOpener
ENTRYPOINT ["./HoneygainPotOpener"]
```

**Build & Run:**

```bash
docker build -t honeygain-pot-opener .
docker run --rm -v $(pwd)/appsettings.json:/app/appsettings.json honeygain-pot-opener
```

### 3. Manual Execution

```bash
# Linux/macOS
./HoneygainPotOpener

# Windows
HoneygainPotOpener.exe
```

## CI/CD Pipeline

### GitHub Actions (`.github/workflows/dotnet.yml`)

```yaml
name: .NET

on:
  push:
    branches: [ master ]
  pull_request:
    branches: [ master ]

jobs:
  build:
    name: Build (${{ matrix.name }})
    runs-on: ${{ matrix.os }}
    strategy:
      fail-fast: false
      matrix:
        include:
          - os: ubuntu-latest
            name: Linux
          - os: macos-latest
            name: macOS
          - os: windows-latest
            name: Windows

    steps:
    - uses: actions/checkout@v7

    - name: Determine the .NET version
      id: dotnet
      shell: bash
      run: |
        TARGET_FRAMEWORK="$(sed -n 's|.*<TargetFramework>\(.*\)</TargetFramework>.*|\1|p' HoneygainPotOpener/HoneygainPotOpener.csproj | head -n 1)"

        if [[ -z "${TARGET_FRAMEWORK}" ]]; then
          echo 'ERROR: Could not determine the target framework from HoneygainPotOpener/HoneygainPotOpener.csproj.' >&2
          exit 1
        fi

        DOTNET_VERSION="${TARGET_FRAMEWORK#net}"
        echo "version=${DOTNET_VERSION}" >> "$GITHUB_OUTPUT"

    - name: Setup .NET
      uses: actions/setup-dotnet@v5
      with:
        dotnet-version: ${{ steps.dotnet.outputs.version }}.x

    - name: Restore dependencies
      run: dotnet restore

    - name: Build
      run: dotnet build --no-restore

    - name: Test
      run: dotnet test --no-build --verbosity normal
```

The .NET version is derived from `HoneygainPotOpener/HoneygainPotOpener.csproj` (`10.0.x`).

### Release Workflow (`.github/workflows/github-release.yml`)

The workflow runs when a GitHub release is published. It determines the .NET version from `HoneygainPotOpener/HoneygainPotOpener.csproj`, retrieves the matching upstream release helper, creates archives for the supported runtime identifiers, and publishes `HoneygainPotOpener/bin/Release/honeygain-pot-opener_*` to the release with `softprops/action-gh-release@v2`. Review the remotely retrieved helper before relying on its behaviour.

### Security Workflow (`.github/workflows/security.yml`)

The `Security Scan` job runs on pushes and pull requests to `master` and on a weekly schedule. It restores the solution, runs `dotnet list package --vulnerable --include-transitive`, and performs CodeQL static analysis for `csharp` through `github/codeql-action/init@v4` and `github/codeql-action/analyze@v4`. Results are uploaded to the repository [Security](https://github.com/hmlendea/honeygain-pot-opener/security) tab using the `security-events: write` permission, which requires the repository to remain public.

### Dependabot (`.github/dependabot.yml`)

Dependabot watches the NuGet manifests at the repository root and opens pull requests that bump package references. The configuration schedules a daily check, limits the number of concurrently open pull requests, groups development-only test packages into a single `test-dependencies` pull request, and prefixes commit subjects with `deps`. Dependabot is not a GitHub Actions workflow; its configuration lives at the repository root and the existing `.NET` and `Security` workflows validate each generated pull request.

## Verification

### Post-Deployment Checks

```bash
# 1. Verify executable runs
./HoneygainPotOpener --help  # No help, but should not crash immediately

# 2. Verify config loaded
# Check logfile.log for "Operation=StartUp Status=Success"

# 3. Verify Chrome/Chromium accessible
chromium-browser --version

# 4. Verify file permissions
ls -la appsettings.json logfile.log
```

### Health Check (Manual)

```bash
# Run once and check exit code
./HoneygainPotOpener
echo "Exit code: $?"

# Check log
tail -20 logfile.log
```

**Expected Log Pattern:**
```
Operation=StartUp Status=Success
Operation=LogIn Status=Started Username="..."
Operation=LogIn Status=Success Username="..."
Operation=ClaimReward Status=Started Username="..."
Operation=ClaimReward Status=Success Username="..."
Operation=OpenPot Status=Started Username="..."
Operation=OpenPot Status=Success Username="..."
```

A reward that is unavailable records `ClaimReward Status=Failure` instead of success and still exits with code `0`. A `LogIn` or `OpenPot` failure records `Failure` and exits with code `1`.

## Rollback

### Binary Rollback

```bash
# Keep previous version
mv /opt/honeygain-pot-opener /opt/honeygain-pot-opener.v1
mv /opt/honeygain-pot-opener.v2 /opt/honeygain-pot-opener

# Or with Docker
docker tag honeygain-pot-opener:latest honeygain-pot-opener:previous
docker tag honeygain-pot-opener:v1.2.3 honeygain-pot-opener:latest
```

### Config Rollback

```bash
cp appsettings.json.backup appsettings.json
```

## Monitoring

### Log-Based Alerts

| Pattern | Alert | Action |
|---------|-------|--------|
| `Operation=LogIn Status=Failure` | Critical | Check credentials, Honeygain status |
| `Operation=OpenPot Status=Failure` | Warning | Check Honeygain UI changes |
| `Fatal` | Critical | Process crashed — check driver, config |
| No log file update for 48h | Warning | Scheduler not running |

### Metrics (Future)

- Run duration
- Success/failure rates per operation
- Selenium command latencies

## Related Documentation

- [Dependencies](./dependencies.md)
- [Configuration](./configuration.md)
- [Security](./security.md)
- [Testing](./testing.md)
- [Architecture](../architecture.md)