namespace PromptCards.Learning.Contracts;

public interface IReferencedMediaProvider
{
    Task<IReadOnlySet<Guid>> GetIdsAsync(CancellationToken cancellationToken);
}
