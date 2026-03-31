# BullMonitor.Mine.FinancialModelingPrep

FMP implementation of `IStockPriceProvider`, `IRatingProvider`, and `IStockListProvider`.

Requires an API key — sign up at [financialmodelingprep.com](https://financialmodelingprep.com/developer/docs/).

See [Architecture](../../docs/03-architecture.md) for the named HttpClient and provider base class patterns used in this project.

## Registration

```csharp
builder.Services.AddFinancialModelingPrepProviders(builder.Configuration);

// or inline:
builder.Services.AddFinancialModelingPrepProviders(options => { options.ApiKey = "your-key"; });
```

## Configuration Reference

```json
{
  "FinancialModelingPrep": {
    "BaseUrl": "https://financialmodelingprep.com/api",
    "ApiKey": "",
    "MaxRequestsPerMinute": 250,
    "TimeoutSeconds": 30,
    "EnableRetry": true,
    "MaxRetryAttempts": 3,
    "UserAgent": "BullMonitor/1.0"
  }
}
```

Free tier: 250 requests/minute, 250 API calls/day.
