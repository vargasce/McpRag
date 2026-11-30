using Kb.Core.Dtos;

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
}
