using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Expressions;

/// <summary>
/// Reusable EF Core-compatible predicate expressions for stock entities.
/// Use these in <c>.Where()</c> calls on <see cref="IQueryable{T}"/> and in
/// EF Core filtered <c>.Include(s => s.Collection.Where(…))</c> clauses.
/// </summary>
public static class StockExpressionFilters
{
    /// <summary>
    /// Excludes terminated, discontinued and inactive pipeline entries.
    /// Matches any entry whose <c>Status</c> is not "terminated" or "discontinued"
    /// and whose <c>Stage</c> is not "discontinued".
    /// </summary>
    public static Expression<Func<TipRanksDrugPipelineEntry, bool>> IsActivePipeline =>
        p => p.Status != "terminated" && p.Status != "discontinued"
          && p.Stage != "discontinued";
}
