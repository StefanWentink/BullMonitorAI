# BullMonitor.Mine.YahooFinance

Yahoo Finance implementation of `IStockPriceProvider` and `IRatingProvider`. No API key required.

See [Architecture](../../docs/03-architecture.md) for the named HttpClient and provider base class patterns used in this project.

## Registration

```csharp
builder.Services.AddYahooFinanceProviders(builder.Configuration);

// or inline:
builder.Services.AddYahooFinanceProviders(options => { options.MaxRequestsPerMinute = 60; });
```

## Configuration Reference

```json
{
  "YahooFinance": {
    "BaseUrl": "https://query2.finance.yahoo.com",
    "MaxRequestsPerMinute": 60,
    "TimeoutSeconds": 30,
    "EnableRetry": true,
    "MaxRetryAttempts": 3,
    "UserAgent": "BullMonitor/1.0"
  }
}
```

Note: Yahoo Finance is a public API with no formal SLA. Use conservatively (60 req/min) and expect occasional unavailability.
