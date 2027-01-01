using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record Answer
{
    public static readonly Error UnknownTimeError = new("answer.unknown-time", "An answer needs the time it was given, in 1970 or later.");

    private Answer()
    {
    }

    public required ClientEventId ClientEventId { get; init; }

    public required ContentVersion ContentVersion { get; init; }

    public required Rating Rating { get; init; }

    public required DateTimeOffset AnsweredAt { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public required AnswerDuration Duration { get; init; }

    public required DeviceId DeviceId { get; init; }

    public static Result<Answer> Create(
        Guid clientEventId,
        int contentVersion,
        Rating rating,
        DateTimeOffset answeredAt,
        DateTimeOffset receivedAt,
        int durationMs,
        string? deviceId)
    {
        var eventId = ClientEventId.Create(clientEventId);
        var version = ContentVersion.Create(contentVersion);
        var time = answeredAt < DateTimeOffset.UnixEpoch ? Result.Failure(UnknownTimeError) : Result.Success();
        var duration = AnswerDuration.Create(durationMs);
        var device = DeviceId.Create(deviceId);

        return Result.Combine(eventId, version, time, duration, device).OnSuccess(() => new Answer
        {
            ClientEventId = eventId.Value,
            ContentVersion = version.Value,
            Rating = rating,
            AnsweredAt = answeredAt < receivedAt ? answeredAt : receivedAt,
            ReceivedAt = receivedAt,
            Duration = duration.Value,
            DeviceId = device.Value,
        });
    }
}
