using Microsoft.Extensions.Hosting;

using PromptCards.Jobs;
using PromptCards.Learning.Infrastructure;

var builder = Host.CreateApplicationBuilder();
builder.Services.AddLearningModule(builder.Configuration);

using var host = builder.Build();

switch (args)
{
    case ["migrate"]:
        await DatabaseMigrator.MigrateAsync(host.Services);
        return 0;
    case ["nightly"]:
        return 0;
    default:
        await Console.Error.WriteLineAsync("Usage: PromptCards.Jobs migrate|nightly");
        return 2;
}
