using Mediator;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using PromptCards.Identity.Infrastructure;
using PromptCards.Jobs;
using PromptCards.Learning.Infrastructure;
using PromptCards.Media.Infrastructure;

var builder = Host.CreateApplicationBuilder();
builder.Services.AddMediator((MediatorOptions options) => options.ServiceLifetime = ServiceLifetime.Scoped);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddLearningModule(builder.Configuration);
builder.Services.AddMediaModule(builder.Configuration);

using var host = builder.Build();

switch (args)
{
    case ["migrate"]:
        await DatabaseMigrator.MigrateAsync(host.Services);
        return 0;
    case ["nightly"]:
        await NightlyCleanup.RunAsync(host.Services);
        return 0;
    default:
        await Console.Error.WriteLineAsync("Usage: PromptCards.Jobs migrate|nightly");
        return 2;
}
