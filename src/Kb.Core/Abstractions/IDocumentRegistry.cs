using Kb.Core.Dtos;
using Kb.Core.Enums;

namespace Kb.Core.Abstractions;

public interface IDocumentRegistry
{
  Task<RegistryResultDto> RegitryDocument(
    string RelativePath,
    string Category,
    string Title,
    string Content,
    CancellationToken ct = default
  );

  Task<DeleteResultEnum> MarkAsDeletedAsync(Guid documentId, CancellationToken ct = default);
}
