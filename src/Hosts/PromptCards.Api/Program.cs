using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Mediator;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;

using PromptCards.Api;
using PromptCards.Api.Filters;
using PromptCards.Api.Json;
using PromptCards.Identity.Infrastructure;
using PromptCards.Learning.Infrastructure;
using PromptCards.Media.Infrastructure;
using PromptCards.Messaging;

const string ApiUserPolicy = "ApiUser";
const string ApiScope = "access_as_user";

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers(options =>
    {
        options.Filters.Add<WriteConflictFilter>();
        options.Filters.Add<UserFilter>();
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        options.JsonSerializerOptions.TypeInfoResolver =
            new DefaultJsonTypeInfoResolver().WithAddedModifier(NullItemsModifier.RefuseNullItems);
    });
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddOpenApi(options => options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1);
builder.Services.AddMediator((MediatorOptions options) =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.PipelineBehaviors = [typeof(UnitOfWorkBehavior<,>)];
});
builder.Services.AddHealthChecks();
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddPromptCardsDataProtection(builder.Configuration);
builder.Services.AddPromptCardsMessaging(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddLearningModule(builder.Configuration);
builder.Services.AddMediaModule(builder.Configuration);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        builder.Configuration.Bind("Authentication", options);
        options.MapInboundClaims = false;
    });
builder.Services
    .AddAuthorizationBuilder()
    .AddPolicy(ApiUserPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context => context.User.FindFirstValue("scp")?.Split(' ').Contains(ApiScope) == true));
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseResponseCompression();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapOpenApi();

app.MapControllers().RequireAuthorization(ApiUserPolicy);

app.Run();
