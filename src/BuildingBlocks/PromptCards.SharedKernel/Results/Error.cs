namespace PromptCards.SharedKernel.Results;

public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.Validation, int? Position = null);
