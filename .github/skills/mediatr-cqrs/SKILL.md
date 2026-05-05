---
name: mediatr-cqrs
description: >-
  MediatR setup, Query/Command patterns, pipeline behaviours, domain events
---

# MediatR & CQRS — BullMonitor Reference

## Why MediatR in this project

- `StockScoringEngine` is 759 lines; endpoints call services directly with no testable seam.
- `SyncEndpoints.cs` coordinates multiple import services — logic that belongs in a Command handler.
- `PortfolioEndpoints.cs` had symbol-ambiguity bugs because business validation lived in endpoint methods.
- MediatR provides: thin endpoints, pipeline behaviours (validation, logging, caching), and testable handlers.

---

## Package

```xml
<PackageReference Include="MediatR" Version="12.*" />
<!-- No MediatR.Extensions.Microsoft.DependencyInjection needed — MediatR 12 includes it -->
```

Registration in `Program.cs` or a `ServiceCollectionExtensions`:
```csharp
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(GetRankedStocksQuery).Assembly));
```

---

## Query pattern (read — no side effects)

```csharp
// BullMonitor.Application/Queries/GetRankedStocksQuery.cs
public sealed record GetRankedStocksQuery(int Page, int PageSize)
    : IRequest<PagedResult<StockSummaryResponse>>;

public sealed class GetRankedStocksHandler(IStockAnalysisService analysis)
    : IRequestHandler<GetRankedStocksQuery, PagedResult<StockSummaryResponse>>
{
    public async Task<PagedResult<StockSummaryResponse>> Handle(
        GetRankedStocksQuery request, CancellationToken cancellationToken)
        => await analysis.GetRankedStocks(request.Page, request.PageSize, cancellationToken);
}
```

Endpoint becomes:
```csharp
group.MapGet("/ranked", (IMediator mediator, int page = 1, int pageSize = 25, CancellationToken ct = default)
    => mediator.Send(new GetRankedStocksQuery(page, pageSize), ct));
```

---

## Command pattern (write — changes state)

```csharp
// BullMonitor.Application/Commands/RegisterTransactionCommand.cs
public sealed record RegisterTransactionCommand(int StockId, decimal Price, int Shares, string Side)
    : IRequest<Result>;

public sealed class RegisterTransactionHandler(
    IEntityQueryService<Stock> stocks,
    IEntityRepositoryService<StockTransaction> transactions)
    : IRequestHandler<RegisterTransactionCommand, Result>
{
    public async Task<Result> Handle(RegisterTransactionCommand request, CancellationToken ct)
    {
        var stock = await stocks.Single(s => s.Id == request.StockId, ct)
            ?? return Result.NotFound($"Stock {request.StockId} not found");
        // ... business logic here, not in the endpoint
    }
}
```

---

## Pipeline Behaviours (cross-cutting concerns)

Behaviours run for every request that matches `TRequest`. They execute in registration order.

### Logging behaviour
```csharp
public sealed class LoggingBehaviour<TRequest, TResponse>(ILogger<LoggingBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        logger.LogInformation("Handling {Request}", typeof(TRequest).Name);
        var response = await next();
        logger.LogInformation("Handled {Request}", typeof(TRequest).Name);
        return response;
    }
}
```

### Validation behaviour (with FluentValidation)
```csharp
public sealed class ValidationBehaviour<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (!validators.Any()) return await next();

        var context = new ValidationContext<TRequest>(request);
        var failures = validators
            .Select(v => v.Validate(context))
            .SelectMany(r => r.Errors)
            .Where(e => e is not null)
            .ToList();

        if (failures.Count != 0)
            throw new ValidationException(failures);

        return await next();
    }
}
```

### Caching behaviour (scoring results)
```csharp
public interface ICacheableQuery
{
    string CacheKey { get; }
    TimeSpan Expiry { get; }
}

public sealed class CachingBehaviour<TRequest, TResponse>(IMemoryCache cache)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICacheableQuery
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (cache.TryGetValue(request.CacheKey, out TResponse? cached))
            return cached!;

        var response = await next();
        cache.Set(request.CacheKey, response, request.Expiry);
        return response;
    }
}
```

Register behaviours:
```csharp
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehaviour<,>));
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CachingBehaviour<,>));
```

---

## CQRS naming conventions for BullMonitor

| Type | Naming | Example |
|---|---|---|
| Query | `Get{Thing}Query` | `GetRankedStocksQuery`, `GetDiamondsQuery` |
| Command | `{Verb}{Thing}Command` | `RegisterTransactionCommand`, `SyncZacksCommand` |
| Handler | `{Query/Command}Handler` | `GetRankedStocksHandler` |
| Response | `{Thing}Response` | `StockSummaryResponse`, `PortfolioPositionResponse` |
| Event | `{Thing}{Past-tense}Event` | `RatingImportedEvent`, `PriceUpdatedEvent` |

---

## Queries vs Commands — strict rules

| Rule | Queries | Commands |
|---|---|---|
| Returns data | ✅ | ❌ (return Result/void) |
| Mutates state | ❌ | ✅ |
| Cacheable | ✅ | ❌ |
| Idempotent | ✅ (must be) | Not required |

---

## Domain events (via MediatR INotification)

```csharp
// Raised by a command handler after successful import
public sealed record RatingImportedEvent(int StockId, string Provider, DateOnly Date)
    : INotification;

// Handled by the analysis cache invalidation handler
public sealed class InvalidateScoreCacheOnRatingImported(IMemoryCache cache)
    : INotificationHandler<RatingImportedEvent>
{
    public Task Handle(RatingImportedEvent notification, CancellationToken ct)
    {
        cache.Remove($"ranked:");
        cache.Remove($"stock:{notification.StockId}:score");
        return Task.CompletedTask;
    }
}
```

Publish from a command handler:
```csharp
await mediator.Publish(new RatingImportedEvent(stock.Id, provider, today), ct);
```

---

## References
- [Microsoft: Mediator pattern in command pipeline](https://learn.microsoft.com/dotnet/architecture/microservices/microservice-ddd-cqrs-patterns/microservice-application-layer-implementation-web-api)
- [Microsoft: CQRS pattern](https://learn.microsoft.com/azure/architecture/patterns/cqrs)
- [MediatR GitHub](https://github.com/jbogard/MediatR)

