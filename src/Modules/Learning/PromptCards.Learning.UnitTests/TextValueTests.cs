using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.UnitTests;

public class TextValueTests
{
    [Fact]
    public void A_deck_name_must_have_text_that_fits_its_column() =>
        AssertRules(DeckName.Create, value => value.Value, DeckName.MaxLength, DeckName.EmptyError, DeckName.TooLongError);

    [Fact]
    public void A_preset_name_must_have_text_that_fits_its_column() =>
        AssertRules(PresetName.Create, value => value.Value, PresetName.MaxLength, PresetName.EmptyError, PresetName.TooLongError);

    [Fact]
    public void A_tag_must_have_text_that_fits_its_column() =>
        AssertRules(Tag.Create, value => value.Value, Tag.MaxLength, Tag.EmptyError, Tag.TooLongError);

    [Fact]
    public void Whitespace_around_a_tag_is_dropped() => Assert.Equal("net::dns", Tag.Create(" net::dns\t").Value.Value);

    [Fact]
    public void A_review_reason_must_have_text_that_fits_its_column() =>
        AssertRules(ReviewReason.Create, value => value.Value, ReviewReason.MaxLength, ReviewReason.EmptyError, ReviewReason.TooLongError);

    [Fact]
    public void A_device_ID_must_have_text_that_fits_its_column() =>
        AssertRules(DeviceId.Create, value => value.Value, DeviceId.MaxLength, DeviceId.EmptyError, DeviceId.TooLongError);

    [Fact]
    public void An_actor_name_must_have_text_that_fits_its_column() =>
        AssertRules(ActorName.Create, value => value.Value, ActorName.MaxLength, ActorName.EmptyError, ActorName.TooLongError);

    [Fact]
    public void An_audit_action_must_have_text_that_fits_its_column() =>
        AssertRules(AuditAction.Create, value => value.Value, AuditAction.MaxLength, AuditAction.EmptyError, AuditAction.TooLongError);

    [Fact]
    public void An_audited_entity_type_must_have_text_that_fits_its_column() =>
        AssertRules(AuditedEntityType.Create, value => value.Value, AuditedEntityType.MaxLength, AuditedEntityType.EmptyError, AuditedEntityType.TooLongError);

    private static void AssertRules<T>(
        Func<string?, Result<T>> create, Func<T, string> valueOf, int maxLength, Error empty, Error tooLong)
    {
        var longest = new string('a', maxLength);

        Assert.Equal(longest, valueOf(create(longest).Value));
        Assert.Equal(tooLong, create(longest + 'a').Error);
        Assert.All(new[] { null, "", "  " }, value => Assert.Equal(empty, create(value).Error));
    }
}
