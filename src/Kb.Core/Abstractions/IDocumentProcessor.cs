using Kb.Core.Enums;

namespace Kb.Core.Abstractions;

public interface IDocumentProcessor
{
  Task<ProcessResultEnum> ProcessAsync(Guid documentId, CancellationToken ct = default);
  Task<ProcessResultEnum> DeleteAsync(Guid documentId, CancellationToken ct = default);
  Task MarkAsFailedAsync(Guid documentId, string reason, CancellationToken ct = default);
}
