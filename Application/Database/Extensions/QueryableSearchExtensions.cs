using System.Linq.Expressions;
using System.Reflection;

namespace Application.Database.Extensions;

public static class QueryableSearchExtensions
{
    private static readonly MethodInfo ContainsMethod = typeof(string).GetMethod(
        nameof(string.Contains),
        [typeof(string)]
    )!;

    public static IQueryable<T> SearchBy<T>(
        this IQueryable<T> query,
        string? search,
        params Expression<Func<T, string?>>[] fields
    )
    {
        if (string.IsNullOrWhiteSpace(search) || fields.Length == 0)
            return query;

        search = search.Trim().ToLower();

        var terms = search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var parameter = Expression.Parameter(typeof(T), "x");
        var rebinder = new ParameterRebinder(parameter);
        Expression? allTerms = null;

        foreach (var term in terms)
        {
            Expression? anyField = null;

            foreach (var field in fields)
            {
                var fieldExpr = rebinder.Visit(field.Body);

                var nullCheck = Expression.NotEqual(
                    fieldExpr,
                    Expression.Constant(null, typeof(string))
                );

                var containsCall = Expression.Call(
                    fieldExpr,
                    ContainsMethod,
                    Expression.Constant(term) // no ToLower — collation handles it
                );

                var safeContains = Expression.AndAlso(nullCheck, containsCall);
                anyField = anyField is null
                    ? safeContains
                    : Expression.OrElse(anyField, safeContains);
            }

            if (anyField is null)
                continue;

            allTerms = allTerms is null ? anyField : Expression.AndAlso(allTerms, anyField);
        }

        if (allTerms is null)
            return query;

        return query.Where(Expression.Lambda<Func<T, bool>>(allTerms, parameter));
    }

    private sealed class ParameterRebinder(ParameterExpression newParam) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => newParam;
    }
}
