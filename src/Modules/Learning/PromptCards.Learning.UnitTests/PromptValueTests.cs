using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class PromptValueTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public void An_ordinal_from_1_to_50_is_accepted(int value) => Assert.Equal(value, PromptOrdinal.Create(value).Value.Value);

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void An_ordinal_outside_1_to_50_is_refused(int value) =>
        Assert.Equal(PromptOrdinal.OutOfRangeError, PromptOrdinal.Create(value).Error);

    [Fact]
    public void Content_versions_start_at_1()
    {
        Assert.Equal(ContentVersion.First, ContentVersion.Create(1).Value);
        Assert.Equal(ContentVersion.NotPositiveError, ContentVersion.Create(0).Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void A_flag_from_0_to_7_is_accepted(int value) => Assert.Equal(value, PromptFlag.Create(value).Value.Value);

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public void A_flag_outside_0_to_7_is_refused(int value) => Assert.Equal(PromptFlag.OutOfRangeError, PromptFlag.Create(value).Error);

    [Theory]
    [InlineData(0.001, 1)]
    [InlineData(36500, 10)]
    public void A_memory_within_the_FSRS_ranges_is_accepted(double stability, double difficulty) =>
        Assert.True(PromptMemory.Create(stability, difficulty).IsSuccess);

    [Theory]
    [InlineData(0, 5)]
    [InlineData(36501, 5)]
    [InlineData(double.NaN, 5)]
    public void A_stability_outside_the_FSRS_range_is_refused(double stability, double difficulty) =>
        Assert.Equal(PromptMemory.StabilityOutOfRangeError, PromptMemory.Create(stability, difficulty).Error);

    [Theory]
    [InlineData(5, 0.9)]
    [InlineData(5, 10.1)]
    [InlineData(5, double.NaN)]
    public void A_difficulty_outside_the_FSRS_range_is_refused(double stability, double difficulty) =>
        Assert.Equal(PromptMemory.DifficultyOutOfRangeError, PromptMemory.Create(stability, difficulty).Error);

    [Fact]
    public void An_answer_cannot_take_less_than_no_time()
    {
        Assert.Equal(0, AnswerDuration.Create(0).Value.Milliseconds);
        Assert.Equal(AnswerDuration.NegativeError, AnswerDuration.Create(-1).Error);
    }

    [Theory]
    [InlineData(60_000, 60_000)]
    [InlineData(60_001, 60_000)]
    [InlineData(int.MaxValue, 60_000)]
    public void An_answer_counts_for_at_most_a_minute(int milliseconds, int expected) =>
        Assert.Equal(expected, AnswerDuration.Create(milliseconds).Value.Milliseconds);

    [Fact]
    public void Tags_that_differ_only_in_case_are_equal()
    {
        Assert.Equal(Tag.Create("Net").Value, Tag.Create("net").Value);
        Assert.Equal(Tag.Create("Net").Value.GetHashCode(), Tag.Create("net").Value.GetHashCode());
    }

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    public void A_first_field_hash_that_is_not_32_bytes_is_refused(int length) =>
        Assert.Equal(FirstFieldHash.WrongLengthError, FirstFieldHash.Create(new byte[length]).Error);
}
