using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Kb.Core.Abstractions;
using Kb.Core.Enums;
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

    await procesor.StopProcessingAsync(new CancellationToken());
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

    try
    {
      // 3. crear un scope, pedir IDocumentProcessor y llamar a ProcessAsync
      await using var scope = factory.CreateAsyncScope();
      var serviceProcessor = scope.ServiceProvider.GetRequiredService<IDocumentProcessor>();

      var result = await serviceProcessor.ProcessAsync(payload.DocumentId, ct);

      if (result == ProcessResultEnum.NotFound)
        logger.DocumentNotFound(payload.DocumentId);

      await args.CompleteMessageAsync(message, ct);
    }
    catch (Exception ex) when (!ct.IsCancellationRequested)
    {
      if (message.DeliveryCount >= options.Value.MaxDeliveryCount)
      {
        await TryMarkAsFailedAsync(payload.DocumentId, ex.Message, ct);
        await args.DeadLetterMessageAsync(message, "RetriesExhausted", ex.Message, ct);
      }
      else
      {
        // Quedan intentos: devolver el mensaje a la cola
        logger.TransientError(ex.Message, message.MessageId, message.DeliveryCount);
        await args.AbandonMessageAsync(message, cancellationToken: ct);
      }
    }
  }

  private async Task TryMarkAsFailedAsync(Guid documentId, string reason, CancellationToken ct)
  {
    try
    {
      await using var scope = factory.CreateAsyncScope();
      var processor = scope.ServiceProvider.GetRequiredService<IDocumentProcessor>();
      await processor.MarkAsFailedAsync(documentId, reason, ct);
    }
    catch (Exception ex)
    {
      logger.MarkAsFailedError(ex.Message, documentId);
    }
  }

  private Task HandleErrorAsync(ProcessErrorEventArgs args)
  {
    logger.ErrorProcessWorker(args.Exception.Message, args.ErrorSource, args.EntityPath);
    return Task.CompletedTask;
  }
}
