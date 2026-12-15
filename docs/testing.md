# Testing

## Test Strategy

### Pyramid

| Layer | Count | Framework | Scope |
|-------|-------|-----------|-------|
| Unit | 44 | NUnit 5 + Moq | Individual classes, mocked dependencies |
| Integration | 11 | NUnit 5 + Moq | JSON binding, dependency injection, and real service/processor pipeline |
| E2E | 0 | — | Not implemented (requires live Honeygain) |

### Principles

- **Given/When/Then** naming convention for test methods
- **AAA** (Arrange/Act/Assert) structure within methods
- **One assertion per test** (mostly)
- **No shared state** between tests
- **Deterministic** — no flaky timing dependencies

## Test Project Structure

```
HoneygainPotOpener.UnitTests/
├── Configuration/
│   ├── OrchestratorSettingsTests.cs
│   └── DebugSettingsTests.cs
├── Logging/
│   ├── MyLogInfoKeyTests.cs
│   └── MyOperationTests.cs
├── Processors/
│   └── HoneygainProcessorTests.cs
└── Service/
    └── BotServiceTests.cs
```

## Integration Tests

The dedicated [integration-test project](../HoneygainPotOpener.IntegrationTests/HoneygainPotOpener.IntegrationTests.csproj) runs the real orchestration service and Honeygain processor together, resolved through dependency injection with JSON-bound credentials. Only the browser and logger boundaries are mocked; no browser installation, live Honeygain account, network access, or credentials are required.

The [pipeline tests](../HoneygainPotOpener.IntegrationTests/Service/BotServiceTests.cs) cover:
- All eight combinations of cookie-consent, reward, and Lucky Pot availability.
- Browser command ordering and credential propagation from configuration to login fields.
- Navigation failure with continued reward and pot processing.
- Reward-click failure with continued pot processing.
- Pot-wait failure without subsequent inspection or click.
- Failure severity and the rule that success is logged only for operations that completed.

Run this suite independently with `dotnet test HoneygainPotOpener.IntegrationTests/HoneygainPotOpener.IntegrationTests.csproj`.

These are component integration tests, not real-WebDriver or live-dashboard tests. They do not verify production startup, browser cleanup, real DOM selector compatibility, or log destination output.

## Unit Tests

### Configuration Tests

**OrchestratorSettingsTests.cs**
- `GivenDefaultConstructor_WhenCreatingInstance_ThenPropertiesAreEmpty`
- Property assignment coverage for `EmailAddress`, `Password`, and combined assignment
- `GivenCredentials_WhenCheckingValidity_ThenItReflectsCredentialCompleteness` — parameterised over valid, blank, and whitespace combinations

**DebugSettingsTests.cs**
- `GivenDefaultConstructor_WhenCreatingInstance_ThenIsDebugModeIsFalse`
- `GivenIsDebugModeTrue_WhenCreatingInstance_ThenIsHeadlessIsFalse`
- `GivenIsDebugModeFalse_WhenCreatingInstance_ThenIsHeadlessIsTrue`

### Logging Tests

**MyLogInfoKeyTests.cs**
- `GivenUsernameKey_WhenAccessing_ThenKeyNameIsUsername`

**MyOperationTests.cs**
- `GivenLogInOperation_WhenAccessing_ThenNameIsLogIn`
- `GivenClaimRewardOperation_WhenAccessing_ThenNameIsClaimReward`
- `GivenOpenPotOperation_WhenAccessing_ThenNameIsOpenPot`

### Processor Tests (HoneygainProcessorTests.cs)

**LogIn**
- `GivenLogIn_WhenCalled_ThenNavigatesToLoginUrl`
- `GivenLogIn_WhenCalled_ThenAcceptsCookies`
- `GivenLogIn_WhenCalled_ThenEntersEmailAndPassword`
- `GivenLogIn_WhenCalled_ThenClicksLoginButton`
- `GivenLogIn_WhenCalled_ThenWaitsForDashboard`

**ClaimReward**
- `GivenClaimReward_WhenButtonVisible_ThenClicksClaimReward`
- `GivenClaimReward_WhenButtonNotVisible_ThenThrowsInvalidOperationException`

**OpenPot**
- `GivenOpenPot_WhenButtonVisible_ThenClicksButton`
- `GivenOpenPot_WhenButtonNotVisibleAfterWait_ThenThrowsInvalidOperationException`

**Selectors Verification**
- All XPath/ID selectors match the `HoneygainProcessor` selector properties

### Service Tests (BotServiceTests.cs)

