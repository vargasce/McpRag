namespace Kb.Core.Abstractions;

public interface IIngestQueue
{
  Task EnqueueAsync(Guid documentId, string contentHash, CancellationToken ct = default);
  Task EnqueueDeleteAsync(Guid documentId, CancellationToken ct = default);
}
