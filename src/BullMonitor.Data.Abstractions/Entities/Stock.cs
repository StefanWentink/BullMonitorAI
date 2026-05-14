namespace BullMonitor.Data.Abstractions.Entities;

public class Stock
{
    public int Id { get; set; }
    public required string Symbol { get; set; }
    public required string Name { get; set; }
    public string? Isin { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public int StockMarketId { get; set; }
    public StockMarket StockMarket { get; set; } = null!;

    public int CurrencyId { get; set; }
    public Currency Currency { get; set; } = null!;

    public int IndustryId { get; set; }
    public Industry Industry { get; set; } = null!;

    public ICollection<StockPrice> Prices { get; set; } = [];
    public ICollection<ZacksRating> ZacksRatings { get; set; } = [];
    public ICollection<TipRanksRating> TipRanksRatings { get; set; } = [];

    public ICollection<StockProviderAvailability> ProviderAvailabilities { get; set; } = [];
    public ICollection<StockTransaction> Transactions { get; set; } = [];
    public ICollection<TipRanksEarningsRecord> EarningsRecords { get; set; } = [];
    public ICollection<TipRanksHedgeFundActivity> HedgeFundActivities { get; set; } = [];
    public ICollection<TipRanksOptionsActivity> OptionsActivities { get; set; } = [];
    public ICollection<TipRanksAnalystRating> AnalystRatings { get; set; } = [];
    public ICollection<TipRanksDividend> Dividends { get; set; } = [];
    public ICollection<FinraThresholdList> ThresholdListEntries { get; set; } = [];
    public ICollection<FinraShortInterest> ShortInterests { get; set; } = [];
    public ICollection<FinraShortVolumeDaily> ShortVolumeDaily { get; set; } = [];
    public ICollection<TipRanksInsiderTransaction> InsiderTransactions { get; set; } = [];
    public ICollection<TipRanksConsensusSnapshot> ConsensusSnapshots { get; set; } = [];
    public ICollection<TipRanksDrugPipelineEntry> DrugPipelineEntries { get; set; } = [];
    public ICollection<TipRanksInsiderMonthlySummary> InsiderMonthlySummaries { get; set; } = [];
    public ICollection<TipRanksKpi> Kpis { get; set; } = [];
    public ICollection<TipRanksBuyback> Buybacks { get; set; } = [];
    public ICollection<TipRanksBloggerPost> BloggerPosts { get; set; } = [];
    public ICollection<TipRanksMediaCoverage> MediaCoverages { get; set; } = [];
    public ICollection<TipRanksQuarterlyRatio> QuarterlyRatios { get; set; } = [];
    public ICollection<EdgarFundamental> EdgarFundamentals { get; set; } = [];
    public ICollection<FinvizSnapshot> FinvizSnapshots { get; set; } = [];
}
