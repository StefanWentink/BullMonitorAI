IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [Currencies] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(3) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Symbol] nvarchar(10) NOT NULL,
        [DecimalPlaces] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Currencies] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [RatingSources] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Website] nvarchar(500) NULL,
        [Description] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RatingSources] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [Sectors] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Sectors] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [StockMarkets] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Country] nvarchar(100) NOT NULL,
        [TimeZone] nvarchar(100) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [DefaultCurrencyId] int NOT NULL,
        CONSTRAINT [PK_StockMarkets] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StockMarkets_Currencies_DefaultCurrencyId] FOREIGN KEY ([DefaultCurrencyId]) REFERENCES [Currencies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [Industries] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SectorId] int NOT NULL,
        CONSTRAINT [PK_Industries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Industries_Sectors_SectorId] FOREIGN KEY ([SectorId]) REFERENCES [Sectors] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [Stocks] (
        [Id] int NOT NULL IDENTITY,
        [Symbol] nvarchar(20) NOT NULL,
        [Name] nvarchar(500) NOT NULL,
        [Isin] nvarchar(12) NULL,
        [Description] nvarchar(2000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [StockMarketId] int NOT NULL,
        [CurrencyId] int NOT NULL,
        [IndustryId] int NOT NULL,
        CONSTRAINT [PK_Stocks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Stocks_Currencies_CurrencyId] FOREIGN KEY ([CurrencyId]) REFERENCES [Currencies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Stocks_Industries_IndustryId] FOREIGN KEY ([IndustryId]) REFERENCES [Industries] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Stocks_StockMarkets_StockMarketId] FOREIGN KEY ([StockMarketId]) REFERENCES [StockMarkets] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [StockPrices] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] datetime2 NOT NULL,
        [Open] decimal(18,4) NOT NULL,
        [High] decimal(18,4) NOT NULL,
        [Low] decimal(18,4) NOT NULL,
        [Close] decimal(18,4) NOT NULL,
        [AdjustedClose] decimal(18,4) NOT NULL,
        [Volume] bigint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StockPrices] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StockPrice_High_GreaterOrEqual_Close] CHECK ([High] >= [Close]),
        CONSTRAINT [CK_StockPrice_High_GreaterOrEqual_Low] CHECK ([High] >= [Low]),
        CONSTRAINT [CK_StockPrice_High_GreaterOrEqual_Open] CHECK ([High] >= [Open]),
        CONSTRAINT [CK_StockPrice_Low_LessOrEqual_Close] CHECK ([Low] <= [Close]),
        CONSTRAINT [CK_StockPrice_Low_LessOrEqual_Open] CHECK ([Low] <= [Open]),
        CONSTRAINT [CK_StockPrice_Prices_Positive] CHECK ([High] > 0 AND [Low] > 0 AND [Open] > 0 AND [Close] > 0),
        CONSTRAINT [CK_StockPrice_Volume_NonNegative] CHECK ([Volume] >= 0),
        CONSTRAINT [FK_StockPrices_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE TABLE [StockRatings] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [RatingSourceId] int NOT NULL,
        [RatingDate] datetime2 NOT NULL,
        [Rating] nvarchar(50) NOT NULL,
        [NumericScore] decimal(18,4) NULL,
        [TargetPrice] decimal(18,4) NULL,
        [Recommendation] nvarchar(500) NULL,
        [RawData] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StockRatings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StockRatings_RatingSources_RatingSourceId] FOREIGN KEY ([RatingSourceId]) REFERENCES [RatingSources] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StockRatings_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Currencies_Code] ON [Currencies] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Industries_Code] ON [Industries] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_Industries_SectorId_Name] ON [Industries] ([SectorId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RatingSources_Code] ON [RatingSources] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Sectors_Code] ON [Sectors] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_Sectors_Name] ON [Sectors] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockMarkets_Code] ON [StockMarkets] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_StockMarkets_DefaultCurrencyId] ON [StockMarkets] ([DefaultCurrencyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_StockPrices_Date] ON [StockPrices] ([Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockPrices_StockId_Date] ON [StockPrices] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockRating_Unique_Per_Stock_Source_Date] ON [StockRatings] ([StockId], [RatingSourceId], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_StockRatings_RatingDate] ON [StockRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_StockRatings_RatingSourceId] ON [StockRatings] ([RatingSourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_Stocks_CurrencyId] ON [Stocks] ([CurrencyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_Stocks_IndustryId] ON [Stocks] ([IndustryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_Stocks_Isin] ON [Stocks] ([Isin]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE INDEX [IX_Stocks_StockMarketId] ON [Stocks] ([StockMarketId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Stocks_Symbol_StockMarketId] ON [Stocks] ([Symbol], [StockMarketId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329142319_InitialSetup'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260329142319_InitialSetup', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329182627_AddZacksSnapshot'
)
BEGIN
    CREATE TABLE [ZacksSnapshots] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [SyncDate] datetime2 NOT NULL,
        [ZacksRank] tinyint NULL,
        [ZacksRankText] nvarchar(50) NULL,
        [Last] decimal(18,4) NULL,
        [PreviousClose] decimal(18,4) NULL,
        [Change] decimal(18,4) NULL,
        [ChangePercent] decimal(18,4) NULL,
        [Volume] bigint NULL,
        [ForwardPeRatio] decimal(18,4) NULL,
        [TrailingEps] decimal(18,4) NULL,
        [DividendYield] decimal(18,4) NULL,
        [MarketCap] decimal(28,4) NULL,
        [FiftyTwoWeekHigh] decimal(18,4) NULL,
        [FiftyTwoWeekLow] decimal(18,4) NULL,
        [Volatility] decimal(18,6) NULL,
        [NextEarningsDate] datetime2 NULL,
        [AfterHoursPrice] decimal(18,4) NULL,
        [AfterHoursChangePercent] decimal(18,4) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ZacksSnapshots] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ZacksSnapshots_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329182627_AddZacksSnapshot'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ZacksSnapshot_Unique_Per_Stock_Date] ON [ZacksSnapshots] ([StockId], [SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329182627_AddZacksSnapshot'
)
BEGIN
    CREATE INDEX [IX_ZacksSnapshots_SyncDate] ON [ZacksSnapshots] ([SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329182627_AddZacksSnapshot'
)
BEGIN
    CREATE INDEX [IX_ZacksSnapshots_ZacksRank] ON [ZacksSnapshots] ([ZacksRank]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329182627_AddZacksSnapshot'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260329182627_AddZacksSnapshot', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    ALTER TABLE [StockRatings] ADD [BuyCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    ALTER TABLE [StockRatings] ADD [HoldCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    ALTER TABLE [StockRatings] ADD [Score] decimal(18,4) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    ALTER TABLE [StockRatings] ADD [SellCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    CREATE TABLE [TipRanksSnapshots] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [SyncDate] datetime2 NOT NULL,
        [AllBuyCount] int NULL,
        [AllHoldCount] int NULL,
        [AllSellCount] int NULL,
        [AllConsensus] nvarchar(50) NULL,
        [AllPriceTarget] decimal(18,4) NULL,
        [AllHighPriceTarget] decimal(18,4) NULL,
        [AllLowPriceTarget] decimal(18,4) NULL,
        [AllUpsidePercent] decimal(18,4) NULL,
        [BestBuyCount] int NULL,
        [BestHoldCount] int NULL,
        [BestSellCount] int NULL,
        [BestConsensus] nvarchar(50) NULL,
        [BestPriceTarget] decimal(18,4) NULL,
        [BestHighPriceTarget] decimal(18,4) NULL,
        [BestLowPriceTarget] decimal(18,4) NULL,
        [BestUpsidePercent] decimal(18,4) NULL,
        [LastRatingDate] datetime2 NULL,
        [AiScore] tinyint NULL,
        [AiRating] nvarchar(50) NULL,
        [AiFinancialScore] tinyint NULL,
        [AiTechnicalScore] tinyint NULL,
        [AiValuationScore] tinyint NULL,
        [AiEarningsCallScore] tinyint NULL,
        [SentimentScore] decimal(8,6) NULL,
        [SentimentPositiveRatio] decimal(8,6) NULL,
        [SentimentNegativeRatio] decimal(8,6) NULL,
        [SentimentLabel] nvarchar(20) NULL,
        [BuzzRatio] decimal(18,4) NULL,
        [BuzzArticlesLastWeek] int NULL,
        [BuzzWeeklyAvg] int NULL,
        [EpsReported] decimal(18,4) NULL,
        [EpsEstimate] decimal(18,4) NULL,
        [EpsForecast] decimal(18,4) NULL,
        [ForwardPeRatio] decimal(18,4) NULL,
        [ForwardPsRatio] decimal(18,4) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksSnapshots] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksSnapshots_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksSnapshot_Unique_Per_Stock_Date] ON [TipRanksSnapshots] ([StockId], [SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    CREATE INDEX [IX_TipRanksSnapshots_AiScore] ON [TipRanksSnapshots] ([AiScore]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    CREATE INDEX [IX_TipRanksSnapshots_SyncDate] ON [TipRanksSnapshots] ([SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260329184438_UpdateStockRatingAndAddTipRanksSnapshot', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330075859_AddStockProviderAvailability'
)
BEGIN
    CREATE TABLE [StockProviderAvailabilities] (
        [StockId] int NOT NULL,
        [ProviderName] nvarchar(100) NOT NULL,
        [IsKnown] bit NOT NULL DEFAULT CAST(1 AS bit),
        [LastUnavailableAt] datetime2 NULL,
        CONSTRAINT [PK_StockProviderAvailabilities] PRIMARY KEY ([StockId], [ProviderName]),
        CONSTRAINT [FK_StockProviderAvailabilities_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330075859_AddStockProviderAvailability'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260330075859_AddStockProviderAvailability', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330084036_UseProviderNameEnum'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260330084036_UseProviderNameEnum', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330100451_MiningAvailability'
)
BEGIN
    ALTER TABLE [StockProviderAvailabilities] DROP CONSTRAINT [PK_StockProviderAvailabilities];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330100451_MiningAvailability'
)
BEGIN
    ALTER TABLE [StockProviderAvailabilities] ADD [Id] int NOT NULL IDENTITY;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330100451_MiningAvailability'
)
BEGIN
    ALTER TABLE [StockProviderAvailabilities] ADD CONSTRAINT [PK_StockProviderAvailabilities] PRIMARY KEY ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330100451_MiningAvailability'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockProviderAvailabilities_StockId_ProviderName] ON [StockProviderAvailabilities] ([StockId], [ProviderName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330100451_MiningAvailability'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260330100451_MiningAvailability', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330160602_PriceConstraints'
)
BEGIN
    ALTER TABLE [StockPrices] DROP CONSTRAINT [CK_StockPrice_High_GreaterOrEqual_Close];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330160602_PriceConstraints'
)
BEGIN
    ALTER TABLE [StockPrices] DROP CONSTRAINT [CK_StockPrice_High_GreaterOrEqual_Open];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330160602_PriceConstraints'
)
BEGIN
    ALTER TABLE [StockPrices] DROP CONSTRAINT [CK_StockPrice_Low_LessOrEqual_Close];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330160602_PriceConstraints'
)
BEGIN
    ALTER TABLE [StockPrices] DROP CONSTRAINT [CK_StockPrice_Low_LessOrEqual_Open];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260330160602_PriceConstraints'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260330160602_PriceConstraints', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331051429_PriceConstraints_0'
)
BEGIN
    ALTER TABLE [StockPrices] DROP CONSTRAINT [CK_StockPrice_Prices_Positive];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331051429_PriceConstraints_0'
)
BEGIN
    EXEC(N'ALTER TABLE [StockPrices] ADD CONSTRAINT [CK_StockPrice_Prices_Positive] CHECK ([High] > 0 AND [Low] >= 0 AND [Open] >= 0 AND [Close] > 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331051429_PriceConstraints_0'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260331051429_PriceConstraints_0', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331193232_ProviderName'
)
BEGIN
    ALTER TABLE [StockRatings] DROP CONSTRAINT [FK_StockRatings_RatingSources_RatingSourceId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331193232_ProviderName'
)
BEGIN
    DROP TABLE [RatingSources];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331193232_ProviderName'
)
BEGIN
    DROP INDEX [IX_StockRatings_RatingSourceId] ON [StockRatings];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331193232_ProviderName'
)
BEGIN
    EXEC sp_rename N'[StockRatings].[RatingSourceId]', N'ProviderName', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260331193232_ProviderName'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260331193232_ProviderName', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401134328_AverageDecimmal'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksSnapshots]') AND [c].[name] = N'BuzzWeeklyAvg');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [TipRanksSnapshots] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [TipRanksSnapshots] ALTER COLUMN [BuzzWeeklyAvg] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401134328_AverageDecimmal'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260401134328_AverageDecimmal', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    DROP TABLE [TipRanksSnapshots];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    CREATE TABLE [TipRanksRatings] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [RatingDate] datetime2 NOT NULL,
        [SmartScore] int NULL,
        [AnalystBuyCount] int NULL,
        [AnalystHoldCount] int NULL,
        [AnalystSellCount] int NULL,
        [AnalystConsensusLabel] nvarchar(50) NULL,
        [AnalystPriceTarget] decimal(18,4) NULL,
        [AnalystUpsidePercent] float NULL,
        [AiScore] int NULL,
        [AiRating] nvarchar(50) NULL,
        [AiFinancialScore] int NULL,
        [AiTechnicalScore] int NULL,
        [AiValuationScore] int NULL,
        [AiEarningsCallScore] int NULL,
        [TechnicalScore] int NULL,
        [TechnicalRating] nvarchar(50) NULL,
        [TechnicalMomentum12M] float NULL,
        [TechnicalSma21] float NULL,
        [TechnicalSma50] float NULL,
        [TechnicalSma200] float NULL,
        [FundamentalScore] int NULL,
        [Pe] float NULL,
        [PegRatio] float NULL,
        [PriceToBook] float NULL,
        [PriceToSales] float NULL,
        [Yield] float NULL,
        [MarketCap] bigint NULL,
        [ReturnOnEquity] float NULL,
        [RevenueGrowth] float NULL,
        [NewsSentimentScore] float NULL,
        [NewsSentimentLabel] nvarchar(20) NULL,
        [NewsBuzzRatio] float NULL,
        [BloggerSignal] nvarchar(20) NULL,
        [BloggerPositiveCount] int NULL,
        [BloggerNegativeCount] int NULL,
        [BloggerRatioPositive] float NULL,
        [InvestorScore] float NULL,
        [InvestorSentiment] nvarchar(20) NULL,
        [InvestorHolding] int NULL,
        [InvestorChange7Days] float NULL,
        [InvestorChange30Days] float NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksRatings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksRatings_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksRating_Unique_Per_Stock_Date] ON [TipRanksRatings] ([StockId], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    CREATE INDEX [IX_TipRanksRatings_AiScore] ON [TipRanksRatings] ([AiScore]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    CREATE INDEX [IX_TipRanksRatings_RatingDate] ON [TipRanksRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    CREATE INDEX [IX_TipRanksRatings_SmartScore] ON [TipRanksRatings] ([SmartScore]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202818_TipRanksRating'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260401202818_TipRanksRating', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401202947_ReplaceTipRanksSnapshotWithRating'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260401202947_ReplaceTipRanksSnapshotWithRating', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401212346_TipRanksRating_1'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksRatings]') AND [c].[name] = N'FundamentalScore');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [TipRanksRatings] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [TipRanksRatings] ALTER COLUMN [FundamentalScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260401212346_TipRanksRating_1'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260401212346_TipRanksRating_1', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402122350_ZacksRating'
)
BEGIN
    ALTER TABLE [ZacksSnapshots] ADD [EpsCurrentYearEstimate] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402122350_ZacksRating'
)
BEGIN
    ALTER TABLE [ZacksSnapshots] ADD [EpsLatestSurprise] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402122350_ZacksRating'
)
BEGIN
    ALTER TABLE [ZacksSnapshots] ADD [EpsNextYearEstimate] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402122350_ZacksRating'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260402122350_ZacksRating', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    DROP TABLE [StockRatings];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    CREATE TABLE [FmpRatings] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [RatingDate] datetime2 NOT NULL,
        [BuyCount] int NOT NULL,
        [HoldCount] int NOT NULL,
        [SellCount] int NOT NULL,
        [ConsensusRating] nvarchar(50) NULL,
        [AveragePriceTarget] decimal(18,4) NULL,
        [HighPriceTarget] decimal(18,4) NULL,
        [LowPriceTarget] decimal(18,4) NULL,
        [RatingEventCount] int NOT NULL,
        [LatestClose] decimal(18,4) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_FmpRatings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FmpRatings_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    CREATE TABLE [YahooRatings] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [RatingDate] datetime2 NOT NULL,
        [BuyCount] int NOT NULL,
        [HoldCount] int NOT NULL,
        [SellCount] int NOT NULL,
        [ConsensusRating] nvarchar(50) NULL,
        [AveragePriceTarget] decimal(18,4) NULL,
        [HighPriceTarget] decimal(18,4) NULL,
        [LowPriceTarget] decimal(18,4) NULL,
        [RatingEventCount] int NOT NULL,
        [LatestClose] decimal(18,4) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_YahooRatings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_YahooRatings_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FmpRating_Unique_Per_Stock_Date] ON [FmpRatings] ([StockId], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    CREATE INDEX [IX_FmpRatings_RatingDate] ON [FmpRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    CREATE UNIQUE INDEX [IX_YahooRating_Unique_Per_Stock_Date] ON [YahooRatings] ([StockId], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    CREATE INDEX [IX_YahooRatings_RatingDate] ON [YahooRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260402140436_AddFmpAndYahooRatings_DropStockRatings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260402140436_AddFmpAndYahooRatings_DropStockRatings', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409041428_AddStockTransactions'
)
BEGIN
    CREATE TABLE [StockTransactions] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Quantity] decimal(18,6) NOT NULL,
        [PricePerShare] decimal(18,4) NOT NULL,
        [TransactionDate] datetime2 NOT NULL,
        [UsdEurRate] decimal(18,6) NULL,
        [Note] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [CreatedBy] nvarchar(max) NULL,
        [UpdatedAt] datetime2 NULL,
        [UpdatedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_StockTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StockTransactions_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409041428_AddStockTransactions'
)
BEGIN
    CREATE INDEX [IX_StockTransaction_Stock_Date] ON [StockTransactions] ([StockId], [TransactionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409041428_AddStockTransactions'
)
BEGIN
    CREATE INDEX [IX_StockTransactions_TransactionDate] ON [StockTransactions] ([TransactionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409041428_AddStockTransactions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260409041428_AddStockTransactions', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409095651_AddInsiderActivity'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [InsiderBuyCount3M] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409095651_AddInsiderActivity'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [InsiderBuyersCount3M] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409095651_AddInsiderActivity'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [InsiderSellCount3M] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409095651_AddInsiderActivity'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [InsiderSellersCount3M] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409095651_AddInsiderActivity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260409095651_AddInsiderActivity', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409183550_AddShortInterest'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [ShortInterestPercent] decimal(8,6) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409183550_AddShortInterest'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [ShortRatioDays] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260409183550_AddShortInterest'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260409183550_AddShortInterest', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410063354_AddMacroIndicators'
)
BEGIN
    CREATE TABLE [MacroIndicators] (
        [Id] int NOT NULL IDENTITY,
        [SeriesId] nvarchar(20) NOT NULL,
        [Date] date NOT NULL,
        [Value] float(18) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_MacroIndicators] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410063354_AddMacroIndicators'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MacroIndicator_SeriesId_Date] ON [MacroIndicators] ([SeriesId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410063354_AddMacroIndicators'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260410063354_AddMacroIndicators', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410110734_AddExchangeRateHistory'
)
BEGIN
    CREATE TABLE [ExchangeRateHistory] (
        [Id] int NOT NULL IDENTITY,
        [Date] date NOT NULL,
        [UsdToEur] decimal(18,6) NOT NULL,
        [EurToUsd] decimal(18,6) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ExchangeRateHistory] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410110734_AddExchangeRateHistory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExchangeRateHistory_Date] ON [ExchangeRateHistory] ([Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410110734_AddExchangeRateHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260410110734_AddExchangeRateHistory', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410112947_FixEpsDecimalPrecision'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ZacksSnapshots]') AND [c].[name] = N'EpsNextYearEstimate');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [ZacksSnapshots] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [ZacksSnapshots] ALTER COLUMN [EpsNextYearEstimate] decimal(18,4) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410112947_FixEpsDecimalPrecision'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ZacksSnapshots]') AND [c].[name] = N'EpsLatestSurprise');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [ZacksSnapshots] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [ZacksSnapshots] ALTER COLUMN [EpsLatestSurprise] decimal(18,4) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410112947_FixEpsDecimalPrecision'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ZacksSnapshots]') AND [c].[name] = N'EpsCurrentYearEstimate');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [ZacksSnapshots] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [ZacksSnapshots] ALTER COLUMN [EpsCurrentYearEstimate] decimal(18,4) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260410112947_FixEpsDecimalPrecision'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260410112947_FixEpsDecimalPrecision', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [Beta] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [EnterpriseValue] bigint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [EpsGrowth] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [EpsTtm] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [PayoutRatio] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [PriceFreeCashFlowRatio] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [StatCurrentRatio] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [StatDebtToEquity] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [StatGrossMargin] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [StatNetMargin] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [StatOperatingMargin] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [StatReturnOnAssets] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalBollingerLower] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalBollingerUpper] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalMacdLine] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalMacdSignal] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalRsi14] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [YieldForward] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE TABLE [TipRanksDividends] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [ExDate] date NOT NULL,
        [PayDate] date NULL,
        [Amount] decimal(18,6) NULL,
        [Yield] float NULL,
        [Frequency] nvarchar(20) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksDividends] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksDividends_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE TABLE [TipRanksEarningsRecords] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [FiscalYear] int NOT NULL,
        [FiscalQuarter] int NOT NULL,
        [ReportedDate] date NULL,
        [EpsEstimate] float NULL,
        [EpsActual] float NULL,
        [EpsSurprisePercent] float(10) NULL,
        [RevenueEstimate] float NULL,
        [RevenueActual] float NULL,
        [RevenueSurprisePercent] float(10) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksEarningsRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksEarningsRecords_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE TABLE [TipRanksHedgeFundActivity] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] date NOT NULL,
        [TotalHolders] int NULL,
        [HoldersChange] int NULL,
        [TotalShares] bigint NULL,
        [SharesChange] bigint NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksHedgeFundActivity] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksHedgeFundActivity_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE TABLE [TipRanksInsiderTransactions] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [ExternalId] nvarchar(100) NULL,
        [TransactionDate] datetime2 NOT NULL,
        [TransactionType] nvarchar(10) NOT NULL,
        [SharesAmount] bigint NULL,
        [InsiderName] nvarchar(200) NULL,
        [InsiderRole] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksInsiderTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksInsiderTransactions_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE TABLE [TipRanksOptionsActivity] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] date NOT NULL,
        [PutCallRatio] float NULL,
        [CallVolume] bigint NULL,
        [PutVolume] bigint NULL,
        [ImpliedVolatility] float NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksOptionsActivity] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksOptionsActivity_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksDividend_Unique_Per_Stock_ExDate] ON [TipRanksDividends] ([StockId], [ExDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE INDEX [IX_TipRanksDividends_StockId] ON [TipRanksDividends] ([StockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksEarningsRecord_Unique_Per_Stock_FY_FQ] ON [TipRanksEarningsRecords] ([StockId], [FiscalYear], [FiscalQuarter]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE INDEX [IX_TipRanksEarningsRecords_StockId] ON [TipRanksEarningsRecords] ([StockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE INDEX [IX_TipRanksHedgeFundActivity_StockId] ON [TipRanksHedgeFundActivity] ([StockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksHedgeFundActivity_Unique_Per_Stock_Date] ON [TipRanksHedgeFundActivity] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE INDEX [IX_TipRanksInsiderTransaction_ExternalId] ON [TipRanksInsiderTransactions] ([ExternalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE INDEX [IX_TipRanksInsiderTransactions_StockId_TransactionDate] ON [TipRanksInsiderTransactions] ([StockId], [TransactionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE INDEX [IX_TipRanksOptionsActivity_StockId] ON [TipRanksOptionsActivity] ([StockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksOptionsActivity_Unique_Per_Stock_Date] ON [TipRanksOptionsActivity] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412162854_AddTipRanksTimeSeries'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260412162854_AddTipRanksTimeSeries', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    CREATE TABLE [TipRanksAnalystRatings] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [ExternalId] nvarchar(100) NULL,
        [RatingDate] datetime2 NOT NULL,
        [NewRating] nvarchar(10) NOT NULL,
        [Action] nvarchar(20) NULL,
        [PriceTarget] decimal(18,4) NULL,
        [PreviousPriceTarget] decimal(18,4) NULL,
        [AnalystFirm] nvarchar(200) NULL,
        [AnalystName] nvarchar(200) NULL,
        [AnalystRank] int NULL,
        [AnalystSuccessRate] float NULL,
        [AnalystAvgReturn] float NULL,
        [NewsTitle] nvarchar(500) NULL,
        [NewsUrl] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksAnalystRatings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksAnalystRatings_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    CREATE TABLE [TipRanksConsensusSnapshots] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] datetime2 NOT NULL,
        [IsTopAnalysts] bit NOT NULL,
        [BuyCount] int NOT NULL,
        [HoldCount] int NOT NULL,
        [SellCount] int NOT NULL,
        [ConsensusRating] nvarchar(30) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksConsensusSnapshots] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksConsensusSnapshots_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    CREATE INDEX [IX_TipRanksAnalystRating_ExternalId] ON [TipRanksAnalystRatings] ([ExternalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    CREATE INDEX [IX_TipRanksAnalystRatings_StockId_RatingDate] ON [TipRanksAnalystRatings] ([StockId], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksConsensusSnapshot_Unique_Per_Stock_Date_Series] ON [TipRanksConsensusSnapshots] ([StockId], [Date], [IsTopAnalysts]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    CREATE INDEX [IX_TipRanksConsensusSnapshots_StockId] ON [TipRanksConsensusSnapshots] ([StockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260412163941_AddTipRanksAnalystRatingsAndConsensusHistory', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414123747_AddStockScoreHistory'
)
BEGIN
    CREATE TABLE [StockScoreHistory] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [SnapshotDate] date NOT NULL,
        [OverallScore] float NULL,
        [MomentumScore] float NULL,
        [FundamentalScore] float NULL,
        [GrowthScore] float NULL,
        CONSTRAINT [PK_StockScoreHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StockScoreHistory_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414123747_AddStockScoreHistory'
)
BEGIN
    CREATE INDEX [IX_StockScoreHistory_SnapshotDate] ON [StockScoreHistory] ([SnapshotDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414123747_AddStockScoreHistory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockScoreHistory_StockId_SnapshotDate] ON [StockScoreHistory] ([StockId], [SnapshotDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414123747_AddStockScoreHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260414123747_AddStockScoreHistory', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_ZacksSnapshot_Unique_Per_Stock_Date] ON [ZacksSnapshots];
    DROP INDEX [IX_ZacksSnapshots_SyncDate] ON [ZacksSnapshots];
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ZacksSnapshots]') AND [c].[name] = N'SyncDate');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [ZacksSnapshots] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [ZacksSnapshots] ALTER COLUMN [SyncDate] date NOT NULL;
    CREATE UNIQUE INDEX [IX_ZacksSnapshot_Unique_Per_Stock_Date] ON [ZacksSnapshots] ([StockId], [SyncDate]);
    CREATE INDEX [IX_ZacksSnapshots_SyncDate] ON [ZacksSnapshots] ([SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DECLARE @var6 nvarchar(max);
    SELECT @var6 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ZacksSnapshots]') AND [c].[name] = N'NextEarningsDate');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [ZacksSnapshots] DROP CONSTRAINT ' + @var6 + ';');
    ALTER TABLE [ZacksSnapshots] ALTER COLUMN [NextEarningsDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_YahooRating_Unique_Per_Stock_Date] ON [YahooRatings];
    DROP INDEX [IX_YahooRatings_RatingDate] ON [YahooRatings];
    DECLARE @var7 nvarchar(max);
    SELECT @var7 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[YahooRatings]') AND [c].[name] = N'RatingDate');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [YahooRatings] DROP CONSTRAINT ' + @var7 + ';');
    ALTER TABLE [YahooRatings] ALTER COLUMN [RatingDate] date NOT NULL;
    CREATE UNIQUE INDEX [IX_YahooRating_Unique_Per_Stock_Date] ON [YahooRatings] ([StockId], [RatingDate]);
    CREATE INDEX [IX_YahooRatings_RatingDate] ON [YahooRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_TipRanksRating_Unique_Per_Stock_Date] ON [TipRanksRatings];
    DROP INDEX [IX_TipRanksRatings_RatingDate] ON [TipRanksRatings];
    DECLARE @var8 nvarchar(max);
    SELECT @var8 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksRatings]') AND [c].[name] = N'RatingDate');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [TipRanksRatings] DROP CONSTRAINT ' + @var8 + ';');
    ALTER TABLE [TipRanksRatings] ALTER COLUMN [RatingDate] date NOT NULL;
    CREATE UNIQUE INDEX [IX_TipRanksRating_Unique_Per_Stock_Date] ON [TipRanksRatings] ([StockId], [RatingDate]);
    CREATE INDEX [IX_TipRanksRatings_RatingDate] ON [TipRanksRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_TipRanksInsiderTransactions_StockId_TransactionDate] ON [TipRanksInsiderTransactions];
    DECLARE @var9 nvarchar(max);
    SELECT @var9 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksInsiderTransactions]') AND [c].[name] = N'TransactionDate');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [TipRanksInsiderTransactions] DROP CONSTRAINT ' + @var9 + ';');
    ALTER TABLE [TipRanksInsiderTransactions] ALTER COLUMN [TransactionDate] date NOT NULL;
    CREATE INDEX [IX_TipRanksInsiderTransactions_StockId_TransactionDate] ON [TipRanksInsiderTransactions] ([StockId], [TransactionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_TipRanksConsensusSnapshot_Unique_Per_Stock_Date_Series] ON [TipRanksConsensusSnapshots];
    DECLARE @var10 nvarchar(max);
    SELECT @var10 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksConsensusSnapshots]') AND [c].[name] = N'Date');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [TipRanksConsensusSnapshots] DROP CONSTRAINT ' + @var10 + ';');
    ALTER TABLE [TipRanksConsensusSnapshots] ALTER COLUMN [Date] date NOT NULL;
    CREATE UNIQUE INDEX [IX_TipRanksConsensusSnapshot_Unique_Per_Stock_Date_Series] ON [TipRanksConsensusSnapshots] ([StockId], [Date], [IsTopAnalysts]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_TipRanksAnalystRatings_StockId_RatingDate] ON [TipRanksAnalystRatings];
    DECLARE @var11 nvarchar(max);
    SELECT @var11 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksAnalystRatings]') AND [c].[name] = N'RatingDate');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [TipRanksAnalystRatings] DROP CONSTRAINT ' + @var11 + ';');
    ALTER TABLE [TipRanksAnalystRatings] ALTER COLUMN [RatingDate] date NOT NULL;
    CREATE INDEX [IX_TipRanksAnalystRatings_StockId_RatingDate] ON [TipRanksAnalystRatings] ([StockId], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_StockPrices_Date] ON [StockPrices];
    DROP INDEX [IX_StockPrices_StockId_Date] ON [StockPrices];
    DECLARE @var12 nvarchar(max);
    SELECT @var12 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockPrices]') AND [c].[name] = N'Date');
    IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [StockPrices] DROP CONSTRAINT ' + @var12 + ';');
    ALTER TABLE [StockPrices] ALTER COLUMN [Date] date NOT NULL;
    CREATE INDEX [IX_StockPrices_Date] ON [StockPrices] ([Date]);
    CREATE UNIQUE INDEX [IX_StockPrices_StockId_Date] ON [StockPrices] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    DROP INDEX [IX_FmpRating_Unique_Per_Stock_Date] ON [FmpRatings];
    DROP INDEX [IX_FmpRatings_RatingDate] ON [FmpRatings];
    DECLARE @var13 nvarchar(max);
    SELECT @var13 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[FmpRatings]') AND [c].[name] = N'RatingDate');
    IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [FmpRatings] DROP CONSTRAINT ' + @var13 + ';');
    ALTER TABLE [FmpRatings] ALTER COLUMN [RatingDate] date NOT NULL;
    CREATE UNIQUE INDEX [IX_FmpRating_Unique_Per_Stock_Date] ON [FmpRatings] ([StockId], [RatingDate]);
    CREATE INDEX [IX_FmpRatings_RatingDate] ON [FmpRatings] ([RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260414171821_DateOnly'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260414171821_DateOnly', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415094615_ScoreHistoric'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [CatalystScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415094615_ScoreHistoric'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [CompounderScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415094615_ScoreHistoric'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [MomentumProfileScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415094615_ScoreHistoric'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260415094615_ScoreHistoric', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415154837_AddFinraShortInterest'
)
BEGIN
    CREATE TABLE [FinraShortInterest] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [SettlementDate] date NOT NULL,
        [SyncDate] date NOT NULL,
        [CurrentShortPositionQuantity] bigint NULL,
        [PreviousShortPositionQuantity] bigint NULL,
        [AverageDailyVolumeQuantity] bigint NULL,
        [DaysToCoverQuantity] decimal(18,4) NULL,
        [ChangePercent] decimal(18,4) NULL,
        [MarketClassCode] nvarchar(10) NULL,
        CONSTRAINT [PK_FinraShortInterest] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FinraShortInterest_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415154837_AddFinraShortInterest'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinraShortInterest_Unique_Per_Stock_Date] ON [FinraShortInterest] ([StockId], [SettlementDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415154837_AddFinraShortInterest'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260415154837_AddFinraShortInterest', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415171138_Finra'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260415171138_Finra', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415182146_AddFinraThresholdList'
)
BEGIN
    CREATE TABLE [FinraThresholdList] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [TradeDate] date NOT NULL,
        [SyncDate] date NOT NULL,
        [RegShoThresholdFlag] nvarchar(4) NULL,
        [Rule4320Flag] nvarchar(4) NULL,
        [ThresholdListFlag] nvarchar(4) NULL,
        [MarketClassCode] nvarchar(10) NULL,
        CONSTRAINT [PK_FinraThresholdList] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FinraThresholdList_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415182146_AddFinraThresholdList'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinraThresholdList_Unique_Per_Stock_Date] ON [FinraThresholdList] ([StockId], [TradeDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415182146_AddFinraThresholdList'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260415182146_AddFinraThresholdList', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260415184414_AddThresholdListStockNavigation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260415184414_AddThresholdListStockNavigation', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416071157_TipRanksInsiderTransactionsTypeSize'
)
BEGIN
    DECLARE @var14 nvarchar(max);
    SELECT @var14 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TipRanksInsiderTransactions]') AND [c].[name] = N'TransactionType');
    IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [TipRanksInsiderTransactions] DROP CONSTRAINT ' + @var14 + ';');
    ALTER TABLE [TipRanksInsiderTransactions] ALTER COLUMN [TransactionType] nvarchar(100) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416071157_TipRanksInsiderTransactionsTypeSize'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260416071157_TipRanksInsiderTransactionsTypeSize', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260417104051_FinraShortVolumeDaily'
)
BEGIN
    CREATE TABLE [FinraShortVolumeDaily] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [TradeDate] date NOT NULL,
        [SyncDate] date NOT NULL,
        [ShortParQuantity] bigint NOT NULL,
        [TotalParQuantity] bigint NOT NULL,
        [ShortVolumeRatio] decimal(18,6) NOT NULL,
        CONSTRAINT [PK_FinraShortVolumeDaily] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FinraShortVolumeDaily_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260417104051_FinraShortVolumeDaily'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinraShortVolumeDaily_Unique_Per_Stock_Date] ON [FinraShortVolumeDaily] ([StockId], [TradeDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260417104051_FinraShortVolumeDaily'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260417104051_FinraShortVolumeDaily', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260417141910_FinraShortVolumeDailyDecimal'
)
BEGIN
    DECLARE @var15 nvarchar(max);
    SELECT @var15 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[FinraShortVolumeDaily]') AND [c].[name] = N'TotalParQuantity');
    IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [FinraShortVolumeDaily] DROP CONSTRAINT ' + @var15 + ';');
    ALTER TABLE [FinraShortVolumeDaily] ALTER COLUMN [TotalParQuantity] decimal(18,2) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260417141910_FinraShortVolumeDailyDecimal'
)
BEGIN
    DECLARE @var16 nvarchar(max);
    SELECT @var16 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[FinraShortVolumeDaily]') AND [c].[name] = N'ShortParQuantity');
    IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [FinraShortVolumeDaily] DROP CONSTRAINT ' + @var16 + ';');
    ALTER TABLE [FinraShortVolumeDaily] ALTER COLUMN [ShortParQuantity] decimal(18,2) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260417141910_FinraShortVolumeDailyDecimal'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260417141910_FinraShortVolumeDailyDecimal', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418201930_AddTechnicalCountsAndInsiderActionType'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalBuyCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418201930_AddTechnicalCountsAndInsiderActionType'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalNeutralCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418201930_AddTechnicalCountsAndInsiderActionType'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [TechnicalSellCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418201930_AddTechnicalCountsAndInsiderActionType'
)
BEGIN
    ALTER TABLE [TipRanksInsiderTransactions] ADD [ActionType] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418201930_AddTechnicalCountsAndInsiderActionType'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260418201930_AddTechnicalCountsAndInsiderActionType', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [AnalystHighPriceTarget] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [AnalystLowPriceTarget] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystBuyCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystConsensusLabel] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystHighPriceTarget] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystHoldCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystLowPriceTarget] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystPriceTarget] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystSellCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    ALTER TABLE [TipRanksRatings] ADD [BestAnalystUpsidePercent] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    CREATE TABLE [TipRanksDrugPipelineEntries] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Name] nvarchar(300) NULL,
        [Condition] nvarchar(300) NULL,
        [Stage] nvarchar(50) NOT NULL,
        [Status] nvarchar(100) NULL,
        [StudyName] nvarchar(500) NULL,
        [Date] date NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksDrugPipelineEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksDrugPipelineEntries_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    CREATE INDEX [IX_TipRanksDrugPipelineEntries_StockId] ON [TipRanksDrugPipelineEntries] ([StockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    CREATE INDEX [IX_TipRanksDrugPipelineEntry_Unique_Per_Stock_Name_Stage] ON [TipRanksDrugPipelineEntries] ([StockId], [Name], [Stage]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260419054744_AddDrugPipelineAndConsensusExtensions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260419054744_AddDrugPipelineAndConsensusExtensions', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260421100646_AddAnalystLeaderboardIndex'
)
BEGIN
    CREATE INDEX [IX_TipRanksAnalystRating_AnalystName_RatingDate] ON [TipRanksAnalystRatings] ([AnalystName], [RatingDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260421100646_AddAnalystLeaderboardIndex'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260421100646_AddAnalystLeaderboardIndex', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501140611_AddZacksEarningsExpectedAndDividendDetail'
)
BEGIN
    ALTER TABLE [ZacksSnapshots] ADD [DividendFrequency] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501140611_AddZacksEarningsExpectedAndDividendDetail'
)
BEGIN
    ALTER TABLE [ZacksSnapshots] ADD [DividendPerShare] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501140611_AddZacksEarningsExpectedAndDividendDetail'
)
BEGIN
    ALTER TABLE [ZacksSnapshots] ADD [ExDividendDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501140611_AddZacksEarningsExpectedAndDividendDetail'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260501140611_AddZacksEarningsExpectedAndDividendDetail', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE TABLE [EdgarFundamentals] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Cik] nvarchar(10) NOT NULL,
        [Concept] nvarchar(100) NOT NULL,
        [PeriodEnd] date NOT NULL,
        [PeriodStart] date NULL,
        [Value] decimal(28,4) NOT NULL,
        [FiscalYear] int NULL,
        [FiscalPeriod] nvarchar(4) NULL,
        [Form] nvarchar(10) NOT NULL,
        [SyncDate] date NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_EdgarFundamentals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_EdgarFundamentals_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE TABLE [FinvizSnapshots] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [SyncDate] date NOT NULL,
        [PeRatio] decimal(18,4) NULL,
        [ForwardPeRatio] decimal(18,4) NULL,
        [PegRatio] decimal(18,4) NULL,
        [PriceToBook] decimal(18,4) NULL,
        [PriceToSales] decimal(18,4) NULL,
        [MarketCap] decimal(28,4) NULL,
        [EpsThisYearGrowth] float NULL,
        [EpsNextYearGrowth] float NULL,
        [EpsNext5YearGrowth] float NULL,
        [EpsPast5YearGrowth] float NULL,
        [EpsYoyTtmGrowth] float NULL,
        [EpsQoqGrowth] float NULL,
        [EpsSurprisePercent] float NULL,
        [SalesYoyTtmGrowth] float NULL,
        [SalesQoqGrowth] float NULL,
        [SalesSurprisePercent] float NULL,
        [GrossMargin] float NULL,
        [OperatingMargin] float NULL,
        [ProfitMargin] float NULL,
        [ReturnOnAssets] float NULL,
        [ReturnOnEquity] float NULL,
        [ReturnOnInvestedCapital] float NULL,
        [DebtToEquity] decimal(18,4) NULL,
        [LtDebtToEquity] decimal(18,4) NULL,
        [QuickRatio] decimal(18,4) NULL,
        [CurrentRatio] decimal(18,4) NULL,
        [DividendYieldTtm] float NULL,
        [PayoutRatio] float NULL,
        [AnalystRecommendation] float NULL,
        [AnalystTargetPrice] decimal(18,4) NULL,
        [ShortFloat] float NULL,
        [ShortRatio] float NULL,
        [ShortInterest] bigint NULL,
        [InsiderOwnership] float NULL,
        [InstitutionalOwnership] float NULL,
        [InsiderTransaction] float NULL,
        [Beta] float NULL,
        [Atr14] decimal(18,4) NULL,
        [Rsi14] float NULL,
        [Sma20Distance] float NULL,
        [Sma50Distance] float NULL,
        [Sma200Distance] float NULL,
        [Price] decimal(18,4) NULL,
        [ChangePercent] float NULL,
        [Volume] bigint NULL,
        [AverageVolume] bigint NULL,
        [RelativeVolume] float NULL,
        [FiftyTwoWeekHigh] decimal(18,4) NULL,
        [FiftyTwoWeekLow] decimal(18,4) NULL,
        [FiftyTwoWeekHighDistance] float NULL,
        [FiftyTwoWeekLowDistance] float NULL,
        [PerfWeek] float NULL,
        [PerfMonth] float NULL,
        [PerfQuarter] float NULL,
        [PerfHalfYear] float NULL,
        [PerfYtd] float NULL,
        [PerfYear] float NULL,
        [Perf3Year] float NULL,
        [Perf5Year] float NULL,
        [EarningsDate] nvarchar(30) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_FinvizSnapshots] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FinvizSnapshots_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EdgarFundamental_Unique_Per_Fact] ON [EdgarFundamentals] ([StockId], [Concept], [PeriodEnd], [Form]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE INDEX [IX_EdgarFundamentals_StockId_Concept_PeriodEnd] ON [EdgarFundamentals] ([StockId], [Concept], [PeriodEnd]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE INDEX [IX_EdgarFundamentals_SyncDate] ON [EdgarFundamentals] ([SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinvizSnapshot_Unique_Per_Stock_Date] ON [FinvizSnapshots] ([StockId], [SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE INDEX [IX_FinvizSnapshots_AnalystRecommendation] ON [FinvizSnapshots] ([AnalystRecommendation]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE INDEX [IX_FinvizSnapshots_Rsi14] ON [FinvizSnapshots] ([Rsi14]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    CREATE INDEX [IX_FinvizSnapshots_SyncDate] ON [FinvizSnapshots] ([SyncDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501172944_AddEdgarAndFinvizEntities'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260501172944_AddEdgarAndFinvizEntities', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [CompoundingQualityScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [ConvictionScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [CreatedAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [DataCoverage] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [EstimateEngineScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [QualityScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [Rank] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [SmartMoneyScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [UniverseSize] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [ValueCatalystScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    CREATE INDEX [IX_StockScoreHistory_OverallScore] ON [StockScoreHistory] ([OverallScore]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502054627_AlignStockScoreHistoryToRing'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260502054627_AlignStockScoreHistoryToRing', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502055928_AddEntryScoreToStockTransaction'
)
BEGIN
    ALTER TABLE [StockTransactions] ADD [EntryOverallScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502055928_AddEntryScoreToStockTransaction'
)
BEGIN
    ALTER TABLE [StockTransactions] ADD [EntryRank] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502055928_AddEntryScoreToStockTransaction'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260502055928_AddEntryScoreToStockTransaction', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502200829_AddProviderAvailabilityLastSyncedAt'
)
BEGIN
    ALTER TABLE [StockProviderAvailabilities] ADD [LastSyncedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260502200829_AddProviderAvailabilityLastSyncedAt'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260502200829_AddProviderAvailabilityLastSyncedAt', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503182048_AddFoundationOpportunityScores'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [FoundationScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503182048_AddFoundationOpportunityScores'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [OpportunityScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260503182048_AddFoundationOpportunityScores'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260503182048_AddFoundationOpportunityScores', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var17 nvarchar(max);
    SELECT @var17 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'CatalystScore');
    IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var17 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [CatalystScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var18 nvarchar(max);
    SELECT @var18 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'CompounderScore');
    IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var18 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [CompounderScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var19 nvarchar(max);
    SELECT @var19 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'CompoundingQualityScore');
    IF @var19 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var19 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [CompoundingQualityScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var20 nvarchar(max);
    SELECT @var20 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'ConvictionScore');
    IF @var20 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var20 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [ConvictionScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var21 nvarchar(max);
    SELECT @var21 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'DataCoverage');
    IF @var21 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var21 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [DataCoverage];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var22 nvarchar(max);
    SELECT @var22 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'EstimateEngineScore');
    IF @var22 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var22 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [EstimateEngineScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var23 nvarchar(max);
    SELECT @var23 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'MomentumProfileScore');
    IF @var23 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var23 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [MomentumProfileScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var24 nvarchar(max);
    SELECT @var24 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'QualityScore');
    IF @var24 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var24 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [QualityScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var25 nvarchar(max);
    SELECT @var25 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'Rank');
    IF @var25 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var25 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [Rank];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var26 nvarchar(max);
    SELECT @var26 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'SmartMoneyScore');
    IF @var26 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var26 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [SmartMoneyScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var27 nvarchar(max);
    SELECT @var27 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'UniverseSize');
    IF @var27 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var27 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [UniverseSize];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    DECLARE @var28 nvarchar(max);
    SELECT @var28 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'ValueCatalystScore');
    IF @var28 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var28 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [ValueCatalystScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260504134032_CleanupStockScoreHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260504134032_CleanupStockScoreHistory', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [CompetitivePositionScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [ConvictionScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [EarningsProofScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [EnvironmentScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [EnvironmentVelocity] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [EstimateRevisionsScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [FinancialHealthScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [FoundationVelocity] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [FourPillarFoundationScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [FreshCatalystsScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [InstitutionalRecognitionScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [PriceLagDetectionScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [ProfitabilityScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [QuarterlyMomentumScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [RiskLevelScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [SentimentShiftScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [SmartMoneyPositioningScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TimingScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TimingVelocity] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TrajectoryScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TrajectoryVelocity] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TrendHealthScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [VolumeDynamicsScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260507041611_FourPillarHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260507041611_FourPillarHistory', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508110920_DropFmpAndYahooRatings'
)
BEGIN
    DROP TABLE [FmpRatings];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508110920_DropFmpAndYahooRatings'
)
BEGIN
    DROP TABLE [YahooRatings];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508110920_DropFmpAndYahooRatings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260508110920_DropFmpAndYahooRatings', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DROP INDEX [IX_StockScoreHistory_OverallScore] ON [StockScoreHistory];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DECLARE @var29 nvarchar(max);
    SELECT @var29 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'FoundationScore');
    IF @var29 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var29 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [FoundationScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DECLARE @var30 nvarchar(max);
    SELECT @var30 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'FundamentalScore');
    IF @var30 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var30 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [FundamentalScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DECLARE @var31 nvarchar(max);
    SELECT @var31 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'GrowthScore');
    IF @var31 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var31 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [GrowthScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DECLARE @var32 nvarchar(max);
    SELECT @var32 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'MomentumScore');
    IF @var32 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var32 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [MomentumScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DECLARE @var33 nvarchar(max);
    SELECT @var33 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'OpportunityScore');
    IF @var33 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var33 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [OpportunityScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    DECLARE @var34 nvarchar(max);
    SELECT @var34 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'OverallScore');
    IF @var34 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var34 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [OverallScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    CREATE INDEX [IX_StockScoreHistory_ConvictionScore] ON [StockScoreHistory] ([ConvictionScore]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260508132228_DropLegacyScoreHistoryColumns'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260508132228_DropLegacyScoreHistoryColumns', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260510101743_AddTechnicalConfirmationScore'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TechnicalConfirmationScore] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260510101743_AddTechnicalConfirmationScore'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260510101743_AddTechnicalConfirmationScore', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[FourPillarFoundationScore]', N'FoundationScore', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var35 nvarchar(max);
    SELECT @var35 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'CompetitivePositionScore');
    IF @var35 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var35 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [CompetitivePositionScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var36 nvarchar(max);
    SELECT @var36 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'EarningsProofScore');
    IF @var36 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var36 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [EarningsProofScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var37 nvarchar(max);
    SELECT @var37 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'EstimateRevisionsScore');
    IF @var37 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var37 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [EstimateRevisionsScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var38 nvarchar(max);
    SELECT @var38 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'FinancialHealthScore');
    IF @var38 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var38 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [FinancialHealthScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var39 nvarchar(max);
    SELECT @var39 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'FreshCatalystsScore');
    IF @var39 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var39 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [FreshCatalystsScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var40 nvarchar(max);
    SELECT @var40 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'InstitutionalRecognitionScore');
    IF @var40 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var40 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [InstitutionalRecognitionScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var41 nvarchar(max);
    SELECT @var41 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'PriceLagDetectionScore');
    IF @var41 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var41 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [PriceLagDetectionScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var42 nvarchar(max);
    SELECT @var42 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'ProfitabilityScore');
    IF @var42 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var42 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [ProfitabilityScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var43 nvarchar(max);
    SELECT @var43 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'QuarterlyMomentumScore');
    IF @var43 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var43 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [QuarterlyMomentumScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var44 nvarchar(max);
    SELECT @var44 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'RiskLevelScore');
    IF @var44 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var44 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [RiskLevelScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var45 nvarchar(max);
    SELECT @var45 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'SentimentShiftScore');
    IF @var45 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var45 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [SentimentShiftScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var46 nvarchar(max);
    SELECT @var46 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'SmartMoneyPositioningScore');
    IF @var46 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var46 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [SmartMoneyPositioningScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var47 nvarchar(max);
    SELECT @var47 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'TechnicalConfirmationScore');
    IF @var47 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var47 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [TechnicalConfirmationScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var48 nvarchar(max);
    SELECT @var48 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'TrendHealthScore');
    IF @var48 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var48 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [TrendHealthScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    DECLARE @var49 nvarchar(max);
    SELECT @var49 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockScoreHistory]') AND [c].[name] = N'VolumeDynamicsScore');
    IF @var49 IS NOT NULL EXEC(N'ALTER TABLE [StockScoreHistory] DROP CONSTRAINT ' + @var49 + ';');
    ALTER TABLE [StockScoreHistory] DROP COLUMN [VolumeDynamicsScore];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [FoundationBreakdown] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TrajectoryBreakdown] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [TimingBreakdown] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    ALTER TABLE [StockScoreHistory] ADD [EnvironmentBreakdown] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511152738_CleanupScoreHistorySchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260511152738_CleanupScoreHistorySchema', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513192354_AddConsensusStrongBuyStrongSell'
)
BEGIN
    DELETE FROM [TipRanksConsensusSnapshots];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513192354_AddConsensusStrongBuyStrongSell'
)
BEGIN
    ALTER TABLE [TipRanksConsensusSnapshots] ADD [StrongBuyCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513192354_AddConsensusStrongBuyStrongSell'
)
BEGIN
    ALTER TABLE [TipRanksConsensusSnapshots] ADD [StrongSellCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513192354_AddConsensusStrongBuyStrongSell'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260513192354_AddConsensusStrongBuyStrongSell', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513193358_AddTipRanksInsiderMonthlySummary'
)
BEGIN
    CREATE TABLE [TipRanksInsiderMonthlySummaries] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] date NOT NULL,
        [BuyCount] int NOT NULL,
        [SellCount] int NOT NULL,
        [BuyAmount] bigint NOT NULL,
        [SellAmount] bigint NOT NULL,
        [InformativeBuyCount] int NOT NULL,
        [InformativeSellCount] int NOT NULL,
        [InformativeBuyAmount] bigint NOT NULL,
        [InformativeSellAmount] bigint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksInsiderMonthlySummaries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksInsiderMonthlySummaries_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513193358_AddTipRanksInsiderMonthlySummary'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksInsiderMonthlySummaries_StockId_Date] ON [TipRanksInsiderMonthlySummaries] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513193358_AddTipRanksInsiderMonthlySummary'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260513193358_AddTipRanksInsiderMonthlySummary', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513200508_AddTipRanksKpi'
)
BEGIN
    CREATE TABLE [TipRanksKpis] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [KpiGroup] nvarchar(200) NOT NULL,
        [MetricName] nvarchar(200) NOT NULL,
        [DataType] nvarchar(50) NULL,
        [Date] date NOT NULL,
        [Value] decimal(24,4) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksKpis] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksKpis_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513200508_AddTipRanksKpi'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksKpis_StockId_Group_Metric_Date] ON [TipRanksKpis] ([StockId], [KpiGroup], [MetricName], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513200508_AddTipRanksKpi'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260513200508_AddTipRanksKpi', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE TABLE [TipRanksBloggerPosts] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [ExternalId] nvarchar(100) NULL,
        [Date] date NOT NULL,
        [Position] nvarchar(20) NOT NULL,
        [Action] nvarchar(50) NULL,
        [BloggerName] nvarchar(200) NULL,
        [BloggerFirm] nvarchar(200) NULL,
        [BloggerRank] int NULL,
        [BloggerSuccessRate] float NULL,
        [BloggerAvgReturn] float NULL,
        [ArticleUrl] nvarchar(1000) NULL,
        [ArticleSite] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksBloggerPosts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksBloggerPosts_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE TABLE [TipRanksBuybacks] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] date NOT NULL,
        [Value] decimal(24,4) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksBuybacks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksBuybacks_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE TABLE [TipRanksMediaCoverages] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [Date] date NOT NULL,
        [BuyCount] int NOT NULL,
        [NeutralCount] int NOT NULL,
        [SellCount] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksMediaCoverages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksMediaCoverages_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE INDEX [IX_TipRanksBloggerPosts_ExternalId] ON [TipRanksBloggerPosts] ([ExternalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE INDEX [IX_TipRanksBloggerPosts_StockId_Date] ON [TipRanksBloggerPosts] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksBuybacks_StockId_Date] ON [TipRanksBuybacks] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksMediaCoverages_StockId_Date] ON [TipRanksMediaCoverages] ([StockId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513201938_AddBuybacksBloggerPostsMediaCoverage'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260513201938_AddBuybacksBloggerPostsMediaCoverage', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513202914_AddTipRanksQuarterlyRatios'
)
BEGIN
    CREATE TABLE [TipRanksQuarterlyRatios] (
        [Id] bigint NOT NULL IDENTITY,
        [StockId] int NOT NULL,
        [FiscalYear] int NOT NULL,
        [FiscalPeriod] int NOT NULL,
        [Date] date NOT NULL,
        [GrossProfitMargin] float NULL,
        [OperatingProfitMargin] float NULL,
        [NetProfitMargin] float NULL,
        [EbitdaMargin] float NULL,
        [EbitMargin] float NULL,
        [ReturnOnEquity] float NULL,
        [ReturnOnAssets] float NULL,
        [ReturnOnInvestedCapital] float NULL,
        [ReturnOnCapitalEmployed] float NULL,
        [ReturnOnTangibleAssets] float NULL,
        [FreeCashFlowPerShare] float NULL,
        [OperatingCashFlowPerShare] float NULL,
        [FreeCashFlowYield] float NULL,
        [IncomeQuality] float NULL,
        [FreeCashFlowOperatingCashFlowRatio] float NULL,
        [DebtToEquityRatio] float NULL,
        [DebtToAssetsRatio] float NULL,
        [CurrentRatio] float NULL,
        [QuickRatio] float NULL,
        [InterestCoverageRatio] float NULL,
        [NetDebtToEbitda] float NULL,
        [AssetTurnover] float NULL,
        [ReceivablesTurnover] float NULL,
        [InventoryTurnover] float NULL,
        [CashConversionCycle] float NULL,
        [PriceToEarningsRatio] float NULL,
        [PriceToSalesRatio] float NULL,
        [PriceToBookRatio] float NULL,
        [PriceToFreeCashFlowRatio] float NULL,
        [EvToEbitda] float NULL,
        [EvToSales] float NULL,
        [EarningsYield] float NULL,
        [RevenuePerShare] float NULL,
        [NetIncomePerShare] float NULL,
        [ShareholdersEquityPerShare] float NULL,
        [TangibleBookValuePerShare] float NULL,
        [ResearchAndDevelopmentToRevenue] float NULL,
        [StockBasedCompensationToRevenue] float NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TipRanksQuarterlyRatios] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TipRanksQuarterlyRatios_Stocks_StockId] FOREIGN KEY ([StockId]) REFERENCES [Stocks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513202914_AddTipRanksQuarterlyRatios'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TipRanksQuarterlyRatios_StockId_FY_FP] ON [TipRanksQuarterlyRatios] ([StockId], [FiscalYear], [FiscalPeriod]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260513202914_AddTipRanksQuarterlyRatios'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260513202914_AddTipRanksQuarterlyRatios', N'10.0.5');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_StockScoreHistory_ConvictionScore' AND object_id = OBJECT_ID('StockScoreHistory'))
        DROP INDEX [IX_StockScoreHistory_ConvictionScore] ON [StockScoreHistory];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[TrajectoryScore]', N'CurrentSignalScore', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[TrajectoryBreakdown]', N'CurrentSignalBreakdown', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[TrajectoryVelocity]', N'CurrentSignalVelocity', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[TimingScore]', N'SignalMomentumScore', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[TimingBreakdown]', N'SignalMomentumBreakdown', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[TimingVelocity]', N'SignalMomentumVelocity', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[EnvironmentScore]', N'RelativePositioningScore', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[EnvironmentBreakdown]', N'RelativePositioningBreakdown', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[EnvironmentVelocity]', N'RelativePositioningVelocity', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    EXEC sp_rename N'[StockScoreHistory].[ConvictionScore]', N'FinalScore', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    CREATE INDEX [IX_StockScoreHistory_FinalScore] ON [StockScoreHistory] ([FinalScore]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260515121739_RenameScoreHistoryToV2Pillars'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260515121739_RenameScoreHistoryToV2Pillars', N'10.0.5');
END;

COMMIT;
GO

