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
}
