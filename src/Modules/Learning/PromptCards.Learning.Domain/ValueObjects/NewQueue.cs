namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record NewQueue
{
    private NewQueue(int front, int end) => (Front, End) = (new NewPosition(front), new NewPosition(end));

    public NewPosition Front { get; }

    public NewPosition End { get; }

    public static NewQueue Around(int? lowest, int? highest) => new((lowest ?? 1) - 1, (highest ?? 0) + 1);

    public NewPosition FrontBefore(int cards) => throw new NotImplementedException();

    public NewPosition EndAfter(int cards) => new(End.Value + cards);
}
