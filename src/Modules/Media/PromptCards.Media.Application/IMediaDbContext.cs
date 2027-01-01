using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Domain.Aggregates;
using PromptCards.SharedKernel.Persistence;

namespace PromptCards.Media.Application;

public interface IMediaDbContext : IUnitOfWork
{
    DbSet<MediaFile> MediaFiles { get; }
}
