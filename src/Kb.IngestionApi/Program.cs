using Kb.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddKnowledgeIngestApi();
builder.AddKnowledgeMessaging();

builder.Services.AddOpenApi();
builder.Services.AddControllers();

var app = builder.Build();

await app.Services.InicializarBaseAsync();

if (app.Environment.IsDevelopment())
{
  app.MapOpenApi();
}

app.MapDefaultEndpoints();
app.MapControllers();

app.Run();
