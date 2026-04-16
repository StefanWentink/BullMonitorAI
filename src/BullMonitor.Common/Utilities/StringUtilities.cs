namespace BullMonitor.Common.Utilities
{
    public static class StringUtilities
    {
        public static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= maxLength
                ? value
                : value.Substring(0, maxLength);
        }
    }
}
