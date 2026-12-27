namespace PromptCards.IntegrationTests;

public sealed record TestUser(Guid Id, string Name)
{
    public string TokenKey => $"user-{Id}";
}
