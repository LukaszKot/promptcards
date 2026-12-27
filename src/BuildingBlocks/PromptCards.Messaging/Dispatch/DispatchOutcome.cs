namespace PromptCards.Messaging.Dispatch;

public enum DispatchOutcome
{
    Completed,
    Unsettled,
    DeadLettered,
}
