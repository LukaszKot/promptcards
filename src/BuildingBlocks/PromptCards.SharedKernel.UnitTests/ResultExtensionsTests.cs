using PromptCards.SharedKernel.Results;

namespace PromptCards.SharedKernel.UnitTests;

public class ResultExtensionsTests
{
    private static readonly Error Failure = new("test.failure", "Something failed.");

    [Fact]
    public void An_action_gets_the_value_and_keeps_the_result()
    {
        Result<int> success = 42;
        var seen = 0;

        var result = success.OnSuccess(value => { seen = value; });

        Assert.Equal(42, seen);
        Assert.Same(success, result);
    }

    [Fact]
    public void A_failure_skips_the_action_and_keeps_its_error()
    {
        Result<int> failure = Failure;
        var calls = 0;

        var result = failure.OnSuccess(_ => { calls++; });

        Assert.Equal(0, calls);
        Assert.Equal(Failure, result.Error);
    }

    [Fact]
    public void A_step_that_can_fail_continues_the_chain()
    {
        Result<int> success = 42;

        Assert.Equal("42", success.OnSuccess(Format).Value);
        Assert.Equal(Failure, success.OnSuccess(Fail).Error);
        Assert.Equal("42", Result.Success().OnSuccess(() => Format(42)).Value);
        Assert.Equal(Failure, Result.Success().OnSuccess(() => Fail(42)).Error);
    }

    [Fact]
    public void A_failure_skips_a_step_that_can_fail()
    {
        Result<int> failure = Failure;

        Assert.Equal(Failure, failure.OnSuccess(Format).Error);
        Assert.Equal(Failure, Result.Failure(Failure).OnSuccess(() => Format(42)).Error);
    }

    private static Result<string> Format(int value) => $"{value}";

    private static Result<string> Fail(int value) => Failure;

    [Fact]
    public async Task An_async_step_runs_only_after_a_success()
    {
        static Task<Result<string>> Next(int value) => Task.FromResult<Result<string>>($"{value}");
        Result<int> success = 42;
        Result<int> failure = new Error("test.failed", "Failed.");

        Assert.Equal("42", (await success.OnSuccessAsync(Next)).Value);
        Assert.Equal("test.failed", (await failure.OnSuccessAsync(Next)).Error.Code);
    }

    [Fact]
    public async Task Steps_can_follow_an_async_one()
    {
        var success = Task.FromResult<Result<int>>(42);
        var failure = Task.FromResult<Result<int>>(new Error("test.failed", "Failed."));
        var seen = new List<int>();

        Assert.Equal(43, (await success.OnSuccess(seen.Add).OnSuccess(value => value + 1)).Value);
        Assert.Equal("test.failed", (await failure.OnSuccess(seen.Add).OnSuccess(value => value + 1)).Error.Code);
        Assert.Equal([42], seen);
    }

    [Fact]
    public void A_step_without_a_value_runs_only_after_a_success()
    {
        var (first, second) = (new Error("test.first", "First."), new Error("test.second", "Second."));
        var runs = 0;

        Assert.True(Result.Success().OnSuccess(() => { runs++; }).IsSuccess);
        Assert.Equal(first, Result.Failure(first).OnSuccess(() => { runs++; }).Error);
        Assert.Equal(second, Result.Success().OnSuccess(() => Result.Failure(second)).Error);
        Assert.Equal(first, Result.Failure(first).OnSuccess(() => Result.Failure(second)).Error);
        Assert.Equal(1, runs);
    }
}
