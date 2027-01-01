namespace PromptCards.Media.Contracts;

public interface IMediaUrlProvider
{
    Task<IReadOnlyDictionary<Guid, Uri>> GetUrlsAsync(
        IReadOnlyCollection<Guid> ids, TimeSpan lifetime, CancellationToken cancellationToken);
}
