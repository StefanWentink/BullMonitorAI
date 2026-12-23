using Microsoft.EntityFrameworkCore;
using SignalForge.Infrastructure.Persistence;

namespace SignalForge.Infrastructure.Finra;

internal interface IFinraImportedDateReader
{
    Task<IReadOnlyList<DateOnly>> GetAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken);
}

internal sealed class FinraImportedDateReader(IDbContextFactory<SignalForgeDbContext> ContextFactory) : IFinraImportedDateReader
{
    public async Task<IReadOnlyList<DateOnly>> GetAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.FinraFiles.AsNoTracking()
            .Where(file => file.TradeDate >= fromDate && file.TradeDate <= toDate)
            .Select(file => file.TradeDate)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
