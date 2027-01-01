using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Application;
using PromptCards.Learning.Application.Queries;
using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Infrastructure.Html;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Persistence;

namespace PromptCards.Learning.Infrastructure;

public static class LearningModule
{
    public static IServiceCollection AddLearningModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOutbox<LearningDbContext, LearningEventMapper>();
        services.AddDbContext<LearningDbContext>((provider, options) => options
            .UseSqlServer(
                configuration.GetConnectionString("PromptCards"),
                sql => sql
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, LearningDbContext.Schema)
                    .EnableRetryOnFailure())
            .UseOutbox<LearningDbContext>(provider));
        services.AddScoped<ILearningDbContext>(provider => provider.GetRequiredService<LearningDbContext>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<LearningDbContext>());
        services.AddScoped<IReferencedMediaProvider, ReferencedMediaProvider>();
        services.AddSingleton<IHtmlValidator, AngleSharpHtmlValidator>();
        services.AddSingleton<IMarkdownRenderer, MarkdigRenderer>();
        services.AddScoped<StudyQueueLoader>();
        services.AddScoped<DueScheduleLoader>();
        services.AddIntegrationEventHandler<UserCreatedEvent, CreateDefaultDeckAndPreset, LearningDbContext>();
        services.AddIntegrationEventHandler<CardCreatedEvent, WriteCardAudit, LearningDbContext>();
        services.AddIntegrationEventHandler<CardUpdatedEvent, WriteCardAudit, LearningDbContext>();
        services.AddIntegrationEventHandler<CardDeletedEvent, WriteCardAudit, LearningDbContext>();
        services.AddIntegrationEventHandler<DeckCreatedEvent, WriteDeckAudit, LearningDbContext>();
        services.AddIntegrationEventHandler<DeckUpdatedEvent, WriteDeckAudit, LearningDbContext>();
        services.AddIntegrationEventHandler<DeckDeletedEvent, WriteDeckAudit, LearningDbContext>();

        return services;
    }
}
