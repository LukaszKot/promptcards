namespace PromptCards.Learning.Application.Search;

public static class LearningFunctions
{
    public static int? SecondsBetween(DateTimeOffset? start, DateTimeOffset end) =>
        throw new InvalidOperationException($"{nameof(SecondsBetween)} only works in a database query.");
}
