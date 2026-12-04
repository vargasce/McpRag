using Kb.Core.Abstractions;

namespace Kb.Core.Messaging;

public sealed record IngestDocumentMessage(Guid DocumentId) : IDocumentMessage;

public sealed record DeleteDocumentMessage(Guid DocumentId) : IDocumentMessage;
