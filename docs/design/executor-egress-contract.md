# Executor Egress Contract (Frozen)

**Status:** frozen input for the executor-egress refactor.
**Authority:** this document, until superseded by ADR-0001. Code that disagrees with this document is the defect.

Every work package quotes its signatures from here verbatim. Paraphrasing is a contract change.

---

## Problem being fixed

An executor handler could put a value into the graph three different ways, and nothing said which was correct:

- **auto-send** — MAF sends a non-void handler's return value on the executor's outgoing edges;
- **auto-yield** — MAF also surfaces that return value as a `WorkflowOutputEvent` (UI);
- **explicit calls** — `SendMessageAsync` / `YieldOutputAsync` inside the handler.

`ExecutorOutputPolicy` disabled auto-yield only, so auto-send stayed on. The result was one defect class with two observed instances:

1. `NewCaseExecutor` sent a status line *and* returned the signal on an untyped edge, so the classifier ran twice — once on `"New case created with ID: 14037."`.
2. `SentinelExecutorBase` returned `createFallback(...)` on a fault, so fallback prose traversed the edge and became the investigation team's task.

A fallback is operator information. It must never be routable.

---

## Invariants

| ID | Invariant | Enforced by |
| --- | --- | --- |
| I1 | A handler produces exactly one `StepOutcome<T>`. | Handler signature |
| I2 | Only the envelope crosses the graph. Handlers never call `SendMessageAsync`. | No `IWorkflowContext` send in handler bodies; test 6 |
| I3 | `Continue` sends exactly one payload and yields at most one notice. | Envelope |
| I4 | `Halt` yields at most one notice and **sends nothing**. | Envelope |
| I5 | Fault, timeout and null-input resolve to `Halt`. A fallback is never a payload. | Envelope |
| I6 | Cancellation propagates as `OperationCanceledException`, on every path. | Envelope |
| I7 | MAF auto-send and auto-yield are both disabled for every Sentinel executor. | `ExecutorOutputPolicy` |
| I8 | Every yielded output type is declared with `[YieldsOutput]`; every crossed payload type with `[SendsMessage]`. | MAF generator, at build |
| I9 | `Id` equals `nameof(T)` for every executor. | Constructor chaining; test 6 |

---

## `StepOutcome<T>` — `SentinelCore.Orchestrations.Workflows.Executors`

```csharp
/// <summary>
///     The single value an executor handler returns. The envelope in <see cref="SentinelExecutorBase" />
///     performs all egress: <see cref="Continue" /> sends one payload along the executor's edges and may
///     yield one user-visible notice; <see cref="Halt" /> sends nothing and may yield one notice.
/// </summary>
/// <typeparam name="T">The payload type carried along the executor's outgoing edges.</typeparam>
public sealed class StepOutcome<T>
{
    /// <summary><see langword="true" /> when the payload crosses the graph; <see langword="false" /> when the step halts.</summary>
    public bool IsContinue { get; }

    /// <summary>The payload to send. Non-null exactly when <see cref="IsContinue" /> is <see langword="true" />.</summary>
    public T? Payload { get; }

    /// <summary>Optional operator-visible notice text. The envelope constructs the message.</summary>
    public string? Notice { get; }

    /// <summary>Continues the graph with <paramref name="payload" />.</summary>
    public static StepOutcome<T> Continue(T payload, string? notice = null);

    /// <summary>Halts the branch. Nothing is sent; only <paramref name="notice" /> may reach the operator.</summary>
    public static StepOutcome<T> Halt(string? notice = null);
}
```

`Payload` is typed `T?` so `Halt` can exist for reference-type `T`. The envelope treats `IsContinue` as the discriminator and never reads `Payload` otherwise. A notice is **text, not a message**: the envelope owns message construction and stamping, so a handler cannot shape operator text into a routable value.

---

## Envelope — `SentinelExecutorBase`

Two overloads. A handler is `void` (`ValueTask`): MAF's route generator derives the send type from `[SendsMessage]`, not the return, so the handler body carries no routable value at all.

