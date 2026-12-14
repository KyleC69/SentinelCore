# Fan-In Inlet Component Design

**Status:** design only. The admission boundary, source policy, correlation, quota, and headless host described here are not implemented. The key-identification change they depend on is implemented and recorded in [ADR-0002](ADR/0002-key-identified-provenance.md).

## Objective

SentinelCore accepts input from the operator UI and nothing else. Authorized automated systems have no approved way in, and the trust model cannot describe them if they did: one shared key, a compile-time source registry, no key identity on the stamp, and process-local replay detection.

The Inlet admits those systems without becoming a second pipeline. It terminates transport, authenticates the caller, maps identity to a registered **Signal Source**, applies source policy, stamps **Provenance**, and hands the message to the existing graph at its first gate. Fan-in is many entry points into one pipeline, never many pipelines.

## Position in the pipeline

```mermaid
flowchart LR
	U["Operator UI"] --> P["Provenance Gate"]
	I["Inlet<br/>authenticate, policy, stamp"] --> P
	P --> S["Security Gate"]
	S --> G["Safety Gate"]
	G --> R["Chat type routing"]
	R --> D["Direct Answer"]
	R --> C["Case creation"]
```

The critical property is not the shape of the inlet but what it cannot do: it has no route that skips Provenance or the Safety Gate, and it cannot create a Case without passing both.

## Admission decisions

1. **One admission path.** Terminate transport, authenticate, resolve the Source, apply policy, stamp, enqueue, enter the graph. Admission returns accepted, or rejected with a reason recorded in Quarantine. It never partially admits.
2. **Authenticate before parsing.** Unauthenticated input must not consume parsing or model work.
3. **Identity, not a claim.** The caller's authenticated identity selects the Source. A caller never declares its own `SourceId`.
4. **Signing at ingress.** The host signs the envelope after authentication, so external systems hold no signing key and provenance reads "the host attests this Source said this". The alternative — every sender holds its own key — is supported by the key registry, but it puts key custody outside the trust boundary and is not the default.
5. **Source policy by verified identity.** Automated sources may submit **Signals** and raise urgency. They may not request a **Direct Answer**, may not dispose of an **Attention Item**, and may not self-declare a route to a model. Policy is keyed on the verified Source pair, never on a stamped chat type.
6. **Correlation before case creation.** A `CorrelationKey` with a dedup window is evaluated before the case creator runs, so five sensors reporting one incident open one Case, not five.
7. **Quota and backpressure.** Per-source quotas feed the work queue. Exhausting quota is a rejection with a reason, never silent loss, and never a backlog that starves the operator's attention surface.
8. **Shared quarantine discipline.** Two entry paths can quarantine concurrently. File names must be collision-free and the directory write-restricted; the single-writer assumption in the current store must be revisited before the inlet ships.
9. **Audit carries source identity.** Every record written on behalf of an inlet message names the Source and the key identifier that signed it.
10. **Durability lives in the headless host.** Retry drain, backlog drain, and reconciliation run where no operator session is required. An inlet hosted only inside the WPF application cannot keep the platform's guarantees when the window is closed.

## Source identity

Sources stay a registry, but the registry becomes data with a lifecycle: add, disable, rotate, revoke. That is a change of an existing invariant (`SentinelSources` is compile-time and has no runtime API), and it is why this design needs its own decision record before code.

The `SourceType` vocabulary already distinguishes local operator, deployed service, external source, and internal. Automated systems are admitted as deployed service or external source according to policy, and system-generated retries use a distinct registered internal Source rather than a new type value.

## Trust tiers

| Capability | Automated Source | Operator |
| --- | --- | --- |
| Submit a Signal, create a Case | yes, after admission and safety | yes |
| Raise `Alerted` | yes | yes |
| Produce a `Blocked` verdict | only through the Safety Gate; never self-declared | yes |
| `AwaitingInput`, `Escalated` | no | yes |
| `Review` to `Complete` | no | yes |
| Disposition of an Attention Item | no | yes |
| `Cancelled`, `Closed` | never | yes |

Automated sources raise urgency. Only a human disposes of it.

## Failure behavior

The inlet is a trust boundary, so it fails closed: an unauthenticated caller, an unknown Source, a policy violation, an unavailable key, an invalid stamp, and a malformed envelope all reject into Quarantine with a distinct reason. Failures never take the workflow down; the inlet must stay open for the next signal.

## Open decisions

- Whether the Source registry is operator-managed configuration or a fixed list with an operational override.
- The correlation window and the quota defaults.
