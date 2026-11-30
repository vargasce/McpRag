using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Kb.Core.Abstractions;
using Kb.Core.Messaging;
using Kb.Worker.Utils;
using Microsoft.Extensions.Options;

namespace Kb.Worker;

public class IngestWorker(
  ServiceBusClient client,
  IServiceScopeFactory factory,
  IOptions<MessagingOptions> options,
  ILogger<IngestWorker> logger
) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    await using var procesor = client.CreateProcessor(
      options.Value.IngestQueue,
      new ServiceBusProcessorOptions
      {
        AutoCompleteMessages = false,
        MaxConcurrentCalls = 1,
        MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5),
      }
    );

    procesor.ProcessMessageAsync += HandleMessageAsync;
    procesor.ProcessErrorAsync += HandleErrorAsync;

    await procesor.StartProcessingAsync(stoppingToken);

    try
    {
      await Task.Delay(Timeout.Infinite, stoppingToken);
    }
    catch (OperationCanceledException)
    {
      logger.LogInformation("OperationCanceledException");
    }

    await procesor.StopProcessingAsync();
  }

  private async Task HandleMessageAsync(ProcessMessageEventArgs args)
  {
    // 1. leer el IngestDocumentMessage del body
    var ct = args.CancellationToken;
    var message = args.Message;
    IngestDocumentMessage? payload;

    try
    {
      payload = message.Body.ToObjectFromJson<IngestDocumentMessage>();
    }
    catch (JsonException)
    {
      payload = null;
    }

    if (payload is null || payload.DocumentId == Guid.Empty)
    {
      await args.DeadLetterMessageAsync(
        message,
        "InvalidPayload",
        "El body no es un IngestDocumentMessage válido",
        ct
      );

      return;
    }

    // 2. loguear MessageId y DeliveryCount
    logger.InfromationProcessWorker(message.MessageId, message.DeliveryCount, payload.DocumentId);

    // 3. crear un scope, pedir IDocumentProcessor y llamar a ProcessAsync
    await using var scope = factory.CreateAsyncScope();
    var serviceProcessor = scope.ServiceProvider.GetRequiredService<IDocumentProcessor>();
    await serviceProcessor.ProcessAsync(payload.DocumentId, ct);

    // 4. args.CompleteMessageAsync(args.Message)
    await args.CompleteMessageAsync(message, ct);
  }

  private Task HandleErrorAsync(ProcessErrorEventArgs args)
  {
    logger.ErrorProcessWorker(args.Exception.Message, args.ErrorSource, args.EntityPath);
    return Task.CompletedTask;
  }
}
