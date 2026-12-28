using PromptCards.SharedKernel.Domain;

namespace PromptCards.Messaging.UnitTests.TestModules;

public sealed class Widget : AggregateRoot<Guid>
{
    private Widget(Guid id, Guid ownerId)
        : base(id) => OwnerId = ownerId;

    public Guid OwnerId { get; private set; }

    public static Widget Create(Guid ownerId, DateTimeOffset occurredAt)
    {
        var widget = new Widget(Guid.NewGuid(), ownerId);
        widget.Raise(new WidgetCreated(widget.Id, ownerId, occurredAt));

        return widget;
    }

    public void Polish(DateTimeOffset occurredAt) => Raise(new WidgetPolished(Id, occurredAt));
}

public sealed record WidgetCreated(Guid WidgetId, Guid OwnerId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WidgetPolished(Guid WidgetId, DateTimeOffset OccurredAt) : IDomainEvent;
