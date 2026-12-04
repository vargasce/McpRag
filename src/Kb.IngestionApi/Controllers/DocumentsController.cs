using Kb.Core.Abstractions;
using Kb.Core.Dtos;
using Kb.Core.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Kb.IngestionApi.Controllers;

[ApiController]
[Route("documents")]
public class DocumentsController(
  IDocumentRepository repo,
  IDocumentRegistry registry,
  IIngestQueue queue
) : ControllerBase
{
  [HttpPost]
  [ProducesResponseType<RegisterDocumentResponseDto>(StatusCodes.Status202Accepted)]
  [ProducesResponseType<RegisterDocumentResponseDto>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  public async Task<IActionResult> RegisterAsync(
    RegisterDocumentRequestDto request,
    CancellationToken ct = default
  )
  {
    var document = await registry.RegitryDocument(
      request.RelativePath,
      request.Category,
      request.Title ?? "No definido",
      request.Content,
      ct
    );

    if (!document.RequiresProcessing)
      return Ok(new RegisterDocumentResponseDto(document.DocumentId, "SinCambios"));

    await queue.EnqueueAsync(document.DocumentId, document.Hash, ct);

    return AcceptedAtAction(
      "GetStatus",
      new { id = document.DocumentId },
      new RegisterDocumentResponseDto(document.DocumentId, "Encolado")
    );
  }

  [HttpGet("{id:guid}")]
  [ProducesResponseType<DocumentStatusDto>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  public async Task<IActionResult> GetStatusAsync(Guid id, CancellationToken ct)
  {
    var status = await repo.GetDocumentStatusAsync(id, ct);
    return status is null ? NotFound() : Ok(status);
  }

  [HttpDelete("{id:guid}")]
  [ProducesResponseType<RegisterDocumentResponseDto>(StatusCodes.Status202Accepted)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken ct = default)
  {
    var result = await registry.MarkAsDeletedAsync(id, ct);

    if (result == DeleteResultEnum.Deleted)
      await queue.EnqueueDeleteAsync(id, ct);

    return result switch
    {
      DeleteResultEnum.NotFound => NotFound(),
      DeleteResultEnum.AlreadyDeleted => NoContent(),
      DeleteResultEnum.Deleted => Accepted(
        $"/documents/{id}",
        new DeleteDocumentResponseDto(id, "Encolado")
      ),
      _ => throw new ArgumentOutOfRangeException(result.ToString(), result, null),
    };
  }
}
