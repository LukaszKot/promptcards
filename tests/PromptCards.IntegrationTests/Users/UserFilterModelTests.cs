using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Learning.Domain;
using PromptCards.Messaging;

namespace PromptCards.IntegrationTests.Users;

public class UserFilterModelTests
{
    [Fact]
    public void Every_module_has_its_DbContext_in_these_tests()
    {
        var modules = Directory.GetFiles(AppContext.BaseDirectory, "PromptCards.*.Infrastructure.dll");

        Assert.Equal(modules.Length, ModuleServices.DbContexts.Length);
    }

    [Fact]
    public void Every_module_entity_has_the_user_filter()
    {
        var entityTypes = EntityTypes();

        Assert.NotEmpty(entityTypes);
        Assert.All(entityTypes, entityType => Assert.NotNull(entityType.FindDeclaredQueryFilter("User")));
    }

    [Fact]
    public void Decks_have_the_soft_delete_filter() =>
        Assert.NotNull(EntityTypes().Single(entityType => entityType.ClrType == typeof(Deck)).FindDeclaredQueryFilter("SoftDelete"));

    private static List<IEntityType> EntityTypes()
    {
        using var services = ModuleServices.Create("Server=unused");
        using var scope = services.CreateScope();

        return ModuleServices.DbContexts
            .Select(type => (DbContext)scope.ServiceProvider.GetRequiredService(type))
            .SelectMany(context => context.Model.GetEntityTypes())
            .Where(entityType => entityType.ClrType.Assembly != typeof(MessagingModelBuilderExtensions).Assembly)
            .ToList();
    }
}
