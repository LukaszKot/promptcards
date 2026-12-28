namespace PromptCards.SharedKernel.Results;

public static class ResultExtensions
{
    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<TOut> map) =>
        result.IsSuccess ? map() : result.Error;

    public static Result<T> OnSuccess<T>(this Result<T> result, Action<T> action)
    {
        if (result.IsSuccess)
        {
            action(result.Value);
        }

        return result;
    }

    public static Result<TOut> OnSuccess<T, TOut>(this Result<T> result, Func<T, TOut> map) =>
        result.IsSuccess ? map(result.Value) : result.Error;
}
