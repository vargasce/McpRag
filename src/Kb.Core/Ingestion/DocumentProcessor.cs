using Kb.Core.Abstractions;
using Kb.Core.Domain;
using Kb.Core.Dtos;
using Kb.Core.Enums;
using Kb.Core.ExceptionCustom;
using Kb.Core.Utils;
using Microsoft.Extensions.Logging;

namespace Kb.Core.Ingestion;

public sealed class DocumentProcessor(
  IChunkingManager _chunking,
  ILogger<DocumentProcessor> _logger,
  IKnowledgeStore _store,
  IDocumentRepository repo
) : IDocumentProcessor
{
  public async Task<ProcessResultEnum> ProcessAsync(Guid documentId, CancellationToken ct = default)
  {
    var document = await repo.GetDocumentDomainAsync(documentId, ct);

    if (document is null || document.Content is null)
      return ProcessResultEnum.NotFound;

    var hash = EncodingUtil.EncodeSha256(document.Content);

    if (!document.RequireProccess(hash))
      return ProcessResultEnum.Skipped;

    document.MarkProccess();

    await repo.SaveChangesAsync(ct);

    return await CreateAndSaveChunking(document, hash, ct);
  }

  public async Task<ProcessResultEnum> DeleteAsync(Guid documentId, CancellationToken ct = default)
  {
    var document = await repo.GetDocumentDomainAsync(documentId, ct);
    if (document is null)
      return ProcessResultEnum.NotFound;

    if (document.StatusDocument != StatusDocumentEnum.Delete)
      return ProcessResultEnum.Skipped;

    await _store.DeleteDocumentAsync(documentId, ct);

    repo.Remove(document);

    await repo.SaveChangesAsync(ct);

    return ProcessResultEnum.Processed;
  }

  public async Task MarkAsFailedAsync(
    Guid documentId,
    string reason,
    CancellationToken ct = default
  )
  {
    var document = await repo.GetDocumentDomainAsync(documentId, ct);
    if (document is null)
      return;

    document.MarkError($"Re intentos agotados: {reason}");
    await repo.SaveChangesAsync(ct);
  }

  private async Task<ProcessResultEnum> CreateAndSaveChunking(
    Document document,
    string hash,
    CancellationToken ct = default
  )
  {
    try
    {
      var chunks = _chunking
        .FragmentMarkDown(document.Content)
        .Select(
          (parte, i) =>
            new Chunk(i, Path.GetFileName(document.RelativePath), parte.section, parte.text)
        )
        .ToList();

      var chunkVectors = await _chunking.GetChunkVectors(chunks, document, ct);

      await _chunking.SaveChunckQdrant(chunkVectors, document, ct);

      document.MarkComplete(hash, document.Content, chunks.Count);
    }
    catch (PermanentProcessorException ex)
    {
      _logger.ErrorProcesando(ex, document.RelativePath);
      document.MarkError(ex.Message);
      await repo.SaveChangesAsync(ct);
      return ProcessResultEnum.PermanentFailure;
    }
    catch (Exception ex) when (!ct.IsCancellationRequested)
    {
      _logger.ErrorProcesando(ex, document.RelativePath);
      document.RegisterTrasientError(ex.Message);
      await repo.SaveChangesAsync(ct);
      throw;
    }

    await repo.SaveChangesAsync(ct);

    return ProcessResultEnum.Processed;
  }
}
