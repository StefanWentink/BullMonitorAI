using System.Globalization;

namespace SignalForge.Infrastructure.Finra;

internal static class DailyShortSaleVolumeParser
{
    private const string Header = "Date|Symbol|ShortVolume|ShortExemptVolume|TotalVolume|Market";
    private const decimal MaximumStoredVolume = 9999999999999999999999.999999m;
    private const int StoredFractionalDigits = 6;

    internal static IReadOnlyList<DailyShortSaleVolume> Parse(
        TextReader reader,
        DateOnly expectedTradeDate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.Equals(reader.ReadLine(), Header, StringComparison.Ordinal))
        {
            throw new FormatException("The FINRA file header does not match the expected layout.");
        }

        var records = new List<DailyShortSaleVolume>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!line.Contains('|', StringComparison.Ordinal))
            {
                ValidateTrailer(reader, line, records.Count);
                return records.AsReadOnly();
            }

            records.Add(ParseRecord(line, expectedTradeDate, records.Count + 2));
        }

        throw new FormatException("The FINRA file is missing its record-count trailer.");
    }

    private static DailyShortSaleVolume ParseRecord(string line, DateOnly expectedTradeDate, int lineNumber)
    {
        var fields = line.Split('|');
        if (fields.Length != 6 ||
            !DateOnly.TryParseExact(fields[0], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tradeDate) ||
            tradeDate != expectedTradeDate ||
            string.IsNullOrWhiteSpace(fields[1]) ||
            string.IsNullOrWhiteSpace(fields[5]) ||
            !TryParseVolume(fields[2], out var shortVolume) ||
            !TryParseVolume(fields[3], out var shortExemptVolume) ||
            !TryParseVolume(fields[4], out var totalVolume))
        {
            throw new FormatException($"Invalid FINRA record on line {lineNumber} for expected trade date {expectedTradeDate:yyyy-MM-dd}.");
        }

        return new DailyShortSaleVolume(tradeDate, fields[1], shortVolume, shortExemptVolume, totalVolume, fields[5]);
    }

    private static bool TryParseVolume(string value, out decimal volume)
    {
        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out volume) ||
            volume < 0 || volume > MaximumStoredVolume)
        {
            return false;
        }

        var separator = value.IndexOf('.', StringComparison.Ordinal);
        return separator < 0 || value.AsSpan(separator + 1).TrimEnd('0').Length <= StoredFractionalDigits;
    }

    private static void ValidateTrailer(TextReader reader, string trailer, int recordCount)
    {
        if (!int.TryParse(trailer, NumberStyles.None, CultureInfo.InvariantCulture, out var declaredCount) ||
            declaredCount != recordCount || reader.ReadLine() is not null)
        {
            throw new FormatException($"Invalid FINRA file trailer; expected {recordCount} records and no subsequent lines.");
        }
    }
}
