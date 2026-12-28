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
}
