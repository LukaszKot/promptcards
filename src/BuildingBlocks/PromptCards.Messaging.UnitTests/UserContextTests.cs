using PromptCards.SharedKernel.Users;

namespace PromptCards.Messaging.UnitTests;

public class UserContextTests
{
    [Fact]
    public void Id_throws_when_no_user_is_set() =>
        Assert.Throws<InvalidOperationException>(() => new UserContext().Id);

    [Fact]
    public void A_user_ID_cannot_be_empty() =>
        Assert.Throws<ArgumentException>(() => new UserId(Guid.Empty));
}
