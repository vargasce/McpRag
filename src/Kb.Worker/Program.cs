using Kb.Infrastructure;
using Kb.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.AddKnowledgeMessaging();
builder.AddKnowledgeIngestWorker();

builder.Services.AddHostedService<IngestWorker>();

var host = builder.Build();
host.Run();
