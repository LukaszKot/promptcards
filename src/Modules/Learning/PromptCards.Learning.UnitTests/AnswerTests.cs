using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.UnitTests;

public class AnswerTests
{
    private static readonly DateTimeOffset Received = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-5, -5)]
    [InlineData(0, 0)]
    [InlineData(5, 0)]
    public void An_answer_is_never_later_than_when_it_was_received(int minutes, int expected) =>
        Assert.Equal(Received.AddMinutes(expected), Create(answeredAt: Received.AddMinutes(minutes)).Value.AnsweredAt);

    [Fact]
    public void An_answer_without_a_time_is_refused() => Assert.Equal(Answer.UnknownTimeError, Create(answeredAt: default(DateTimeOffset)).Error);

    [Fact]
    public void Every_invalid_value_is_reported()
    {
        var error = Answer.Create(Guid.Empty, 0, Rating.Good, Received, Received, -1, " ").Error;

        Assert.All(
            [ClientEventId.EmptyError, ContentVersion.NotPositiveError, AnswerDuration.NegativeError, DeviceId.EmptyError],
            expected => Assert.Contains(expected.Message, error.Message));
    }

    private static SharedKernel.Results.Result<Answer> Create(DateTimeOffset answeredAt) =>
        Answer.Create(Guid.NewGuid(), 1, Rating.Good, answeredAt, Received, 1500, "phone");
}
