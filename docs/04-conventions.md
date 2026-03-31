# Conventions

This document is the authoritative reference for coding standards in this codebase. It applies to all projects in the solution and serves as guidance for both human and AI developers.

## Naming

| Element | Convention | Example |
|---|---|---|
| Interface | `I` prefix | `IEntityQuery<T>` |
| Abstract base class | `Base` suffix | `FmpProviderBase` |
| Concrete implementation | No suffix | `FmpRatingProvider` |
| Async method | No `Async` suffix | `GetRatingHistory(...)` |
| Method parameter with default | Never `= default` | `Task<X> Get(..., CancellationToken ct)` |
| Generic type parameter | Descriptive `T` names | `IEntityQuery<T>` not `IEntityQuery<TEntity>` |

## Access Modifiers

| Element | Modifier |
|---|---|
| Interfaces | `public` |
| Public extension methods (`Add…`) | `public static` |
| Internal group helpers in `ServiceCollectionExtensions` | `internal static` — accessible from test projects via `InternalsVisibleTo` |
| Private helpers in `ServiceCollectionExtensions` | `private static` |
| Concrete DI-registered implementations | `internal sealed` |
| Abstract base classes used only within one project | `internal abstract` |
| Options classes | `public` — appear in the public `Add…` method signatures |

`InternalsVisibleTo` is declared in the `.csproj` using `<AssemblyAttribute>`:

```xml
<ItemGroup>
  <AssemblyAttribute Include="System.Runtime.CompilerServices.InternalsVisibleTo">
    <_Parameter1>BullMonitor.Tests</_Parameter1>
  </AssemblyAttribute>
</ItemGroup>
```

## Dependency Injection

- Default lifetime: `Singleton`.
- Register by interface: `AddSingleton<IFoo, Foo>()` — never register the concrete type when an interface exists.
- When the concrete type is `internal`, place `AddSingleton<IFoo, Foo>()` inside a `private` or `internal` helper method within the same assembly. The DI framework resolves `internal` types correctly from within the same assembly.
- Do not use factory-overload `AddSingleton<IFoo>(sp => new Foo(...))` purely to work around access modifiers — this defeats constructor injection and breaks DI resolution.

## Method Chaining

When two or more methods are chained, every call (including the first) goes on its own line:

```csharp
// Wrong
builder.Property(x => x.Name).IsRequired().HasMaxLength(200);

// Correct
builder
    .Property(x => x.Name)
    .IsRequired()
    .HasMaxLength(200);
```

## Constructor Style

Prefer primary constructors for classes where all constructor parameters become stored fields without transformation:

```csharp
// Preferred — primary constructor
internal sealed class StockImportService(
    IPriceImportService priceImportService,
    IRatingImportService ratingImportService,
    ILogger<StockImportService> logger) : IStockImportService
```

Use an explicit constructor when:
- Parameters require null checks
- Parameters require validation (e.g., `options.Validate()`)
- The class inherits from a base class that needs `base(...)` arguments

```csharp
// Explicit constructor required here — null checks + base call
internal sealed class FmpRatingProvider : FmpProviderBase, IRatingProvider
{
    public FmpRatingProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<FmpRatingProvider> logger,
        IOptions<FinancialModelingPrepOptions> options)
        : base(httpClientFactory, logger, options) { }
}
```

## Code Comments

- Do not add comments that restate what the code already expresses.
- XML doc comments (`///`) belong on `public` API surface only: interfaces, public extension methods, public options classes.
- Use inline comments to explain *why*, not *what*, for non-obvious decisions.
- Do not use emoji or `✅` markers in code comments.
- Do not leave `TODO` comments in production code — track outstanding work in issues.

## Data Access

- Never inject `BullMonitorDbContext` directly outside of `BullMonitor.Data.EF`.
- In `Program.cs` endpoints: use `IEntityQueryService<T>` where possible. Use `IFactory<BullMonitorDbContext>` only for queries that span multiple entity types or require custom EF includes not supported by the generic query.
- In service classes: always use `IEntityQueryService<T>` and `IEntityRepositoryService<T>`.
- Do not build manual in-memory caches for reference data — `EntityQueryCacheService<T>` handles this. Add new reference entity types to the cached registrations in `ServiceCollectionExtension.cs`.

## HTTP Clients

- External API providers must be `Singleton`.
- Use `IHttpClientFactory` with a named client constant — never inject `HttpClient` directly into a `Singleton`.
- Register one named client per provider group in `ServiceCollectionExtensions`, not one per provider class.
- Create `HttpClient` per public method call via `using var client = CreateClient()`.
- Pass the `HttpClient` to private helper methods as a parameter — do not call `CreateClient()` again inside helpers.
- Attach retry policies (Polly) during client registration in `ServiceCollectionExtensions`, not inside provider logic.

## Project and Folder Structure

### Mine provider projects

```
Providers/
    {Name}ProviderBase.cs     internal abstract — IHttpClientFactory, Options, Logger,
                                                  CreateClient(), EnforceRateLimit()
    {Name}StockPriceProvider.cs
    {Name}RatingProvider.cs
{Name}Options.cs              public — BaseUrl, timeout, rate limit, retry settings
ServiceCollectionExtensions.cs
    public  Add{Name}Providers(IConfiguration)
    public  Add{Name}Providers(Action<{Name}Options>)
    private AddHttpClient()   one named client for all providers in this project
    internal AddProviders()   AddSingleton per provider — internal for test access
    private GetRetryPolicy()
```

### Data.EF

```
Configurations/    One file per entity, IEntityTypeConfiguration<T>
Factories/         BullMonitorDbContextFactory, BullMonitorDbContextDesignTimeFactory
Migrations/        EF Core generated — do not edit manually
Queries/           EntityQuery<T>
Repositories/      EntityRepository<T>
Services/          EntityQueryService<T>, EntityQueryCacheService<T>, EntityRepositoryService<T>
Extensions/        ServiceCollectionExtension.cs
```

### Data.Seeding

```
Factories/     ISeedDataFactory<T> implementations (static data)
Interfaces/    ISeedDataFactory<T>, IEntitySeeder<T>, IDatabaseSeederService
SeedData/      Raw static data files (arrays/lists)
Seeders/       EntitySeeder<T> (abstract base), concrete seeders
Services/      DatabaseSeederService, DatabaseSeedHostedService
Extensions/    ServiceCollectionExtensions.cs
```
