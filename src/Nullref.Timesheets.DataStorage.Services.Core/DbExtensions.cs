using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core;

public static class DbExtensions
{
    /// <summary>
    /// Case-insensitive "contains" for one or more search words, each of which must match at least one of the string columns.
    /// </summary>
    /// <remarks>
    /// Extended for words and for the in-memory provider the tests use. Postgres refuses
    /// <c>ILIKE</c> against columns using the nondeterministic ICU collation (<c>0A000</c>), so on a relational provider each column is
    /// re-collated to <c>C</c> for the comparison. The call is built as an expression tree because EF Core can translate
    /// <c>EF.Functions</c> calls embedded in a query but not a call out to an ordinary method. The in-memory provider has no
    /// <c>ILIKE</c>, so there the words are matched with a lower-cased <c>Contains</c>.
    /// </remarks>
    public static IQueryable<T> WhereContainsCi<T>(this IQueryable<T> source, bool relational, string? term, params Expression<Func<T, string?>>[] selectors)
    {
        var words = (term ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var word in words)
            source = source.Where(relational ? Relational(word, selectors) : InMemory(word, selectors));
        return source;
    }

    private static Expression<Func<T, bool>> Relational<T>(string word, Expression<Func<T, string?>>[] selectors)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var pattern = Expression.Constant("%" + word.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%");

        Expression? body = null;
        foreach (var selector in selectors)
        {
            var member = new ParameterReplacer(selector.Parameters[0], parameter).Visit(selector.Body)!;
            var collated = Expression.Call(
                typeof(RelationalDbFunctionsExtensions),
                nameof(RelationalDbFunctionsExtensions.Collate),
                [typeof(string)],
                Expression.Constant(EF.Functions),
                member,
                Expression.Constant("C"));
            var ilike = Expression.Call(
                typeof(NpgsqlDbFunctionsExtensions),
                nameof(NpgsqlDbFunctionsExtensions.ILike),
                Type.EmptyTypes,
                Expression.Constant(EF.Functions),
                collated,
                pattern);
            var clause = Expression.AndAlso(Expression.NotEqual(member, Expression.Constant(null, typeof(string))), ilike);
            body = body == null ? clause : Expression.OrElse(body, clause);
        }

        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    private static Expression<Func<T, bool>> InMemory<T>(string word, Expression<Func<T, string?>>[] selectors)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var needle = Expression.Constant(word.ToLowerInvariant());

        Expression? body = null;
        foreach (var selector in selectors)
        {
            var member = new ParameterReplacer(selector.Parameters[0], parameter).Visit(selector.Body)!;
            var contains = Expression.Call(
                Expression.Call(member, nameof(string.ToLowerInvariant), Type.EmptyTypes),
                nameof(string.Contains), Type.EmptyTypes, needle);
            var clause = Expression.AndAlso(Expression.NotEqual(member, Expression.Constant(null, typeof(string))), contains);
            body = body == null ? clause : Expression.OrElse(body, clause);
        }

        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
