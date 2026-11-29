using PromptCards.Learning.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLearningModule(builder.Configuration);

var app = builder.Build();

app.Run();
