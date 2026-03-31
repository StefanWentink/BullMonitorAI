using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF;

internal class BullMonitorDbContext(DbContextOptions<BullMonitorDbContext> options)
    : DbContext(options)
{
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<StockMarket> StockMarkets => Set<StockMarket>();
    public DbSet<Sector> Sectors => Set<Sector>();
    public DbSet<Industry> Industries => Set<Industry>();
    public DbSet<Stock> Stocks => Set<Stock>();
    public DbSet<StockPrice> StockPrices => Set<StockPrice>();
    public DbSet<RatingSource> RatingSources => Set<RatingSource>();
    public DbSet<StockRating> StockRatings => Set<StockRating>();
    public DbSet<ZacksSnapshot> ZacksSnapshots => Set<ZacksSnapshot>();
    public DbSet<TipRanksSnapshot> TipRanksSnapshots => Set<TipRanksSnapshot>();
    public DbSet<StockProviderAvailability> StockProviderAvailabilities => Set<StockProviderAvailability>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BullMonitorDbContext).Assembly);
    }
}
