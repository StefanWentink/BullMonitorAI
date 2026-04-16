

Select Count(*)
from Stocks S
where S.IsActive = 1 
And S.Id not in (Select StockId from StockProviderAvailabilities where ProviderName = 'ZacksRank' And IsKnown = 0)

Select *
from Stocks S
where S.IsActive = 1 
And S.Id not in (Select StockId from StockProviderAvailabilities where ProviderName = 'ZacksRank' And IsKnown = 0)
and S.Id not in (Select StockId from [ZacksSnapshots] where SyncDate = CONVERT(date, GETDATE()))


Select Count(*)
from Stocks S
where S.IsActive = 1 
And S.Id not in (Select StockId from StockProviderAvailabilities where ProviderName = 'TipRanks' And IsKnown = 0)

Select *
from Stocks S
where S.IsActive = 1 
And S.Id not in (Select StockId from StockProviderAvailabilities where ProviderName = 'TipRanks' And IsKnown = 0)
and S.Id not in (Select StockId from [TipRanksRatings] where RatingDate = CONVERT(date, GETDATE()))
