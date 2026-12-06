# ADR-0002: Workflow lifecycle, execution serialization, and nested-run budgets

- **Status:** Accepted
- **Date:** 2026-12-06
- **Refactor:** TheCoreWorkflow lifecycle consolidation, sub-run budgeting, and hygiene remediation

## Context

`TheCoreWorkflow` maintained two competing initialization mechanisms — a `volatile bool _isInitialized`
guarded by a `lock` in `InitializeAsync`, and a separate `_agentInitialized` flag guarded by a
`SemaphoreSlim` inside `EnsureAgentInitializedAsync`. The lock block checked the flag and did nothing
else, providing no actual mutual exclusion against the code path that performed initialization.
Simultaneously, the executor envelope guarantees a named timeout taxonomy (`TimeoutException` →
reported, halt, run alive), while nested sub-workflow runs (the Magentic evidence-gathering team) ran
with no budget of their own — a stalled team silently drained the run-wide `ExecutionTimeout` and
cancelled the whole workflow. Finally, the graph is a stateful singleton whose direct-answer branch
owns one shared `AgentSession`; nothing prevented two concurrent `ExecuteStreamingAsync` calls from
interleaving transcripts.

## Decision

1. **One lifecycle gate.** `_initLock`, `_isInitialized`, `_agentInitialized`, and
   `_initializationGate` are replaced by a single `SemaphoreSlim _lifecycleGate` plus
   `volatile bool _initialized`. Initialization and execution both acquire the gate:
   initialization to make agent creation idempotent and serialized, execution to make runs
   single-flight. The lifecycle is one linear state machine with one authority.

2. **Single-flight execution.** `ExecuteStreamingAsync` acquires the gate before starting the run and
   transfers ownership to `WatchWorkflowStreamAsync`, which releases it in its terminal `finally` —
   after the stream, the run, and the linked CTS are disposed. This protects the shared
   `AgentSession` for the full observable lifetime of a run. Callers needing concurrency must create
   additional orchestration instances; making sessions per-run is a future change requiring its own
   ADR (see Consequences).

3. **Named sub-workflow budget.** `WorkflowBase.SubWorkflowTimeout` (8 minutes) bounds the
   evidence-gathering sub-run via a linked `CancellationTokenSource` with `CancelAfter`. Cancellation
   from the sub-run budget alone — the executor's token not yet cancelled — is reported as a named
   stall and rethrown as `TimeoutException`, resolving into the envelope's existing timeout branch
   (halt with operator notice; run stays alive). Caller cancellation continues to propagate as
   `OperationCanceledException` unchanged.

4. **Cancellation taxonomy on the start path.** `ExecuteStreamingAsync`'s catch chain now
   distinguishes: caller cancellation (propagates unchanged, contract invariant I6), budget-expiry
   cancellation (stall snapshot reported, wrapped as `SentinelCoreExecutionException`), and other
   failures (reported, wrapped). Matches the conventions `ConcurrentGroupTeam` already follows.

5. **One error report per sub-run failure.** Inline `WorkflowErrorEvent`/`ExecutorFailedEvent`
   observations are reported at warning severity as observed facts; the terminal
   "failed and produced no final output" fault remains the single error-level report after the
   envelope's fault handling. Previously every sub-run failure was double-reported.

## Supporting decisions

- Dead safety-agent wiring removed: `AgentPreset.SafetyAgent` was instantiated and bound
  (`BindAsExecutor`) in `TheCoreWorkflow` but never added to any edge — a costly unreachable
  allocation. The safety gate remains the deterministic rule-based `SafetyExecutor`; model-backed
  verdict augmentation would be a semantic change requiring its own ADR. The `agentFactory`
  parameter on `SafetyExecutor` remains an explicitly documented placeholder.
- The handler-body empty-report fallback comment ("try one more time") is inert prose, not behavior;
  the retry policy is deferred to the identity-thread change, where an empty team output becomes a
  halt decision rather than a continue-with-empty-message.
- Sub-run event accumulators are declared outside the bounded try so a budget timeout still lets the
  post-loop reporting inspect partial results.

## Consequences

**Positive**

- The initialization race window is eliminated structurally: one gate, one flag, no second mechanism.
- Concurrent sends can no longer corrupt the shared direct-answer transcript; they serialize.
- A stalled team consumes its own 8-minute budget and produces a named, attributed report; the
  run-wide budget stays reserved for the graph as a whole.
- Cancellation behavior is consistent across the three orchestrations and the envelope contract.

**Negative / accepted**

- Execution is serialized: a second send while a run is active waits for the gate, up to the caller's
  cancellation. This trades throughput for transcript integrity; per-run sessions (scoped workflow
  instances) are the future throughput fix and need their own ADR.
- The sub-run budget does not yet feed partial transcript data into the timeout report (the tracker
  records parent-run events only); improving stall-snapshot fidelity for nested runs is backlog.
- Executor-level early-cancel on fatal participant failure (V4) is deliberately deferred: whether
  partial evidence should be persisted when a team member dies is undecided product behavior.

## Verification

| Test | Guards |
| --- | --- |
| `InitializeAsync_Twice_BuildsOnce` | gate idempotency |
| `ExecuteStreamingAsync_CallerCancelled_PropagatesOCE` | I6 on the start path |
| `ExecuteStreamingAsync_BudgetExpired_ReportsStallAndWraps` | stall reporting taxonomy |
| `RunEvidenceAsync_SubRunStalled_TimeoutsAtSubWorkflowBudget` | named nested budget |
| `ExecuteStreamingAsync_SecondConcurrentSend_Serializes` | single-flight gate |

## Related

- ADR-0001: explicit executor egress (envelope contract, cancellation invariant I6)
- `docs/design/executor-egress-contract.md` — frozen contract this ADR extends, not amends
- `GLOSSARY.md` — Lifecycle Gate, Sub-workflow Budget
