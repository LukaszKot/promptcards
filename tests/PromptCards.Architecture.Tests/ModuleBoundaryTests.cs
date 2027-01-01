using System.Reflection;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using NetArchTest.Rules;

using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Architecture.Tests;

// Module projects are named PromptCards.<Module>.<Layer>, and their namespaces follow the project names.
// Every module project must be referenced by this test project so that it lands in the output directory.
public class ModuleBoundaryTests
{
    private const string Api = "PromptCards.Api";
    private const string SharedKernel = "PromptCards.SharedKernel";
    private const string Messaging = "PromptCards.Messaging";
    private const string Scheduling = "PromptCards.Scheduling";
    private static readonly string[] Layers = ["Domain", "Application", "Infrastructure", "Contracts"];

    private static readonly string[] PromptCardsAssemblies = Directory
        .GetFiles(AppContext.BaseDirectory, "PromptCards.*.dll")
        .Select(Path.GetFileNameWithoutExtension)
        .OfType<string>()
        .ToArray();

    private static readonly string[] ModuleAssemblies = PromptCardsAssemblies
        .Where(name => name.Split('.') is [_, _, var layer] && Layers.Contains(layer))
        .ToArray();

    public static TheoryData<string> Modules => new(ModuleAssemblies.Select(ModuleOf).Distinct());

    [Fact]
    public void Module_assemblies_are_discovered() => Assert.NotEmpty(ModuleAssemblies);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_depends_only_on_SharedKernel_and_Scheduling(string module)
    {
        var domain = $"PromptCards.{module}.Domain";

        AssertNoDependency(domain, PromptCardsAssemblies.Except([domain, SharedKernel, Scheduling]));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_references_no_third_party_library(string module)
    {
        var references = Assembly.Load($"PromptCards.{module}.Domain").GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.Split('.')[0] is not ("PromptCards" or "System" or "netstandard" or "mscorlib"));

        Assert.Empty(references);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_ids_have_their_own_types(string module)
    {
        var rawIds = Assembly.Load($"PromptCards.{module}.Domain").GetTypes()
            .Where(type => !type.Name.EndsWith("Id", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties())
            .Where(property => property.PropertyType == typeof(Guid) || property.PropertyType == typeof(Guid?))
            .Select(property => $"{property.ReflectedType!.Name}.{property.Name}");

        Assert.Empty(rawIds);
    }

    [Fact]
    public void Error_members_are_named_as_errors()
    {
        const BindingFlags declaredStatic =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var misnamed = PromptCardsAssemblies
            .SelectMany(name => Assembly.Load(name).GetTypes())
            .SelectMany(type => type.GetMembers(declaredStatic))
            .Where(member => member switch
            {
                FieldInfo field => field.FieldType == typeof(Error),
                PropertyInfo property => property.PropertyType == typeof(Error),
                MethodInfo method => !method.IsSpecialName && method.ReturnType == typeof(Error),
                _ => false,
            })
            .Where(member => !member.Name.EndsWith("Error", StringComparison.Ordinal))
            .Select(member => $"{member.DeclaringType!.Name}.{member.Name}");

        Assert.Empty(misnamed);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_types_are_in_the_folder_of_their_kind(string module)
    {
        var domain = $"PromptCards.{module}.Domain";
        var misplaced = Assembly.Load(domain).GetExportedTypes()
            .Where(type => !FoldersFor(type).Select(folder => $"{domain}.{folder}").Contains(type.Namespace))
            .Select(type => type.FullName);

        Assert.Empty(misplaced);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_depend_on_Infrastructure(string module) =>
        AssertNoDependency($"PromptCards.{module}.Application", [$"PromptCards.{module}.Infrastructure"]);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_depend_on_Messaging(string module) =>
        AssertNoDependency($"PromptCards.{module}.Application", [Messaging]);

    [Fact]
    public void Modules_never_send_through_Mediator()
    {
        foreach (var assembly in ModuleAssemblies)
        {
            AssertNoDependency(assembly, ["Mediator.ISender", "Mediator.IMediator", "Mediator.IPublisher"]);
        }
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_depend_only_on_SharedKernel(string module)
    {
        var contracts = $"PromptCards.{module}.Contracts";

        AssertNoDependency(contracts, PromptCardsAssemblies.Except([contracts, SharedKernel]));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Modules_reference_each_other_only_through_Contracts(string module)
    {
        var otherModulesInternals = ModuleAssemblies
            .Where(name => ModuleOf(name) != module && !name.EndsWith(".Contracts", StringComparison.Ordinal));

        foreach (var assembly in ModuleAssemblies.Where(name => ModuleOf(name) == module))
        {
            AssertNoDependency(assembly, otherModulesInternals);
        }
    }

    [Fact]
    public void Controllers_reach_modules_only_through_Contracts()
    {
        var moduleInternals = ModuleAssemblies
            .Where(name => !name.EndsWith(".Contracts", StringComparison.Ordinal))
            .ToArray();

        var result = Types.InAssembly(Assembly.Load(Api))
            .That()
            .ResideInNamespace($"{Api}.Controllers")
            .ShouldNot()
            .HaveDependencyOnAny(moduleInternals)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Controllers depend on module internals: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void No_controller_or_action_allows_anonymous_access()
    {
        var controllers = Assembly.Load(Api).GetTypes().Where(type => type.IsAssignableTo(typeof(ControllerBase))).ToList();
        var anonymous = controllers
            .SelectMany(controller => controller.GetMethods().Cast<MemberInfo>().Append(controller))
            .Where(member => member.GetCustomAttributes(true).OfType<IAllowAnonymous>().Any());

        Assert.NotEmpty(controllers);
        Assert.Empty(anonymous);
    }

    [Fact]
    public void SharedKernel_depends_on_no_module() =>
        AssertNoDependency(SharedKernel, PromptCardsAssemblies.Except([SharedKernel]));

    [Fact]
    public void Messaging_depends_only_on_SharedKernel() =>
        AssertNoDependency(Messaging, PromptCardsAssemblies.Except([Messaging, SharedKernel]));

    // Spec §9.1: Scheduling has no dependencies, so it may reference only the .NET runtime itself.
    [Fact]
    public void Scheduling_depends_on_nothing()
    {
        var references = Assembly.Load(Scheduling).GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .OfType<string>()
            .Where(name => !name.StartsWith("System", StringComparison.Ordinal) && name is not "netstandard" and not "mscorlib");

        Assert.Empty(references);
    }

    private static string[] FoldersFor(Type type) =>
        type.IsAssignableTo(typeof(IAggregateRoot)) ? ["Aggregates"]
        : IsEntity(type) ? ["Entities"]
        : type.IsAssignableTo(typeof(IDomainEvent)) ? ["Events"]
        : type.IsInterface ? ["Services"]
        : ["Entities", "ValueObjects"];

    private static bool IsEntity(Type type) =>
        type.BaseType is { IsGenericType: true } baseType && baseType.GetGenericTypeDefinition() == typeof(Entity<>);

    private static string ModuleOf(string assemblyName) => assemblyName.Split('.')[1];

    private static void AssertNoDependency(string assemblyName, IEnumerable<string> forbidden)
    {
        var forbiddenNamespaces = forbidden.ToArray();
        if (forbiddenNamespaces.Length == 0)
        {
            return;
        }

        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenNamespaces)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Types in {assemblyName} depend on forbidden namespaces: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
