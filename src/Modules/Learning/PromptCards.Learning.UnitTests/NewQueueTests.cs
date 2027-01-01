using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class NewQueueTests
{
    [Fact]
    public void Several_cards_fit_before_the_front_and_after_the_end()
    {
        var queue = NewQueue.Around(-2, 9);

        Assert.Equal([-5, -4, -3], new[] { 2, 1, 0 }.Select(cards => queue.FrontBefore(cards).Value));
        Assert.Equal([10, 11, 12], new[] { 0, 1, 2 }.Select(cards => queue.EndAfter(cards).Value));
    }
}
