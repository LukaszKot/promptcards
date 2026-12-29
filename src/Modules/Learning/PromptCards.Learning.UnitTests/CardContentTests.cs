using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class CardContentTests
{
    public static TheoryData<CardType, CardFields> ValidCards => new()
    {
        { CardType.Basic, new CardFields { Front = "Q", Back = "A" } },
        { CardType.Basic, new CardFields { Front = "Q", Back = "A", Extra = "E" } },
        { CardType.BasicReverse, new CardFields { Front = "Q", Back = "A" } },
        { CardType.BasicOptionalReverse, new CardFields { Front = "Q", Back = "A" } },
        { CardType.BasicOptionalReverse, new CardFields { Front = "Q", Back = "A", AddReverse = true } },
        { CardType.Cloze, new CardFields { Text = "{{c1::T}}", Extra = "E" } },
        { CardType.Cloze, new CardFields { Front = "", Back = " ", Text = "{{c1::T}}" } },
    };

    public static TheoryData<CardType, CardFields, string> InvalidCards => new()
    {
        { CardType.Basic, new CardFields { Back = "A" }, "card.front-required" },
        { CardType.Basic, new CardFields { Front = " \n", Back = "A" }, "card.front-required" },
        { CardType.BasicReverse, new CardFields { Front = "Q" }, "card.back-required" },
        { CardType.Cloze, new CardFields { Extra = "E" }, "card.text-required" },
        { CardType.Basic, new CardFields { Front = "Q", Back = "A", Text = "T" }, "card.text-not-used" },
        { CardType.Cloze, new CardFields { Front = "Q", Text = "{{c1::T}}" }, "card.front-not-used" },
        { CardType.Cloze, new CardFields { Back = "A", Text = "{{c1::T}}" }, "card.back-not-used" },
        { CardType.Basic, new CardFields { Front = "Q", Back = "A", AddReverse = true }, "card.add-reverse-not-used" },
        { CardType.Cloze, new CardFields { Text = "T" }, "cloze.no-deletion" },
    };

    [Theory]
    [MemberData(nameof(ValidCards))]
    public void A_card_with_the_fields_of_its_type_is_valid(CardType type, CardFields fields)
    {
        var content = CardContent.Create(type, fields).Value;

        Assert.Equal(type, content.Type);
        Assert.Equal(fields, content.Fields);
    }

    [Theory]
    [MemberData(nameof(InvalidCards))]
    public void A_missing_or_unused_field_is_refused(CardType type, CardFields fields, string code) =>
        Assert.Equal(code, CardContent.Create(type, fields).Error.Code);

    [Fact]
    public void Every_problem_is_reported()
    {
        var error = CardContent.Create(CardType.Basic, new CardFields { Text = "T" }).Error;

        Assert.Contains("Front", error.Message);
        Assert.Contains("Back", error.Message);
        Assert.Contains("Text", error.Message);
    }

    [Fact]
    public void A_field_is_limited_to_64_KB_of_UTF_8()
    {
        var largest = new string('ż', CardContent.MaxFieldBytes / 2);

        Assert.True(CardContent.Create(CardType.Basic, new CardFields { Front = largest, Back = "A" }).IsSuccess);
        Assert.Equal("card.front-too-long", CardContent.Create(CardType.Basic, new CardFields { Front = largest + "a", Back = "A" }).Error.Code);
        Assert.Equal("card.back-too-long", CardContent.Create(CardType.Basic, new CardFields { Front = "Q", Back = largest + "a" }).Error.Code);
        Assert.Equal("card.extra-too-long", CardContent.Create(CardType.Basic, new CardFields { Front = "Q", Back = "A", Extra = largest + "a" }).Error.Code);
        Assert.Equal("card.text-too-long", CardContent.Create(CardType.Cloze, new CardFields { Text = "{{c1::a}}" + largest }).Error.Code);
    }
}
