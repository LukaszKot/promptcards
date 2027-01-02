# ADR-0005: FSRS-6 in C#, validated by conformance vectors

**Date**: 2026-12-24
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-213

## Context

PromptCards keeps Anki's scheduling behaviour: FSRS-6 with learning steps, fuzz and load balancing (spec §5). The server runs the only scheduler, and it computes up to four outcomes, three levels deep, for every item in a study pack (spec §6.1). ADR-0002 makes `PromptCards.Scheduling` a pure library that depends on nothing outside the .NET runtime. v1 uses the default parameters, so it needs the scheduler but not the FSRS optimiser.

The state of FSRS upstream, checked on 2026-12-24:

- **There is no official .NET FSRS library.** The FSRS project's list of implementations (awesome-fsrs) has no .NET entry. Community packages exist on NuGet (Alternative 3).
- **Anki 26.11 uses FSRS-6**, through `fsrs-rs` 6.6.2.
- **`ts-fsrs` 6.x defaults to FSRS-7.** 5.4.2 is the last 5.x release, and it implements FSRS-6.
- **Licences differ.** This repo is MIT. `ts-fsrs` is MIT and `fsrs-rs` is BSD-3-Clause, but Anki's own scheduler code, which holds the steps, fuzz and load balancer, is AGPL-3.0.

The two FSRS references also differ in precision. `fsrs-rs` computes in 32-bit floats. `ts-fsrs` computes in 64-bit floats and rounds intermediate results to 8 decimals. Spec §5.4 asked for a match to 4 decimal places, which is too strict once stability reaches thousands of days. We simulated both kinds of rounding on 2,000 random review sequences and compared them with plain 64-bit arithmetic:

| Simulated rounding | Sequences off by more than 4 decimals | Largest relative error in S |
| --- | --- | --- |
| 32-bit floats | 930 | 3.9e-6 |
| 64-bit floats, rounded to 8 decimals | 257 | 2.3e-7 |

## Decision

**FSRS-6 is written in C#**, in `PromptCards.Scheduling`. It uses `double` and has no dependencies. It covers scheduling only, not parameter optimisation.

**Anki's step, fuzz and load-balancer rules are written in C# too**, from spec §5.3, §5.5 and §5.6. No Anki source code is copied or translated, because it's AGPL.

**The rules match Anki's, but the random numbers don't.** The random fraction is seeded from `(promptId, reps)` (spec §5.5), so an individual fuzzed date can differ from the one Anki would pick. The generator must give the same output on every .NET version, so that schedules can be replayed. PA-223 picks it.

**Conformance vectors guard the FSRS-6 maths:**

- They're generated from **`ts-fsrs` 5.4.2**, pinned to that exact version, with fuzz off.
- Each vector is a review sequence with the expected S, D and interval after each answer.
- S and D must match to **4 decimal places or a relative error of 1e-6, whichever is looser**. Intervals must match exactly.
- The vectors and the script that regenerates them are committed. Tests read the committed file, so CI doesn't need Node.
- They cover the FSRS-6 maths only. The steps, fuzz and load balancer are tested with worked examples (PA-222, PA-223).

**The reference wins.** If the spec and the reference disagree on the FSRS-6 maths, the spec is corrected. This has already happened once: spec §5.4 capped post-lapse stability at `S`, while `ts-fsrs` 5.4.2 and `fsrs-rs` 6.6.2 both cap it at `S / e^(w17·w18)`. The spec is fixed together with this ADR.

**PromptCards stays on FSRS-6 until Anki adopts a newer model.** Moving to one needs a new ADR.

**A New prompt given a due date starts with the memory of a first Good answer.** *(amendment proposed by PA-232)*

- "Set due date" (spec §5.8) moves a prompt to Review without an answer, so a New prompt has no stability or difficulty, and FSRS can't schedule its next answer without them.
- It gets `InitialState(Good)`, and the time of the action as its last review, so the days until the next answer count. Reps stay 0, because nothing was answered.
- **Alternatives:** skipping New prompts would leave part of a bulk selection unscheduled. Refusing the request would let one New prompt block all of it.
- **Cost:** the starting memory is a guess. Later answers correct it.

## Alternatives Considered

### Alternative 1: Calling `fsrs-rs` through FFI
- **Pros**: The same code Anki runs, so there are no porting errors in the FSRS maths. The optimiser comes with it.
- **Cons**: A C wrapper to maintain, and a native binary to build for every platform we develop, test and deploy on. It breaks ADR-0002's rule that Scheduling depends only on the .NET runtime.
- **Why not**: It covers only the memory maths, which is a small set of formulas. The steps, fuzz and load balancer aren't in `fsrs-rs`, so we'd write those ourselves anyway.

### Alternative 2: A sidecar service running `fsrs-rs` or `ts-fsrs`
- **Pros**: Uses a reference implementation unchanged, with no native interop.
- **Cons**: A second runtime and container to build, deploy and start from cold. Every answer and pack build would depend on calls to another process, and a pack needs many outcomes.
- **Why not**: Far too much machinery for a few pure functions, and it works against the performance targets in spec §9.4.

### Alternative 3: A community .NET package
- **Pros**: Already written in C#. `Fsrs.Sharp` and `PenCsharpener.FsrsSharp` are MIT and support FSRS-6. `Fsrs.Sharp` is tested against `py-fsrs`.
- **Cons**: `FSRS.Core`, `Fsrs.Sharp`, `FsrsSharp` and `PenCsharpener.FsrsSharp` are small projects with one or two contributors each. They follow `py-fsrs` or `ts-fsrs`, not Anki's step, fuzz and load-balancer rules. Any of them would be Scheduling's first dependency.
- **Why not**: We'd still need the conformance vectors to trust the package, and we'd still write Anki's rules ourselves. It would save only the smallest part of the work.

## Consequences

### Positive
- The scheduler stays pure and deterministic, and is easy to test. It runs wherever .NET runs, with nothing extra to deploy.
- Porting errors in the FSRS maths show up as failing tests against an independent implementation.
- The repo stays MIT.

### Negative
- We maintain our own FSRS code and have to port any later model ourselves.
- Regenerating the vectors needs Node, although CI doesn't.
- Schedules follow Anki's rules but aren't identical to Anki's, because the fuzz seeds and the floating-point precision differ.

### Risks
- **Errors outside the vectors.** The vectors catch only what they exercise, so they must include every rating, same-day answers, lapses, long-overdue prompts and very high stability. The old lapse cap didn't fail in any of the 2,000 random sequences. It shows only for weak prompts that are long overdue, for example S = 0.212 after about 212 days with default parameters.
- **The reference is frozen.** `ts-fsrs` development has moved to 6.x, so 5.4.2 may get no more fixes. If a bug turns up, we compare with the `fsrs-rs` version that Anki uses.
- **The optimiser is a separate problem.** Per-user optimisation comes later (spec §3), and this ADR doesn't cover it. Training is much harder to port than scheduling, so running `fsrs-rs` in the Jobs host may be the better choice there. That needs its own ADR.
