namespace PromptCards.Messaging.Dispatch;

public sealed record IncomingMessage(string MessageId, string Type, string? UserId, string Payload, bool PayloadInOutbox = false);
