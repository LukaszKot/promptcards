using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using PromptCards.Media.Application;
using PromptCards.Media.Application.Queries;
using PromptCards.Media.Contracts;
using PromptCards.Media.Infrastructure.Persistence;
using PromptCards.Media.Infrastructure.Storage;
using PromptCards.SharedKernel.Persistence;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Media.Infrastructure;

public static class MediaModule
{
    public static IServiceCollection AddMediaModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddScoped<UserContext>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<MediaDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString("PromptCards"),
            sql => sql
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, MediaDbContext.Schema)
                .EnableRetryOnFailure()));
        services.AddScoped<IMediaDbContext>(provider => provider.GetRequiredService<MediaDbContext>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<MediaDbContext>());
        services.AddScoped<IMediaUrlProvider, MediaUrlProvider>();
        services.AddSingleton<IMediaStorage>(provider => new BlobMediaStorage(
            (configuration.GetSection(MediaStorageOptions.Section).Get<MediaStorageOptions>() ?? new MediaStorageOptions()).CreateClient(),
            provider.GetRequiredService<TimeProvider>()));

        return services;
    }
}
