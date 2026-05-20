-- Deduplicate TipRanksAnalystRatings table.
-- Keeps only the FIRST inserted row (lowest Id) per (StockId, AnalystName, Date, NewRating) group.
-- Run this once to clean existing duplicates.

;WITH Duplicates AS (
    SELECT Id,
           ROW_NUMBER() OVER (
               PARTITION BY StockId, AnalystName, [RatingDate], NewRating
               ORDER BY CreatedAt DESC  -- keep the earliest insert
           ) AS RowNum
    FROM TipRanksAnalystRatings
    WHERE AnalystName IS NOT NULL
)
DELETE FROM Duplicates
WHERE RowNum > 1;

-- Report how many rows remain
SELECT COUNT(*) AS RemainingRows FROM TipRanksAnalystRatings;
