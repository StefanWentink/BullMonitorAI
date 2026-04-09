namespace BullMonitor.Mine.Abstractions.Interfaces
{
    public interface IExternalDataProviderOptions
    {
        /// <summary>
        /// Maximum requests per minute. Keep conservative to avoid 429s on the public endpoint.
        /// </summary>
        int MaxRequestsPerMinute { get; }

        /// <summary>Timeout for HTTP requests in seconds.</summary>
        int TimeoutSeconds { get; set; }

        /// <summary>Enable exponential-backoff retry on transient failures.</summary>
        bool EnableRetry { get; }

        /// <summary>Maximum number of retry attempts.</summary>
        int MaxRetryAttempts { get; }

        public void Validate();
    }
}
