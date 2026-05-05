---
name: minimal-api-openapi
description: >-
  Minimal API endpoint structure, OpenAPI, Scalar, route design, contracts
---

# Minimal API, OpenAPI & Scalar — BullMonitor Reference

## Endpoint structure rules

- All endpoint **handler methods** are `private static` methods in `internal static` endpoint classes.
- All endpoint **registrations** are in `MapXxx()` extension methods called from `Program.cs`.
- **No inline lambdas** in `Program.cs` or `MapXxx()` method bodies.
- **No business logic** in endpoint methods — dispatch to MediatR or service only.

```csharp
internal static class AnalysisEndpoints
{
    internal static void MapAnalysisEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/analysis")
            .WithTags("Analysis")
            .WithOpenApi();

        group.MapGet("/ranked", GetRankedStocksAsync)
            .WithName("GetRankedStocks")
            .WithSummary("Returns ranked stocks sorted by overall score.")
            .Produces<PagedResult<StockSummaryResponse>>()
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> GetRankedStocksAsync(
        IMediator mediator,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
        => Results.Ok(await mediator.Send(new GetRankedStocksQuery(page, pageSize), cancellationToken));
}
```

---

## OpenAPI annotations

Use `WithOpenApi()`, `WithSummary()`, `WithDescription()`, `Produces<T>()` on every endpoint.

```csharp
group.MapGet("/{stockId:int}", GetStockDetailAsync)
    .WithName("GetStockDetail")
    .WithSummary("Returns full analysis detail for a single stock.")
    .WithDescription("Includes all scoring dimensions, price history anchors, and provider snapshot dates.")
    .Produces<StockDetailResponse>()
    .ProducesProblem(StatusCodes.Status404NotFound);
```

### TypedResults vs Results
```csharp
// ✅ TypedResults — produces correct OpenAPI schema automatically
private static async Task<Results<Ok<StockDetailResponse>, NotFound>> GetStockDetailAsync(
    int stockId, IMediator mediator, CancellationToken ct)
{
    var result = await mediator.Send(new GetStockDetailQuery(stockId), ct);
    return result is null ? TypedResults.NotFound() : TypedResults.Ok(result);
}

// Results<T1, T2> union type documents both response types in Scalar UI
```

---

## Scalar API reference

Configured in `Program.cs`:
```csharp
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.Title = "BullMonitor API";
        options.Theme = ScalarTheme.DeepSpace;
        options.DefaultHttpClient = new(ScalarTarget.CSharp, ScalarClient.HttpClient);
    });
}
```

Access at: `https://localhost:{port}/scalar/v1`

---

## Route design

| Method | Pattern | Use |
|---|---|---|
| GET | `/api/{resource}` | List / paged |
| GET | `/api/{resource}/{id:int}` | Single by integer PK |
| GET | `/api/{resource}/{symbol}` | Single by symbol (read-only only) |
| POST | `/api/{resource}` | Create |
| POST | `/api/{resource}/{id:int}/action` | Action on existing resource |
| PUT / PATCH | `/api/{resource}/{id:int}` | Update |
| DELETE | `/api/{resource}/{id:long}` | Delete |

**Never** use symbol routes for mutations (portfolio transactions, ratings) — symbol ambiguity causes data corruption when two stocks share a ticker. Always use integer IDs for writes.

---

## Request validation

Validate in a MediatR pipeline behaviour, not in endpoint methods.
For simple binding validation, use `[AsParameters]` with a record:

```csharp
public sealed record GetRankedStocksRequest(
    [property: FromQuery] int Page = 1,
    [property: FromQuery] int PageSize = 25)
{
    // Self-validating request
    public int ClampedPageSize => Math.Clamp(PageSize, 5, 100);
}
```

---

## Error handling

Use `Results.Problem` for unhandled errors:
```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Failed to get ranked stocks");
    return Results.Problem(
        detail: ex.Message,
        title: "Analysis service error",
        statusCode: StatusCodes.Status500InternalServerError);
}
```

For global exception handling, use a `IExceptionHandler` or exception middleware:
```csharp
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
app.UseExceptionHandler();
```

---

## Contracts (request/response records)

Location: `BullMonitor.Api/Contracts/`

Rules:
- All `record` types — immutable by default.
- Separate request records from response records.
- Response records mirror what the Angular `interface` types expect.
- No EF entities in contracts.

```csharp
// BullMonitor.Api/Contracts/Portfolio/RegisterTransactionRequest.cs
public sealed record RegisterTransactionRequest(
    decimal PriceUsd,
    int Shares,
    string Side,           // "buy" | "sell"
    DateOnly? Date = null);
```

---

## CORS configuration

```csharp
// Development: allow Angular dev server
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200")
     .AllowAnyHeader()
     .AllowAnyMethod()));

// Production: locked to specific origin via config
```

---

## Health checks (add before Aspire)

```csharp
builder.Services.AddHealthChecks()
    .AddDbContextCheck<BullMonitorDbContext>("database")
    .AddUrlGroup(new Uri("https://open.er-api.com"), "exchange-rate-api");

app.MapHealthChecks("/health");
app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false });
```

---

## JSON serialisation

```csharp
// Current global config in Program.cs — do not change without reason
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

// For new response DTOs: use camelCase (default) and DateOnly support
// DateOnly serialises as "2025-01-15" string — no custom converter needed in .NET 10
```

---

## References
- [Minimal API overview](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/overview)
- [OpenAPI in Minimal APIs](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/aspnetcore-openapi)
- [Scalar for ASP.NET Core](https://github.com/scalar/scalar/tree/main/packages/scalar.aspnetcore)
- [TypedResults](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/responses#typedresults-vs-results)

