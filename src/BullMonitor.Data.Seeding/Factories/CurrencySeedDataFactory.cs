using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Seeding.Interfaces;
using BullMonitor.Data.Seeding.SeedData;

namespace BullMonitor.Data.Seeding.Factories;

/// <summary>
/// Factory for creating Currency seed data
/// </summary>
public sealed class CurrencySeedDataFactory : ISeedDataFactory<Currency>
{
    public Task<List<Currency>> Create(CancellationToken cancellationToken)
    {
        var seedData = new[]
        {
            ("USD", "US Dollar", "$", 2),
            ("EUR", "Euro", "€", 2),
            ("GBP", "British Pound", "£", 2),
            ("JPY", "Japanese Yen", "¥", 0),
            ("CHF", "Swiss Franc", "CHF", 2),
            ("CAD", "Canadian Dollar", "C$", 2),
            ("AUD", "Australian Dollar", "A$", 2),
            ("CNY", "Chinese Yuan", "¥", 2),
            ("HKD", "Hong Kong Dollar", "HK$", 2),
            ("SEK", "Swedish Krona", "kr", 2),
            ("NOK", "Norwegian Krone", "kr", 2),
            ("DKK", "Danish Krone", "kr", 2)
        };

        var currencies = seedData
            .Select(data => new Currency
            {
                Code = data.Item1,
                Name = data.Item2,
                Symbol = data.Item3,
                DecimalPlaces = data.Item4,
                IsActive = true
            })
            .ToList();

        return Task.FromResult(currencies);
    }
}

