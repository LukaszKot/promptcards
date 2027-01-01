using PromptCards.SharedKernel.Results;

namespace PromptCards.SharedKernel.UnitTests;

public class ResultCombineTests
{
    private static readonly Error First = new("test.first", "First failed.");

    private static readonly Error Second = new("test.second", "Second failed.");

    [Fact]
    public void Successes_combine_into_a_success() => Assert.True(Result.Combine(Result.Success(), (Result<int>)1).IsSuccess);

    [Fact]
    public void One_failure_keeps_its_error() =>
        Assert.Equal(First, Result.Combine(Result.Success(), Result.Failure(First)).Error);

    [Fact]
    public void Several_failures_keep_the_first_code_and_every_message() =>
        Assert.Equal(
            new Error("test.first", "First failed. Second failed."),
            Result.Combine(Result.Failure(First), Result.Failure(Second), Result.Failure(First)).Error);

    [Fact]
    public void Several_failures_keep_the_first_type() =>
        Assert.Equal(
            ErrorType.NotFound,
            Result.Combine(Result.Failure(First with { Type = ErrorType.NotFound }), Result.Failure(Second)).Error.Type);

    [Fact]
    public void A_value_is_built_only_after_a_success()
    {
        var calls = 0;

        Assert.Equal(1, Result.Success().OnSuccess(() => ++calls).Value);
        Assert.Equal(First, Result.Failure(First).OnSuccess(() => ++calls).Error);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void A_value_is_mapped_only_after_a_success()
    {
        Result<int> success = 42;
        Result<int> failure = First;

        Assert.Equal("42", success.OnSuccess(value => $"{value}").Value);
        Assert.Equal(First, failure.OnSuccess(value => $"{value}").Error);
    }
}
