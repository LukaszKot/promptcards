using Mediator;

namespace PromptCards.Identity.Contracts;

public sealed record ProvisionUserCommand(string? DisplayName) : ICommand;