```csharp
/// <summary>
///     The canonical execution envelope. Validates input, runs <paramref name="body" />, and performs the
///     outcome's egress: exactly one send for <see cref="StepOutcome{T}.Continue" />, none for a halt.
/// </summary>
/// <param name="input">The inbound message, or <see langword="null" />.</param>
/// <param name="context">The workflow context.</param>
/// <param name="body">The executor's behaviour. Returns the outcome; never performs egress itself.</param>
/// <param name="haltNotice">The notice yielded when input is null, the body faults, or the body times out.</param>
/// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
/// <returns>The payload sent, or <see langword="default" /> on a halt. The return is inert to MAF.</returns>
protected async ValueTask<TResult?> RunAsync<TInput, TResult>(
    TInput? input,
    IWorkflowContext context,
    Func<IWorkflowContext, CancellationToken, ValueTask<StepOutcome<TResult>>> body,
    string haltNotice,
    CancellationToken cancellationToken);

/// <summary>Void variant for handlers whose payload type is irrelevant.</summary>
protected async ValueTask RunAsync<TInput>(
    TInput? input,
    IWorkflowContext context,
    Func<IWorkflowContext, CancellationToken, ValueTask<StepOutcome<object?>>> body,
    string haltNotice,
    CancellationToken cancellationToken);
```

`createFallback` is deleted from the base. Fault and timeout text comes from `haltNotice`, which each executor supplies.

---

## Envelope decision table

| Condition | Send | Yield | Return |
| --- | --- | --- | --- |
| input is `null` | no | `haltNotice` | `default` |
| `body` → `Continue(p, n)` | `p` | `n`, when non-null | `p` |
| `body` → `Halt(n)` | no | `n`, when non-null | `default` |
| `body` throws `TimeoutException` | no | `haltNotice` | `default` |
| `body` throws `OperationCanceledException` | — | — | rethrow |
| `body` throws anything else | no | `haltNotice` | `default` |

A fault report goes to `Reporter.ReportError` with the existing structured fault record. Egress failure (a throwing send or yield) is reported at warning severity and never fails the step, except `OperationCanceledException`, which propagates.

---

## `InvestigationObjective` — `SentinelCore.Contracts.Contracts`

A pure transport DTO. No EF attributes. No `System.Text.Json` attributes. `[Description]` is `System.ComponentModel` and is retained: it is the schema's documentation channel.

```csharp
/// <summary>
///     The structured statement of what a case must answer, derived from its signal.
/// </summary>
/// <remarks>
///     Authored by the classifier agent, consumed by the investigation team. Case identity and
///     timestamps are owned by the Case Flow Engine and are not part of this contract.
/// </remarks>
public sealed class InvestigationObjective
{
    [Description("The original signal that entered the system.")]
    public required string OriginalSignal { get; init; }

    [Description("A concise summary of the signal and what it may indicate.")]
    public required string SignalSummary { get; init; }

    [Description("The subsystem that generated the signal.")]
    public required string Source { get; init; }

    [Description("The kind of source: event log, security alert, application log, file log, anomaly detector.")]
    public required string SourceType { get; init; }

    [Description("The severity of the signal: low, medium, high, or critical.")]
    public string Severity { get; init; } = "low";

    [Description("Questions the investigation should answer.")]
    public IReadOnlyList<string> InvestigationQuestions { get; init; } = [];
}
```

Dropped from the current type: `Id`, `TimeStamp`, `[JsonPropertyName]`, `[JsonRequired]`, `[DatabaseGenerated]`, `[Table]`, `[Key]`, `[Column]`, `[Display]`. The four `required` members are the required-field set; `Severity` and `InvestigationQuestions` are optional. Required-field enforcement is the classification service's job, not the deserializer's: a missing field becomes `Rejected`, never a thrown `JsonException`.

---

## `ClassificationRequest` — `SentinelCore.Contracts.Contracts`

```csharp
/// <summary>
///     The investigation branch's typed handoff: the signal to classify, plus the case it belongs to.
/// </summary>
/// <param name="Signal">The signal created by <c>NewCaseExecutor</c>. Must not be <see langword="null" />.</param>
/// <param name="CaseId">The case identifier the Case Flow Engine assigned.</param>
public sealed record ClassificationRequest(ChatMessage Signal, int CaseId);
```

The edge is `AddEdge<ClassificationRequest>(NewCaseExecutor, SignalClassifierExecutor)`. A status line cannot traverse it, because a status line is not a `ClassificationRequest`.

---

## `ClassificationOutcome` and `IObjectiveClassificationService`

Namespace `SentinelCore.Orchestrations.Abstractions`.

