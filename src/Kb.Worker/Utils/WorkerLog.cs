using Azure.Messaging.ServiceBus;

namespace Kb.Worker.Utils;

internal static partial class WorkerLog
{
  [LoggerMessage(
    Level = LogLevel.Information,
    Message = "Mensaje {messageId} recibido (entrega {deliveryCount}) para el documento {documentId}"
  )]
  public static partial void InfromationProcessWorker(
    this ILogger logger,
    string messageId,
    int deliveryCount,
    Guid documentId
  );

  [LoggerMessage(
    Level = LogLevel.Information,
    Message = "Error in process worker: {exception}, {errorSource}, {entityPath}"
  )]
  public static partial void ErrorProcessWorker(
    this ILogger logger,
    string exception,
    ServiceBusErrorSource errorSource,
    string entityPath
  );
}
