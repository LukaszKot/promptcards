namespace PromptCards.SharedKernel.Users;

public sealed class UserContext
{
    public UserId? Current { get; private set; }

    public UserId Id => Current ?? throw new InvalidOperationException("No user is set for this scope.");

    public void Set(UserId userId) => Current = userId;
}
