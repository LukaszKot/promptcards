namespace PromptCards.Api.Controllers.Requests;

public sealed record UpdateDeckRequest
{
    public string? Name { get; init; }

    public Guid? ParentId
    {
        get;
        init
        {
            field = value;
            MovesDeck = true;
        }
    }

    public Guid? PresetId { get; init; }

    public string? Description { get; init; }

    internal bool MovesDeck { get; private init; }
}
