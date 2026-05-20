using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Extensions;

/// <summary>
/// Provides optimized <c>Contains</c> expression builders for EF Core queries.
/// <para>
/// For lists ≤ 2100 items, generates a parameterized <c>List&lt;T&gt;.Contains()</c> call.
/// For larger lists, wraps in <c>EF.Constant()</c> to avoid OpenJson overhead on repeated complex queries.
/// </para>
/// </summary>
public static class ConstantContainsExtensions
{
    private static readonly ConcurrentDictionary<string, MethodInfo> ContainsMethodCache = new();
    private static readonly ConcurrentDictionary<string, MethodInfo> EqualsMethodCache = new();

    private static MethodInfo GetContainsMethodInfo<TValue>()
    {
        var key = typeof(TValue).FullName ?? nameof(TValue);
        return ContainsMethodCache.GetOrAdd(key, _ =>
            typeof(List<TValue>).GetMethod("Contains", [typeof(TValue)])!);
    }

    private static MethodInfo GetEqualsMethodInfo<TValue>()
    {
        var key = typeof(TValue).FullName ?? nameof(TValue);
        return EqualsMethodCache.GetOrAdd(key, _ =>
            typeof(TValue).GetMethod("Equals", [typeof(TValue)])!);
    }

    /// <summary>
    /// Creates a <c>.Contains()</c> expression from a collection, selecting the optimal strategy based on list size.
    /// </summary>
    public static Expression<Func<T, bool>> ConstantContains<T, TValue>(
        this IEnumerable<TValue> list,
        Expression<Func<T, TValue>> propertySelector)
        where T : class
        where TValue : IComparable, IConvertible, IComparable<TValue>, IEquatable<TValue>
        => propertySelector.ConstantContains(list);

    /// <summary>
    /// Creates a <c>.Contains()</c> expression optimized for EF Core query translation.
    /// <para>
    /// ≤ 2100 items: uses <c>Expression.Constant</c> (SQL Server parameterized IN list).<br/>
    /// &gt; 2100 items: uses <c>EF.Constant</c> to prevent OpenJson on complex queries.
    /// </para>
    /// </summary>
    public static Expression<Func<T, bool>> ConstantContains<T, TValue>(
        this Expression<Func<T, TValue>> propertySelector,
        IEnumerable<TValue> list)
        where T : class
        where TValue : IComparable, IConvertible, IComparable<TValue>, IEquatable<TValue>
    {
        ArgumentNullException.ThrowIfNull(propertySelector);
        ArgumentNullException.ThrowIfNull(list);

        var distinctList = list.Distinct().ToList();

        if (distinctList.Count == 0)
            return _ => false;

        var parameter = propertySelector.Parameters[0];
        var property = propertySelector.Body;

        if (distinctList.Count == 1)
        {
            var equalsMethod = GetEqualsMethodInfo<TValue>();
            var singleExpression = Expression.Constant(distinctList.Single(), typeof(TValue));
            var equalsBody = Expression.Call(singleExpression, equalsMethod!, property);
            return Expression.Lambda<Func<T, bool>>(equalsBody, parameter);
        }

        var containsMethod = GetContainsMethodInfo<TValue>();

        Expression collectionExpression;
        if (distinctList.Count <= 2100)
        {
            collectionExpression = Expression.Constant(distinctList, typeof(List<TValue>));
        }
        else
        {
            // For large lists, use EF.Constant to avoid OpenJson overhead on complex queries
            collectionExpression = Expression.Call(
                typeof(Microsoft.EntityFrameworkCore.EF),
                nameof(Microsoft.EntityFrameworkCore.EF.Constant),
                [typeof(List<TValue>)],
                Expression.Constant(distinctList, typeof(List<TValue>)));
        }

        var containsBody = Expression.Call(collectionExpression, containsMethod!, property);
        return Expression.Lambda<Func<T, bool>>(containsBody, parameter);
    }
}
