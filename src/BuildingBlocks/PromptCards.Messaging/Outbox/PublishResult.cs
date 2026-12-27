namespace PromptCards.Messaging.Outbox;

public readonly record struct PublishResult(int Sent, int Failed);
