using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Domain.Aggregates;

namespace PromptCards.Media.Application;

public interface IMediaDbContext
{
    DbSet<MediaFile> MediaFiles { get; }
}
