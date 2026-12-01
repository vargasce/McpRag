namespace Kb.Core.ExceptionCustom;

public sealed class PermanentProcessorException(string message) : Exception(message);
