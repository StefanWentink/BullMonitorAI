---
description: Test conventions for BullMonitor
applyTo: "tst/**/*.cs"
---

# Test Standards

## Framework
- xUnit with `[Fact]` and `[Theory]`
- FluentAssertions for assertions
- NSubstitute for mocking

## Structure
- Test class per production class: `{ClassName}Tests`
- Method naming: `MethodName_Scenario_ExpectedResult`
- Arrange/Act/Assert sections (blank line between)

## Rules
- Every test MUST include at least one assertion (S2699)
- Integration tests use `BacktestDbFixture` for real DB access
- Do not mock `IFactory<DbContext>` — use real factory with test DB
- Backtest scenarios: long-running is acceptable, document expected runtime
