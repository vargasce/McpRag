using Azure.Messaging.ServiceBus;
using Kb.Core.Abstractions;
using Kb.Core.Messaging;
using Microsoft.Extensions.Options;

namespace Kb.Infrastructure.AzureBus;

public sealed class ServiceBusIngestQueue(
  ServiceBusClient client,
  IOptions<MessagingOptions> options
) : IIngestQueue, IAsyncDisposable
{
  private readonly ServiceBusSender _sender = client.CreateSender(options.Value.IngestQueue);

  public Task EnqueueAsync(Guid documentId, string contentHash, CancellationToken ct = default)
  {
    var message = new ServiceBusMessage(
      BinaryData.FromObjectAsJson(new IngestDocumentMessage(documentId))
    )
    {
      ContentType = "application/json",
      Subject = MessagingTypes.SubjectIngest,
      MessageId = $"{documentId}:{contentHash}",
    };

    return _sender.SendMessageAsync(message, ct);
  }

  public Task EnqueueDeleteAsync(Guid documentId, CancellationToken ct = default)
  {
    var message = new ServiceBusMessage(
      BinaryData.FromObjectAsJson(new DeleteDocumentMessage(documentId))
    )
    {
      ContentType = "application/json",
      Subject = MessagingTypes.SubjectDelete,
      MessageId = $"delete-{documentId}",
    };

    return _sender.SendMessageAsync(message, ct);
  }

  public ValueTask DisposeAsync() => _sender.DisposeAsync();
}
