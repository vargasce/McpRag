namespace Kb.Core.Messaging;

public sealed class MessagingOptions
{
  public const string Section = "Messaging";

  public string IngestQueue { get; set; } = "ingest";
  public int MaxDeliveryCount { get; set; } = 3;
}
