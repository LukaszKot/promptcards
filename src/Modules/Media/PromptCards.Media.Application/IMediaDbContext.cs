using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Domain;

namespace PromptCards.Media.Application;

public interface IMediaDbContext
{
    DbSet<MediaFile> MediaFiles { get; }
}