```csharp
/// <summary>The result of one classification attempt.</summary>
public abstract record ClassificationOutcome
{
    private ClassificationOutcome() { }

    /// <summary>A validated objective.</summary>
    /// <param name="Objective">The objective. Never <see langword="null" />.</param>
    public sealed record Succeeded(InvestigationObjective Objective) : ClassificationOutcome;

    /// <summary>The classifier produced no usable objective.</summary>
    /// <param name="Reason">An operator-readable reason.</param>
    public sealed record Rejected(string Reason) : ClassificationOutcome;
}

/// <summary>Classifies one signal into an <see cref="InvestigationObjective" />.</summary>
public interface IObjectiveClassificationService
{
    /// <summary>
    ///     Classifies <paramref name="signal" />. Owns prompt assembly, the schema-bound agent call,
    ///     the per-call timeout, required-field validation, and one corrective retry.
    /// </summary>
    /// <param name="signal">The signal to classify.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns><see cref="ClassificationOutcome.Succeeded" /> or <see cref="ClassificationOutcome.Rejected" />.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken" /> is cancelled.</exception>
    ValueTask<ClassificationOutcome> ClassifyAsync(ChatMessage signal, CancellationToken cancellationToken = default);
}
```

`ClassifyAsync` never returns a `ChatMessage`, so text can never be mistaken for an objective. It never throws for model or parse failures — a bad response is `Rejected`. Retry: exactly one, only for a response missing required fields, reported at warning severity.

---

## Migration map

| Executor | Today | After |
| --- | --- | --- |
| `ProvenanceGateExecutor` | returns `ChatMessage?`, `null` dead-ends | `Continue(msg)` / `Halt(notice)` |
| `SafetyExecutor` | returns tagged `ChatMessage` | `Continue(tagged)` |
| `SafetyReviewExecutor` | returns `ChatMessage` | `Continue(msg, notice)` |
| `WhiteListExecutor` | returns `null` on suppression | `Halt(notice)` |
| `PatternCheckExecutor` | pass-through | `Continue(msg)` |
| `SecurityGate` | returns `null` on rejection | `Halt(notice)` |
| `ChatTypeRouterExecutor` | returns `null` for no route | `Halt(notice)` |
| `NewCaseExecutor` | send + return | `Continue(new ClassificationRequest(msg, caseId), status)` |
| `SignalClassifierExecutor` | send + yield + return | service outcome → `Continue(objective)` / `Halt(reason)` |
| `SubWorkflowExecutor` | returns report | `Continue(report)` |
| `PersistEvidence` | send + yield + return (double emission) | `Continue(msg)` once |
| `DirectAnswerExecutor` | yields + returns (double emission) | `Continue(answer, answer.Text)` — one message, not two |
| `TheCoreExec` | returns `InvestigationObjective` | deleted (unwired) |
| `CaseUpdateExecutor` | throws `NotImplementedException` | deleted |
| `MoreInformationExecutor` | unwired | deleted |
| `EscalatedExecutor` | silent terminal sink | deleted; the safety-review branch terminates at its own notice |

`Halt` replaces `return null`. A `null` return currently means "dead-end" through MAF's null-send behaviour; `Halt` says so explicitly and carries the operator notice that today is emitted separately.

Each executor declares its outbound payload with `[SendsMessage]` and any yielded type with `[YieldsOutput]`. The attribute is load-bearing: with auto-send disabled, MAF routes only the types the executor declares, so a missing declaration means a send that goes nowhere.

---

## Verification contract

Six tests, in `projects/SentinelCore.Tests`. Each names the invariant it locks.

| # | Test | Invariant |
| --- | --- | --- |
| 1 | Two-executor parent; exactly one message reaches the classifier | I1, I2, I3 |
| 2 | Classifier fault leaves the downstream sink uninvoked | I4, I5 |
| 3 | `Rejected` outcome yields a notice and sends nothing | I4 |
| 4 | DTO round-trip pins property names and the required-field set | DTO contract |
| 5 | A stalled agent call observes cancellation through its token | I6 |
| 6 | Reflection: no `[MessageHandler]` returns a value the envelope could route; no handler calls `SendMessageAsync`; `Id == nameof(T)` | I1, I2, I9 |

Tests 1, 2 and 6 are red before the envelope migration and green after. Test 4 replaces `[JsonRequired]` as the drift guard.

---

## Out of scope, tracked separately

- Dropping the orphan `dbo.InvestigationObjective` table (the EF entity is removed with the DTO move; the table drop is its own change).
- `CustomGroupWorkflow` convergence onto `IObjectiveClassificationService` is in scope for the service work package, not the envelope work package.
