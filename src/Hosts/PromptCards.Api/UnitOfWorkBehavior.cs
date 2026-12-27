using Mediator;

using PromptCards.SharedKernel.Persistence;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Api;

public sealed class UnitOfWorkBehavior<TMessage, TResponse>(IEnumerable<IUnitOfWork> units)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IBaseCommand
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next(message, cancellationToken);
        if (response is Result { IsFailure: true })
        {
            return response;
        }

        foreach (var unit in units)
        {
            await unit.SaveChangesAsync(cancellationToken);
        }

        return response;
    }
}
