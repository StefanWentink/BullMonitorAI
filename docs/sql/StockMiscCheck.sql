SELECT [s].[Id], [s].[CreatedAt], [s].[CurrencyId], [s].[Description], [s].[IndustryId], [s].[IsActive], [s].[Isin], [s].[Name], [s].[StockMarketId], [s].[Symbol], [s].[UpdatedAt], [i].[Id], [i].[Code], [i].[CreatedAt], [i].[Description], [i].[DisplayOrder], [i].[IsActive], [i].[Name], [i].[SectorId], [s0].[Id], [s0].[Code], [s0].[CreatedAt], [s0].[Description], [s0].[DisplayOrder], [s0].[IsActive], [s0].[Name], [s1].[Id], [s1].[Code], [s1].[Country], [s1].[CreatedAt], [s1].[DefaultCurrencyId], [s1].[Description], [s1].[IsActive], [s1].[Name], [s1].[TimeZone], [c].[Id], [c].[Code], [c].[CreatedAt], [c].[DecimalPlaces], [c].[IsActive], [c].[Name], [c].[Symbol]
FROM [Stocks] AS [s]
INNER JOIN [Industries] AS [i] ON [s].[IndustryId] = [i].[Id]
INNER JOIN [Sectors] AS [s0] ON [i].[SectorId] = [s0].[Id]
INNER JOIN [StockMarkets] AS [s1] ON [s].[StockMarketId] = [s1].[Id]
INNER JOIN [Currencies] AS [c] ON [s].[CurrencyId] = [c].[Id]
WHERE [s].[IsActive] = CAST(1 AS bit)
AND [S].ID = 19512 -- DAVE
ORDER BY [s].[Id], [i].[Id], [s0].[Id], [s1].[Id], [c].[Id]

declare @symbol1 As nvarchar(max) = 'DAVE';
declare @symbol2 As nvarchar(max) = 'MU';
declare @symbol3 As nvarchar(max) = 'MSFT';

SELECT *
  FROM [BullMonitor].[dbo].[StockScoreHistory]
  Where StockId in (Select Id from Stocks where
	Symbol = @symbol1
	OR Symbol = @symbol2
	OR Symbol = @symbol3)
  Order by StockId, SnapshotDate desc

--Select * from FinraShortInterest
--Where StockId in (Select Id from Stocks where
--	Symbol = @symbol1
--	OR Symbol = @symbol2
--	OR Symbol = @symbol3)
--  Order by StockId, SettlementDate desc

SELECT *
FROM [BullMonitor].[dbo].[StockPrices]
  WHere [Date] >= '2026-05-01'
  AND StockId in (Select Id from Stocks where
	Symbol = @symbol1
	OR Symbol = @symbol2
	OR Symbol = @symbol3)
  Order by StockId, [Date] desc

  Select *
  FROM [BullMonitor].[dbo].[StockPrices]
  Where [Volume] = [High]
  --And [High] = [Low]
  And [Volume] != 0
  And [Date] >= '2026-04-01'

  Select * from Stocks where
	Symbol = @symbol1
	OR Symbol = @symbol2
	OR Symbol = @symbol3


--Delete
--FROM [BullMonitor].[dbo].[StockPrices]
--  WHere [Date] >= '2026-05-01'