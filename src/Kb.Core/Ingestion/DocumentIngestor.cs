using Kb.Core.Abstractions;
using Kb.Core.Utils;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kb.Core.Ingestion;

public sealed class DocumentIngest(
  MarkdownSourceFile _source,
  IServiceScopeFactory _factory,
  ILogger<DocumentIngest> _logger
) : IDocumentIngest
{
  public async Task ProcessIngestAsync(CancellationToken ct = default)
  {
    _logger.LogInformation("Init ingest.");

    await foreach (var entry in _source.ReadFilesAsync(ct))
    {
      await using var scope = _factory.CreateAsyncScope();
      var documentRegistry = scope.ServiceProvider.GetRequiredService<IDocumentRegistry>();
      var documentProcesor = scope.ServiceProvider.GetRequiredService<IDocumentProcessor>();

      var document = await documentRegistry.RegitryDocument(
        entry.RelativePath,
        entry.Category,
        entry.Title,
        entry.Content,
        ct
      );

      if (document.RequiresProcessing)
        await documentProcesor.ProcessAsync(document.DocumentId, ct);
      else
        _logger.SinCambios("No se detecto cambio para procesar.");
    }

    _logger.LogInformation("Finish ingest.");
  }
}