**Run Sequence**
- `GivenRun_WhenCalled_ThenInvokesLogInThenClaimRewardThenOpenPotInOrder`

**Error Handling**
- `GivenRun_WhenLogInThrows_ThenLogsErrorAndContinues`
- `GivenRun_WhenClaimRewardThrows_ThenLogsWarningAndContinues`
- `GivenRun_WhenOpenPotThrows_ThenLogsErrorAndContinues`
- `GivenRun_WhenLogInAndOpenPotThrow_ThenReportsEveryFailure`

**Logging Verification**
- Each operation logs Started, then exactly one of Success or Failure
- Correct severity: LogIn=Error, ClaimReward=Warn, OpenPot=Error
- Username LogInfo included in all operation logs

**Outcome Verification**
- `GivenRun_WhenAllSucceed_ThenReportsSuccess` — successful report with no failures
- Unexpected failures appear in `ExecutionReport.FailedOperations`; expected reward absence does not

## Test Conventions

### Naming

```csharp
[Test]
public void Given<Precondition>_When<Action>_Then<ExpectedOutcome>()
```

Examples:
- `GivenRun_WhenLogInThrows_ThenLogsErrorAndContinuesToClaimReward`
- `GivenClaimReward_WhenButtonNotVisible_ThenThrowsInvalidOperationException`

### Mocking

```csharp
// Arrange
Mock<IWebProcessor> mockWebProcessor = new();
OrchestratorSettings settings = new()
{
    EmailAddress = "test@example.com",
    Password = "password123"
};
HoneygainProcessor processor = new(mockWebProcessor.Object, settings);

// Act
processor.LogIn();

// Assert
mockWebProcessor.Verify(p => p.GoToUrl(HoneygainProcessor.LogInUrl), Times.Once);
mockWebProcessor.Verify(p => p.SetText(Select.ById("email"), settings.EmailAddress), Times.Once);
```

### Verification Patterns

| Pattern | Usage |
|---------|-------|
| `Verify(..., Times.Once)` | Expected single call |
| `Verify(..., Times.Never)` | Expected no call |
| `VerifyNoOtherCalls()` | Strict interaction verification |
| `SetupSequence` | Ordered return values |

## Running Tests

```bash
# All tests
dotnet test HoneygainPotOpener.slnx -c Release

# Specific project
dotnet test HoneygainPotOpener.UnitTests/HoneygainPotOpener.UnitTests.csproj -c Release

# With coverage
dotnet test HoneygainPotOpener.slnx -c Release --collect:"XPlat Code Coverage"

# Filter by name
dotnet test --filter "FullyQualifiedName~BotServiceTests"

# Filter by class
dotnet test --filter "FullyQualifiedName~HoneygainProcessorTests"
```

## Coverage

### Current Coverage Targets

| Assembly | Target | Actual |
|----------|--------|--------|
| HoneygainPotOpener | 80%+ | Run `dotnet test --collect` to measure |

### Excluded from Coverage

- `Program.cs` (composition root, hard to unit test)
- `MyLogInfoKey.cs`, `MyOperation.cs` (static constants)
- `OrchestratorSettings.cs`, `DebugSettings.cs` (POCOs)

## Test Data

### Standard Test Values

| Value | Use |
|-------|-----|
| `test@example.com` | Email in tests |
| `password123` | Password in tests |
| `https://dashboard.honeygain.com/login` | Login URL |
| `#traffic-legend-container` | Dashboard readiness selector |

### No External Test Data

- No test fixtures files
- No database seeds
- No external API mocks (all mocked via Moq)

## CI Integration

### GitHub Actions

```yaml
- name: Test
  run: dotnet test HoneygainPotOpener.slnx -c Release --no-build --verbosity normal
```

### Test Results

- NUnit XML output consumed by GitHub Actions
- Coverage via `coverlet.collector` → Cobertura XML
- No quality gate enforced (no minimum coverage threshold)

## Gaps & Future Work

| Gap | Priority | Effort |
|-----|----------|--------|
| Integration tests (real WebDriver) | Medium | High |
| E2E tests (test Honeygain account) | Low | High |
| Contract tests for IWebProcessor | Low | Medium |
| Property-based testing for selectors | Low | Medium |
| Mutation testing | Low | Medium |
| Performance benchmarks | Low | Low |

## Related Documentation

- [Components: Application Services](../components/application-services.md)
- [Components: Integration Models](../components/integration-models.md)
- [Error Handling](../error-handling.md)
- [Build and Deployment](../build-and-deployment.md)
- [API Reference](../api-reference/INDEX.md)