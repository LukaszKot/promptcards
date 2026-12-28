using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.Messaging.UnitTests;

internal static class InMemoryTestModules
{
    public static ServiceProvider Create(Action<IServiceCollection>? configure = null, InMemoryDatabaseRoot? database = null)
    {
        var root = database ?? new InMemoryDatabaseRoot();

        return TestModuleServices.Create(
            options => options
                .UseInMemoryDatabase("test", root)
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)),
            configure);
    }
}
