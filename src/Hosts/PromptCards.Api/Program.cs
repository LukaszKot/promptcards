using PromptCards.Learning.Infrastructure;
using PromptCards.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddPromptCardsMessaging(builder.Configuration);
builder.Services.AddLearningModule(builder.Configuration);

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
