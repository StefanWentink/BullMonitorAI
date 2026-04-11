-- ============================================================
-- ONE-TIME FIX: divide all MacroIndicator values by 100
--
-- Root cause: FredProvider used double.Parse() without CultureInfo.InvariantCulture.
-- On a machine whose locale uses "." as the thousands-group separator (e.g. Dutch,
-- German, Belgian), the FRED string values were misread:
--
--   "0.51"  → 51      (yield curve spread in %)
--   "3.64"  → 364     (Fed Funds Rate in %)
--   "21.04" → 2104    (VIX index)
--
-- The code is now fixed. Run this script ONCE to correct the existing rows,
-- then trigger a macro sync (Sync → Macro on the dashboard) to fetch fresh values.
-- ============================================================

USE BullMonitor;
GO

BEGIN TRANSACTION;

    UPDATE MacroIndicators
    SET    Value = Value / 100.0
    WHERE  Value IS NOT NULL;

    SELECT @@ROWCOUNT AS RowsUpdated;

    -- Verify a sample before committing
    SELECT TOP 20 SeriesId, [Date], Value AS CorrectedValue
    FROM   MacroIndicators
    ORDER  BY SeriesId, [Date] DESC;

COMMIT;


