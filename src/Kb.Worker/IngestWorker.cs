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
    var ct = args.CancellationToken;
    var message = args.Message;

    switch (message.Subject)
    {
      case MessagingTypes.SubjectIngest:
        await HandleMessageIngestAsync(message, args, ct);
        break;
      case MessagingTypes.SubjectDelete:
        await HandleMessageDeleteAsync(message, args, ct);
        break;
      default:
        await args.DeadLetterMessageAsync(
          message,
          "UnknownMessageType",
          $"Tipo de mensaje desconocido: {message.Subject}",
          ct
        );
        break;
    }
  }

  private async Task HandleMessageDeleteAsync(
    ServiceBusReceivedMessage message,
    ProcessMessageEventArgs args,
    CancellationToken ct = default
  )
  {
    DeleteDocumentMessage? payload = await ReadPayloadAsync<DeleteDocumentMessage>(args, ct);

    if (payload is null)
      return;

    logger.InfromationProcessWorker(message.MessageId, message.DeliveryCount, payload.DocumentId);

    await ExecuteWithRetriesAsync(
      args,
      work: async (processor, ct) =>
      {
        var result = await processor.DeleteAsync(payload.DocumentId, ct);
      }
    );
  }

  private async Task HandleMessageIngestAsync(
    ServiceBusReceivedMessage message,
    ProcessMessageEventArgs args,
    CancellationToken ct = default
  )
  {
    IngestDocumentMessage? payload = await ReadPayloadAsync<IngestDocumentMessage>(args, ct);

    if (payload is null)
      return;

    logger.InfromationProcessWorker(message.MessageId, message.DeliveryCount, payload.DocumentId);

    await ExecuteWithRetriesAsync(
      args,
      work: async (procesor, ct) =>
      {
        var result = await procesor.ProcessAsync(payload.DocumentId, ct);
        if (result == ProcessResultEnum.NotFound)
          logger.DocumentNotFound(payload.DocumentId);
      },
      onRetriesExhausted: async ex =>
      {
        await TryMarkAsFailedAsync(payload.DocumentId, ex.Message, ct);
      }
    );
  }

  private async Task ExecuteWithRetriesAsync(
    ProcessMessageEventArgs args,
    Func<IDocumentProcessor, CancellationToken, Task> work,
    Func<Exception, Task>? onRetriesExhausted = null
  )
  {
    var ct = args.CancellationToken;
    var message = args.Message;

    try
    {
      await using var scope = factory.CreateAsyncScope();
      var serviceProcessor = scope.ServiceProvider.GetRequiredService<IDocumentProcessor>();

      await work(serviceProcessor, ct);
      await args.CompleteMessageAsync(message, ct);
    }
    catch (Exception ex) when (!ct.IsCancellationRequested)
    {
      if (message.DeliveryCount >= options.Value.MaxDeliveryCount)
      {
        if (onRetriesExhausted is not null)
          await onRetriesExhausted(ex);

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

  private static async Task<T?> ReadPayloadAsync<T>(
    ProcessMessageEventArgs args,
    CancellationToken ct = default
  )
    where T : class, IDocumentMessage
  {
    T? payload;

    try
    {
      payload = args.Message.Body.ToObjectFromJson<T>();
    }
    catch (JsonException)
    {
      payload = null;
    }

    if (payload is null || payload.DocumentId == Guid.Empty)
    {
      await args.DeadLetterMessageAsync(
        args.Message,
        "InvalidPayload",
        "El body no es un IngestDocumentMessage válido",
        ct
      );

      return null;
    }

    return payload;
  }

  private Task HandleErrorAsync(ProcessErrorEventArgs args)
  {
    logger.ErrorProcessWorker(args.Exception.Message, args.ErrorSource, args.EntityPath);
    return Task.CompletedTask;
  }
}
