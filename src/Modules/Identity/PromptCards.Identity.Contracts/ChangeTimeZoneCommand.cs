using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Contracts;

public sealed record ChangeTimeZoneCommand(string? TimeZone) : ICommand<Result>;
