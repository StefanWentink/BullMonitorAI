using BullMonitor.Data.Abstractions.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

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
    public DbSet<ZacksRating> ZacksSnapshots => Set<ZacksRating>();
    public DbSet<TipRanksRating> TipRanksRatings => Set<TipRanksRating>();

    public DbSet<StockProviderAvailability> StockProviderAvailabilities => Set<StockProviderAvailability>();
    public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
    public DbSet<MacroIndicator> MacroIndicators => Set<MacroIndicator>();
    public DbSet<ExchangeRateHistory> ExchangeRateHistories => Set<ExchangeRateHistory>();
    public DbSet<TipRanksAnalystRating> TipRanksAnalystRatings => Set<TipRanksAnalystRating>();
    public DbSet<TipRanksConsensusSnapshot> TipRanksConsensusSnapshots => Set<TipRanksConsensusSnapshot>();
    public DbSet<TipRanksEarningsRecord> TipRanksEarningsRecords => Set<TipRanksEarningsRecord>();
    public DbSet<TipRanksEstimateRevision> TipRanksEstimateRevisions => Set<TipRanksEstimateRevision>();
    public DbSet<TipRanksInsiderTransaction> TipRanksInsiderTransactions => Set<TipRanksInsiderTransaction>();
    public DbSet<TipRanksInsiderMonthlySummary> TipRanksInsiderMonthlySummaries => Set<TipRanksInsiderMonthlySummary>();
    public DbSet<TipRanksKpi> TipRanksKpis => Set<TipRanksKpi>();
    public DbSet<TipRanksBuyback> TipRanksBuybacks => Set<TipRanksBuyback>();
    public DbSet<TipRanksBloggerPost> TipRanksBloggerPosts => Set<TipRanksBloggerPost>();
    public DbSet<TipRanksMediaCoverage> TipRanksMediaCoverages => Set<TipRanksMediaCoverage>();
    public DbSet<TipRanksQuarterlyRatio> TipRanksQuarterlyRatios => Set<TipRanksQuarterlyRatio>();
    public DbSet<TipRanksHedgeFundActivity> TipRanksHedgeFundActivities => Set<TipRanksHedgeFundActivity>();
    public DbSet<TipRanksDividend> TipRanksDividends => Set<TipRanksDividend>();
    public DbSet<TipRanksOptionsActivity> TipRanksOptionsActivities => Set<TipRanksOptionsActivity>();
    public DbSet<TipRanksDrugPipelineEntry> TipRanksDrugPipelineEntries => Set<TipRanksDrugPipelineEntry>();
    public DbSet<StockScoreHistory> StockScoreHistories => Set<StockScoreHistory>();
    public DbSet<FinraShortInterest> FinraShortInterests => Set<FinraShortInterest>();
    public DbSet<FinraShortVolumeDaily> FinraShortVolumeDaily => Set<FinraShortVolumeDaily>();
    public DbSet<FinraThresholdList> FinraThresholdLists => Set<FinraThresholdList>();
    public DbSet<EdgarFundamental> EdgarFundamentals => Set<EdgarFundamental>();
    public DbSet<FinvizSnapshot> FinvizSnapshots => Set<FinvizSnapshot>();
    public DbSet<PositionThesisSnapshot> PositionThesisSnapshots => Set<PositionThesisSnapshot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BullMonitorDbContext).Assembly);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        // EF 10 elevates snapshot-drift detection to an exception by default.
        // Suppress it here — model drift is tracked via explicit migrations, not runtime checks.
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(RelationalEventId.PendingModelChangesWarning));
    }
}
