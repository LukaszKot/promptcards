namespace PromptCards.SharedKernel.Results;

public class Result
{
    private static readonly Result Succeeded = new(null);

    private readonly Error? _error;

    protected Result(Error? error) => _error = error;

    public bool IsSuccess => _error is null;

    public bool IsFailure => !IsSuccess;

    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => Succeeded;

    public static Result Failure(Error error) => new(error);

    public static Result Combine(params Result[] results)
    {
        var errors = results.Where(result => result.IsFailure).Select(result => result.Error).Distinct().ToList();

        return errors switch
        {
            [] => Success(),
            [var error] => Failure(error),
            [var first, ..] => Failure(first with { Message = string.Join(' ', errors.Select(error => error.Message)) }),
        };
    }
}
