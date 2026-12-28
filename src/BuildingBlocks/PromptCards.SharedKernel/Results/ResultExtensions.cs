namespace PromptCards.SharedKernel.Results;

public static class ResultExtensions
{
    public static Result<T> OnSuccess<T>(this Result<T> result, Action<T> action) => result;
}
