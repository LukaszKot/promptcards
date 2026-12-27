using PromptCards.Identity.Domain;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Application;

public sealed class UserService
{
    public Task ProvisionAsync(string? displayName, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<User> GetAsync(CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result> ChangeTimeZoneAsync(string? timeZone, CancellationToken cancellationToken) => throw new NotImplementedException();
}
