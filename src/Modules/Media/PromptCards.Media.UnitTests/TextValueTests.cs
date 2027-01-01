using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.UnitTests;

public class TextValueTests
{
    [Fact]
    public void A_blob_path_must_have_text_that_fits_its_column() =>
        AssertRules(BlobPath.Create, value => value.Value, BlobPath.MaxLength, BlobPath.EmptyError, BlobPath.TooLongError);

    private static void AssertRules<T>(
        Func<string?, Result<T>> create, Func<T, string> valueOf, int maxLength, Error empty, Error tooLong)
    {
        var longest = new string('a', maxLength);

        Assert.Equal(longest, valueOf(create(longest).Value));
        Assert.Equal(tooLong, create(longest + 'a').Error);
        Assert.All(new[] { null, "", "  " }, value => Assert.Equal(empty, create(value).Error));
    }
}
