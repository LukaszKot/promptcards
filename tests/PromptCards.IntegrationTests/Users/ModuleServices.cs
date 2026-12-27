using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Identity.Infrastructure;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.Learning.Infrastructure;
using PromptCards.Learning.Infrastructure.Persistence;

namespace PromptCards.IntegrationTests.Users;

public static class ModuleServices
{
    public static readonly Type[] DbContexts = [typeof(IdentityDbContext), typeof(LearningDbContext)];

    public static ServiceProvider Create(string connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:PromptCards"] = connectionString })
            .Build();

        return new ServiceCollection()
            .AddLogging()
            .AddIdentityModule(configuration)
            .AddLearningModule(configuration)
            .BuildServiceProvider();
    }
}
