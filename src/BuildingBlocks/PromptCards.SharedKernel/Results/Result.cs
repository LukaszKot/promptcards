namespace PromptCards.SharedKernel.Results;

public sealed class Result
{
    private static readonly Result Succeeded = new(null);

    private readonly Error? _error;

    private Result(Error? error) => _error = error;

    public bool IsSuccess => _error is null;

    public bool IsFailure => !IsSuccess;

    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => Succeeded;

    public static Result Failure(Error error) => new(error);
}
