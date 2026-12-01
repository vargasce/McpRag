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

  [LoggerMessage(Level = LogLevel.Information, Message = "Document not found by : {documentId}.")]
  public static partial void DocumentNotFound(this ILogger logger, Guid documentId);

  [LoggerMessage(
    Level = LogLevel.Error,
    Message = "Error con re intentos pendientes, ExMessage: {message}, MessageId: {messageId}, DeliveryCount: {deliveryCount}"
  )]
  public static partial void TransientError(
    this ILogger logger,
    string message,
    string messageId,
    int deliveryCount
  );

  [LoggerMessage(
    Level = LogLevel.Error,
    Message = "Error con re intentos pendientes, ExMessage: {message}, MessageId: {documentId}"
  )]
  public static partial void MarkAsFailedError(
    this ILogger logger,
    string message,
    Guid documentId
  );
}
