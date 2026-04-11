-- ============================================================
-- Import ECB daily USD/EUR exchange rates from usd.xml
-- Source: docs\stocks\usd.xml (ECB SDMX-Compact format)
--
-- The file contains one <Obs> per trading day going back to 1999-01-04.
--
-- OBS_VALUE = number of USD you receive for 1 EUR
--   → stored as EurToUsd
--   → UsdToEur = ROUND(1 / OBS_VALUE, 6)
--
-- Requirements
--   • The SQL Server service account must have READ access to the file path below.
--   • Your login needs ADMINISTER BULK OPERATIONS or sysadmin.
--   • If those rights are unavailable, use Import-ExchangeRates.ps1 instead.
--
-- Safe to run multiple times — existing dates are skipped via NOT EXISTS.
-- ============================================================

USE BullMonitor;
GO

-- ── 1. Load XML from disk ─────────────────────────────────────────────────────
DECLARE @xml XML;

SELECT @xml = BulkColumn
FROM OPENROWSET(
    BULK N'D:\repos\BullMonitor\repo1\docs\stocks\usd.xml',
    SINGLE_BLOB) AS src;

-- ── 2. Parse and insert ───────────────────────────────────────────────────────
--  Namespace prefixes used in this file:
--    msg = CompactData root  (SDMX message schema)
--    ecb = DataSet / Series / Obs  (ECB exchange-rate vocabulary)

;WITH XMLNAMESPACES (
    'http://www.SDMX.org/resources/SDMXML/schemas/v2_0/message' AS msg,
    'http://www.ecb.europa.eu/vocabulary/stats/exr/1'            AS ecb
),
parsed AS (
    SELECT
        CAST(obs.value('@TIME_PERIOD', 'varchar(10)')  AS date)          AS [Date],
        CAST(obs.value('@OBS_VALUE',   'varchar(20)')  AS decimal(18,6)) AS EurToUsd
    FROM @xml.nodes('/msg:CompactData/ecb:DataSet/ecb:Series/ecb:Obs') AS t(obs)
    WHERE obs.value('@OBS_STATUS', 'varchar(1)') = 'A'   -- skip revised/missing values
)
INSERT INTO ExchangeRateHistory ([Date], UsdToEur, EurToUsd, CreatedAt)
SELECT
    p.[Date],
    CAST(ROUND(1.0 / p.EurToUsd, 6) AS decimal(18,6))  AS UsdToEur,
    p.EurToUsd,
    GETUTCDATE()
FROM parsed p
WHERE NOT EXISTS (
    SELECT 1
    FROM ExchangeRateHistory e
    WHERE e.[Date] = p.[Date]
);

SELECT @@ROWCOUNT AS RowsInserted;
