# ADR-0007: Service Bus queue for module integration events

**Date**: 2026-12-25
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-539

## Context

Modules reach each other only through their `Contracts` (ADR-0002). Until now every transaction stayed inside one module, so no module had to react to a change in another. PA-221 is the first case that does: Identity creates a user on first sign-in and publishes `UserCreated`, and Learning then creates that user's default deck and preset.

Two accepted ADRs assumed this wouldn't be needed:

- ADR-0001 (Alternative 4) turned down an outbox with Service Bus, because the only background work was a fixed nightly batch.
- ADR-0002 lists "no outbox and no cross-module consistency to manage" as a benefit.

The owner decided that events go through an outbox to Azure Service Bus, with eventual consistency, the same approach as Tempo (Tempo ADR-0010) and TaskHive. The outbox, publisher and consumer are PA-540 (ADR-0008). This ADR covers the messaging infrastructure they run on.

The API scales to zero (`min_replicas = 0`), so when a message arrives, something has to wake it.

## Decision

PromptCards owns one **Azure Service Bus namespace on the Basic tier**, with one queue, `integration-events`. Both are in `infra/main/service_bus.tf` and applied by CI only.

This supersedes the two points above in ADR-0001 and ADR-0002. The rest of both ADRs stands. In particular, the nightly and migrate jobs stay as Container Apps Jobs, and Stats still reads Learning synchronously.

### Namespace and queue

- The name is `sb-promptcards-<random suffix>`, because namespace names are global. It lives in `rg-promptcards`, in Poland Central.
- It belongs to PromptCards and isn't shared with Tempo or TaskHive.
- There's one queue for every module's integration events. Basic has no topics, so the API's consumer (PA-540) reads the queue and dispatches each event to the modules that handle it.
- The queue keeps Service Bus's defaults: a 1-minute lock, 10 deliveries before dead-lettering, and Basic's longest message time-to-live (14 days).

### Access is Entra only

- `local_auth_enabled = false`, so the namespace accepts no SAS keys or connection strings. Azure still generates the keys, and the azurerm provider stores them in Terraform state, which is in platform's private storage account. This is an accepted exception to "no secrets in state" (spec §9.4), because the keys don't work while SAS is off.
- `id-promptcards-api` has three roles, each scoped to the queue:
  - **Azure Service Bus Data Sender**, for the outbox publisher;
  - **Azure Service Bus Data Receiver**, for the consumer;
  - **Azure Service Bus Data Owner**, for the scale rule. KEDA reads the queue's message count through Service Bus's management API, which needs Manage rights. Sender and Receiver don't include them.
- The API gets the namespace's hostname, the queue name and its identity's client ID as plain settings: `ServiceBus__FullyQualifiedNamespace`, `ServiceBus__QueueName` and `ServiceBus__ClientId`. They aren't secrets.
- The Jobs identity gets no access, because the jobs don't publish events.

### The API wakes on messages

`ca-promptcards-api` has two scale rules:

- **`http`**: 10 concurrent requests, the same as the Container Apps default. Container Apps applies its default HTTP rule only when an app has no rules. Without this rule, requests would no longer wake the API once the queue rule is added.
- **`integration-events`**: a KEDA `azure-servicebus` rule on the queue, authenticated as `id-promptcards-api`. KEDA checks the queue every 30 seconds, so a message wakes a stopped API within about 30 seconds plus the start-up time.

`min_replicas = 0` and `max_replicas = 1` are unchanged. A replica stops 300 seconds after the queue is empty and HTTP traffic has stopped.

### Cost

Basic has no base fee. It costs $0.05 per million operations.

- KEDA's checks come to about 86,000 a month, if they are billed at all.
- The consumer receives only while a replica runs.
- `UserCreated` is sent once per user.

That's well under a million operations a month, so the expected cost is **at most $0.05 a month**. Idle compute stays at zero.

## Alternatives Considered

### Alternative 1: Service Bus Standard tier
- **Pros**: topics and subscriptions, so each module could have its own subscription; duplicate detection; transactions.
- **Cons**: a base fee of about $10 a month, whether or not it's used.
- **Why not**: one queue and an in-API dispatcher are enough for a modular monolith in one process. PA-540 handles duplicates in the consumers.

### Alternative 2: Azure Storage Queues
- **Pros**: cheaper still.
- **Cons**: no dead-letter queue, a 64 KB message limit, and a different client from Tempo's and TaskHive's.
- **Why not**: the owner chose Service Bus, so that the portfolio's backends use one approach.

### Alternative 3: In-process events, or a direct call through `Learning.Contracts`
- **Pros**: no new resource, no cost, no delay.
- **Cons**: if the API stops between saving the user and creating the defaults, the defaults are lost. Nothing wakes a stopped API to finish the work. A direct call also makes Identity depend on Learning.
- **Why not**: the owner chose an outbox with a broker, so that delivery survives crashes and scale-to-zero.

### Alternative 4: A separate identity for the scale rule
- **Pros**: `id-promptcards-api` would keep only Sender and Receiver.
- **Cons**: the scale rule's identity must also be attached to `ca-promptcards-api`, so code in the container could still get its tokens. It adds one more identity.
- **Why not**: the separation would be mostly on paper.

## Consequences

### Positive
- Modules react to each other's events without references beyond `Contracts`. Delivery survives crashes and a scaled-to-zero API.
- There are no working keys to protect or rotate.
- Idle cost stays at zero.

### Negative
- Cross-module changes are eventually consistent. While the API is stopped, an event can take about 30 seconds plus a cold start to be handled.
- `id-promptcards-api` holds Data Owner on the queue, more than sending and receiving need.
- A message that nothing completes keeps a replica running, and billed, until it's dead-lettered.

### Risks
- **Database allowance.** Handling an event also wakes the database, and the free allowance has a thin margin (ADR-0001). Sign-up events are rare, so the effect is negligible today. PA-540's publisher must not keep the database awake by polling it while the API is idle.
- **The scale rule can't authenticate.** RBAC can take minutes to propagate, so a revision created right after the role assignment may sit in "Processing". The container app depends on the role assignments. If the first revision still hangs, re-run the apply or restart the revision once the roles have propagated.
- **The subscription must have `Microsoft.ServiceBus` registered.** CI's identity is scoped to the resource group and can't register resource providers. It was registered when this ADR was written.
- **Messages left in the queue.** Until PA-540 adds the consumer, nothing reads the queue. A test message keeps the API running until it's removed.
