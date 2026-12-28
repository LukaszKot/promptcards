using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.Messaging.UnitTests;

public class RegistrationTests
{
    [Fact]
    public void Services_validate_without_Service_Bus_configured()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddPromptCardsMessaging(new ConfigurationBuilder().Build())
            .AddOutbox<WidgetsDbContext, WidgetEventMapper>()
            .AddJournalHandler<RecordingHandler>()
            .AddDbContext<WidgetsDbContext>((provider, options) => options
                .UseInMemoryDatabase(nameof(RegistrationTests))
                .UseOutbox<WidgetsDbContext>(provider))
            .AddDbContext<JournalDbContext>(options => options.UseInMemoryDatabase(nameof(RegistrationTests)));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        Assert.NotNull(provider);
    }
}
