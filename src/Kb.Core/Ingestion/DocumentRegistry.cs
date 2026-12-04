using Kb.Core.Abstractions;
using Kb.Core.Domain;
using Kb.Core.Dtos;
using Kb.Core.Enums;
using Kb.Core.Utils;

namespace Kb.Core.Ingestion;

public sealed class DocumentRegistry(IDocumentRepository repo) : IDocumentRegistry
{
  public async Task<RegistryResultDto> RegitryDocument(
    string RelativePath,
    string Category,
    string Title,
    string Content,
    CancellationToken ct = default
  )
  {
    var hash = EncodingUtil.EncodeSha256(Content);

    var document = await repo.GetByPathAsync(RelativePath, ct);

    if (document is null)
    {
      document = Document.CreateDocument(RelativePath, Category, Title, Content);
      repo.AddDocument(document);
      await repo.SaveChangesAsync(ct);
      return new RegistryResultDto(document.DocumentId, true, hash);
    }

    if (!document.RequireProccess(hash))
      return new RegistryResultDto(document.DocumentId, false, hash);

    document.UpdateContent(Content, Category, Title);
    await repo.SaveChangesAsync(ct);

    return new RegistryResultDto(document.DocumentId, true, hash);
  }

  public async Task<DeleteResultEnum> MarkAsDeletedAsync(
    Guid documentId,
    CancellationToken ct = default
  )
  {
    var document = await repo.GetDocumentDomainAsync(documentId, ct);
    if (document is null)
      return DeleteResultEnum.NotFound;

    if (document.StatusDocument == StatusDocumentEnum.Delete)
      return DeleteResultEnum.AlreadyDeleted;

    document.MarkToDelete();

    await repo.SaveChangesAsync(ct);

    return DeleteResultEnum.Deleted;
  }
}
