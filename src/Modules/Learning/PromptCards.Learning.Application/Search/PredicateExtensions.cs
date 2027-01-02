using System.Linq.Expressions;

namespace PromptCards.Learning.Application.Search;

internal static class PredicateExtensions
{
    public static Expression<Func<T, TOut>> Then<T, TValue, TOut>(
        this Expression<Func<T, TValue>> inner, Expression<Func<TValue, TOut>> outer) =>
        Expression.Lambda<Func<T, TOut>>(Inline(outer, inner.Body), inner.Parameters);

    public static Expression<Func<T, bool>> Not<T>(this Expression<Func<T, bool>> predicate) =>
        Expression.Lambda<Func<T, bool>>(Expression.Not(predicate.Body), predicate.Parameters);

    public static Expression<Func<T, bool>> And<T>(this Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Expression.Lambda<Func<T, bool>>(Expression.AndAlso(left.Body, Inline(right, left.Parameters[0])), left.Parameters);

    public static Expression<Func<T, bool>> Or<T>(this Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Expression.Lambda<Func<T, bool>>(Expression.OrElse(left.Body, Inline(right, left.Parameters[0])), left.Parameters);

    private static Expression Inline(LambdaExpression lambda, Expression argument) =>
        new ParameterReplacer(lambda.Parameters[0], argument).Visit(lambda.Body);

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? replacement : node;
    }
}
