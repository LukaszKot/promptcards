using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using PromptCards.Identity.Application;
using PromptCards.Identity.Application.Queries;
using PromptCards.Identity.Contracts;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Persistence;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddScoped<UserContext>();
        services.AddOutbox<IdentityDbContext, UserEventMapper>();
        services.AddDbContext<IdentityDbContext>((provider, options) => options
            .UseSqlServer(
                configuration.GetConnectionString("PromptCards"),
                sql => sql
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, IdentityDbContext.Schema)
                    .EnableRetryOnFailure())
            .UseOutbox<IdentityDbContext>(provider));
        services.AddScoped<IIdentityDbContext>(provider => provider.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IStudyDaySettingsProvider, StudyDaySettingsProvider>();
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<IdentityDbContext>());

        return services;
    }
}
