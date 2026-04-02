namespace BullMonitor.Common.Utilities
{
    public static class TickerSymbolUtilities
    {
        public static bool IsValidUrlTicker(string value)
            => !IsInvalidUrlTicker(value);

        public static bool IsInvalidUrlTicker(string value)
        {
            return value.Contains('/')
                || value.Contains(' ')
                || value.Contains('^');
        }

        public static string CleanUrlTicker(string value)
            => Uri.EscapeDataString(value).ToUpperInvariant();
    }
}
