namespace Kb.Core.Dtos;

public sealed record RegistryResultDto(Guid DocumentId, bool RequiresProcessing, string Hash);
