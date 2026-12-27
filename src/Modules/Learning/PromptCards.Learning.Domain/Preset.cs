using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain;

public sealed class Preset : AggregateRoot<Guid>
{
    public const string DefaultName = "Default";

    private Preset(Guid id, UserId userId, string name)
        : base(id)
    {
        UserId = userId;
        Name = name;
    }

    public UserId UserId { get; private set; }

    public string Name { get; private set; }

    public static Preset CreateDefault(UserId userId) => new(Guid.CreateVersion7(), userId, DefaultName);
}
