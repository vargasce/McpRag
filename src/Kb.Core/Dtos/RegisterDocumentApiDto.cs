using System.ComponentModel.DataAnnotations;

namespace Kb.Core.Dtos;

public sealed record RegisterDocumentRequestDto(
  [Required, MaxLength(400)] string RelativePath,
  [Required, MaxLength(100)] string Category,
  [MaxLength(300)] string? Title,
  [Required] string Content
);

public sealed record RegisterDocumentResponseDto(Guid DocumentId, string Status);
