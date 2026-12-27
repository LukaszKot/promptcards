namespace PromptCards.Scheduling;

public sealed record QueueDeck(Guid Id, Guid? ParentId, QueueOptions Options, int NewDone, int ReviewsDone);
