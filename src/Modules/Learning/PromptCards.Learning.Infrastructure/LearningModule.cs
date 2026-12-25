using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Learning.Infrastructure.Persistence;

namespace PromptCards.Learning.Infrastructure;

public static class LearningModule
{
    public static IServiceCollection AddLearningModule(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<LearningDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString("PromptCards"),
            sql => sql
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, LearningDbContext.Schema)
                .EnableRetryOnFailure()));
}
