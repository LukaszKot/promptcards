using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.Events;
using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Card : AggregateRoot<CardId>
{
    public static readonly Error ChangeError = new("card.changed", "The card was changed after you read it.", ErrorType.Conflict);

    private readonly List<CardTag> _tags = [];

    private Card(
        CardId id,
        UserId userId,
        DeckId deckId,
        CardType type,
        FirstFieldHash firstFieldHash,
        CardSource source,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
        : base(id)
    {
        UserId = userId;
        DeckId = deckId;
        Type = type;
        FirstFieldHash = firstFieldHash;
        Source = source;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public UserId UserId { get; private set; }

    public DeckId DeckId { get; private set; }

    public CardType Type { get; private set; }

    public CardFields Fields { get; private set; } = new();

    public FirstFieldHash FirstFieldHash { get; private set; }

    public string SearchText { get; private set; } = "";

    public IReadOnlyList<CardTag> Tags => _tags;

    public CardSource Source { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Result<CardWithPrompts> Create(
        UserId userId,
        DeckId deckId,
        CardContent content,
        IEnumerable<RenderedPrompt> rendered,
        IEnumerable<Tag> tags,
        CardSource source,
        NewPosition position,
        DateTimeOffset now)
    {
        var card = new Card(CardId.New(), userId, deckId, content.Type, content.DuplicateKey.Hash, source, now, now)
        {
            Fields = content.Fields,
            SearchText = content.Fields.ToSearchText(),
        };
        card._tags.AddRange(tags.Distinct().Select(tag => new CardTag(card.Id, userId, tag)));
        card.Raise(new CardCreated(card.Id, userId, card.TakeSnapshot(), now));

        return card.CreatePrompts(rendered, position).OnSuccess(prompts => new CardWithPrompts(card, prompts));
    }

    public Result CheckNotChangedSince(DateTimeOffset? readAt) =>
        readAt is null || readAt == UpdatedAt ? Result.Success() : Result.Failure(ChangeError);

    public Result<PromptChanges> CompareWith(CardContent content, IMarkdownRenderer renderer, IHtmlValidator validator) =>
        CardContent.Create(Type, Fields).OnSuccess(current => PromptChanges.Between(current, content, renderer, validator));

    public Result<CardEdit> Edit(
        CardContent content,
        DeckId deckId,
        IEnumerable<Tag> tags,
        IReadOnlyCollection<Prompt> prompts,
        NewQueue queue,
        IMarkdownRenderer renderer,
        IHtmlValidator validator,
        DateTimeOffset now) =>
        CompareWith(content, renderer, validator)
            .OnSuccess(changes => ChangePrompts(changes, prompts, queue, now))
            .OnSuccess((CardEdit _) => Update(() => ChangeContent(content) | MoveTo(deckId) | ReplaceTags(tags), now));

    public void Organise(DeckId deckId, IEnumerable<Tag> tags, DateTimeOffset now) => Update(() => MoveTo(deckId) | ReplaceTags(tags), now);

    public bool HasTag(Tag tag) => _tags.Exists(own => own.Tag == tag);

    public void AddTag(Tag tag, DateTimeOffset now) => Update(() => ReplaceTags(_tags.Select(own => own.Tag).Append(tag)), now);

    public void RemoveTag(Tag tag, DateTimeOffset now) => Update(() => ReplaceTags(_tags.Select(own => own.Tag).Where(own => own != tag)), now);

    public void Delete(DateTimeOffset now)
    {
        DeletedAt = now;
        Raise(new CardDeleted(Id, UserId, TakeSnapshot(), now));
    }

    public void DeleteWithDeck(DateTimeOffset now) => DeletedAt = now;

    private CardSnapshot TakeSnapshot() => new(DeckId, Type, Fields, [.. _tags.Select(tag => tag.Tag)]);

    private void Update(Func<bool> change, DateTimeOffset now)
    {
        var before = TakeSnapshot();
        if (change())
        {
            UpdatedAt = now;
            Raise(new CardUpdated(Id, UserId, before, TakeSnapshot(), now));
        }
    }

    private Result<CardEdit> ChangePrompts(PromptChanges changes, IReadOnlyCollection<Prompt> prompts, NewQueue queue, DateTimeOffset now)
    {
        var stored = prompts.ToDictionary(prompt => prompt.Ordinal);
        if (!changes.FitStoredPrompts(stored.Keys))
        {
            return ChangeError;
        }

        var resets = changes.Reset.Select(prompt => stored[prompt.Ordinal].Reset(prompt.Content, queue.Front, now)).ToArray();
        changes.Unchanged.ToList().ForEach(prompt => stored[prompt.Ordinal].Refresh(prompt.Content));

        return Result.Combine(resets)
            .OnSuccess(() => CreatePrompts(changes.Created, queue.End))
            .OnSuccess(created => new CardEdit(
                [.. changes.Reset.Select(prompt => stored[prompt.Ordinal])],
                created,
                [.. changes.Removed.Select(ordinal => stored[ordinal])],
                [.. resets.Select(reset => reset.Value)]));
    }

    private Result<List<Prompt>> CreatePrompts(IEnumerable<RenderedPrompt> rendered, NewPosition position)
    {
        var prompts = rendered.Select(prompt => Prompt.Create(this, prompt.Ordinal, prompt.Content, position)).ToArray();

        return Result.Combine(prompts).OnSuccess(() => prompts.Select(prompt => prompt.Value).ToList());
    }

    private bool ChangeContent(CardContent content)
    {
        if (content.Type == Type && content.Fields == Fields)
        {
            return false;
        }

        Type = content.Type;
        Fields = content.Fields;
        FirstFieldHash = content.DuplicateKey.Hash;
        SearchText = content.Fields.ToSearchText();

        return true;
    }

    private bool MoveTo(DeckId deckId)
    {
        var moved = deckId != DeckId;
        DeckId = deckId;

        return moved;
    }

    private bool ReplaceTags(IEnumerable<Tag> tags)
    {
        var wanted = tags.ToHashSet();
        var removed = _tags.RemoveAll(tag => !wanted.Contains(tag.Tag));
        var added = wanted.Except(_tags.Select(tag => tag.Tag)).Select(tag => new CardTag(Id, UserId, tag)).ToList();
        _tags.AddRange(added);

        return removed + added.Count > 0;
    }
}
