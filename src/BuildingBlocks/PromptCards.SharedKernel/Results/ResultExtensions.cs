namespace PromptCards.SharedKernel.Results;

public static class ResultExtensions
{
    public static Result OnSuccess(this Result result, Func<Result> next) => result.IsSuccess ? next() : result;

    public static Result OnSuccess(this Result result, Action action)
    {
        if (result.IsSuccess)
        {
            action();
        }

        return result;
    }

    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<TOut> map) =>
        result.IsSuccess ? map() : result.Error;

    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<Result<TOut>> next) =>
        result.IsSuccess ? next() : result.Error;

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

    public static Result<TOut> OnSuccess<T, TOut>(this Result<T> result, Func<T, Result<TOut>> next) =>
        result.IsSuccess ? next(result.Value) : result.Error;

    public static async Task<Result<TOut>> OnSuccessAsync<T, TOut>(this Result<T> result, Func<T, Task<Result<TOut>>> next) =>
        result.IsSuccess ? await next(result.Value) : result.Error;

    public static async Task<Result<T>> OnSuccess<T>(this Task<Result<T>> result, Action<T> action) =>
        (await result).OnSuccess(action);

    public static async Task<Result<TOut>> OnSuccess<T, TOut>(this Task<Result<T>> result, Func<T, TOut> map) =>
        (await result).OnSuccess(map);
}
