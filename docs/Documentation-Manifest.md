# SentinelCore Design Documentation

This manifest is the **index and authority register** for the repository's documentation. It states the authority order, the naming that makes each document's authority identifiable, and the evidence convention that decides which source wins when two disagree.

## Authority order

```
Design (Intent)
		|
	  ADRs
		|
	  Code
		|
	  Tests
```

| Level | Answers | Authoritative for | Not authoritative for |
| --- | --- | --- | --- |
| Design | Why does this exist? | Purpose, objectives, philosophy, success criteria, non-functional requirements, constraints, long-term direction | Current behaviour, execution detail, protocol semantics, verified behaviour |
| ADR | How was that intent realized structurally? | Ownership boundaries, responsibility, patterns, technology choices, approved approaches | Runtime behaviour, implementation correctness |
| Protocol | What must always be true? | Message flow, ownership transfer, lifecycle rules, state transitions, integration contracts, safety guarantees | How the invariant is achieved |
| Code | What does the system do? | Runtime behaviour and current functionality | Whether that behaviour is correct or intended |
| Tests | What is verified? | Behaviour that is actually protected against regression | Intent, architecture, or anything above it |
| Notes | What was observed? | Historical context, investigation findings, reasoning | Any of the above |

Authority flows downward. Verification flows upward. When code conflicts with design, ADR, or protocol, that is drift to be reported, not a change to be made.

## Naming identifies authority

| Suffix | Class | Contains |
| --- | --- | --- |
| `-Design.md` | Design | Intent only. No type names, schemas, settings, code, or file paths. |
| `-Protocol.md` | Protocol | Invariants only. No type names, schemas, settings, code, or file paths. |
| `-Notes.md` | Notes | Lowest authority. Observations and captured reasoning. |
| `NNNN-title.md` under `ADR/` | ADR | The decision record, with its status. |
| `*Component.md`, `GettingStarted.md`, and other operational documents | Reference | Permitted to describe current behaviour and implementation. Lower authority than Design and Protocol. |

A document whose name carries no authority suffix makes no authority claim. Renaming a document changes its authority, so names are not changed casually.

## Start here

- [Solution Architecture](SolutionArchitecture.md) — system boundaries, dependency direction, runtime topology, and principal data flows.
- [Getting Started](GettingStarted.md) — host prerequisites, required environment variables, persistence, model configuration, and MCP startup.
- [Project Terminology](ProjectTerminology.md) — the compact design vocabulary; the canonical glossary is [`GLOSSARY.md`](../GLOSSARY.md).

## Design

| Document | Scope |
| --- | --- |
| [Case Flow Engine](CaseFlowEngineComponent-Design.md) | Case lifecycle ownership, state transitions, persistence, and evidence ownership |
| [Safety Engine](SafetyEngineComponent-Design.md) | Why the platform screens inbound input, and what it refuses to trade away to do it |
| [Fan-In Inlet](FanInInlet-Design.md) | Admitting authorized automated systems without becoming a second pipeline — design only |
| [Operator Attention](OperatorAttention-Design.md) | Making a case that needs a human reach that human, accountably — design only |
| [Retry and Freeze](RetryAndFreeze-Design.md) | Retrying a cleared signal without losing the evidence it replaced — design only |
| [MCP Server Registry](McpServerRegistryComponent-Design.md) | MCP definitions, transports, lifecycle, and persistence ownership |
| [Runtime Settings](RuntimeSettings-Design.md) | One authority for runtime options, organized around the facilities that own each surface — design only |

## Protocol

| Document | Scope |
| --- | --- |
| [Safety Engine](SafetyEngine-Protocol.md) | Screening, verdict, routing, failure, and recording invariants |
| [Case Flow Engine](CaseFlowEngine-Protocol.md) | Ownership, transition, integrity, persistence, and UI invariants |
| [MCP Server Registry](McpServerRegistry-Protocol.md) | Separation, lifecycle, failure, persistence, and agent-binding invariants |
| [Fan-In Inlet](FanInInlet-Protocol.md) | Admission, pipeline, authority, capacity, and operational invariants — design only |
| [Operator Attention](OperatorAttention-Protocol.md) | Urgency, acknowledgement, snooze, discovery, and presentation invariants — design only |
| [Retry and Freeze](RetryAndFreeze-Protocol.md) | Re-entry, lifecycle, preservation, record, and dispatch invariants — design only |

## Reference

| Document | Scope |
| --- | --- |
| [Security](SecurityComponent.md) | Message stamps, signing key, canonical payload, validation sequence, replay protection, and quarantine |
| [Case Flow Engine](CaseFlowEngineComponent.md) | Namespaces, databases, aggregate, lifecycle implementation, persistence model, and current limits |
| [MCP Server Registry](McpServerRegistryComponent.md) | Components, transports, definition persistence, lifecycle implementation, startup, and failure policy |
| [Orchestration](OrchestrationComponent.md) | MAF workflows, agents, routing graph, sessions, events, and timeouts |
| [Memory Layer](MemoryLayerComponent.md) | In-memory RAG, pattern memory, and whitelist embeddings |
| [Tooling](ToolingComponent.md) | Local and MCP tool catalog, groups, selection, and agent presets |
| [Repository Layout](repository-layout.md) | Where things live, and what is outside version control |

## Notes

Lowest authority. Captured reasoning and observations, not decisions. Only committed notes are indexed; uncommitted working files are outside the register.

| Document | Scope |
| --- | --- |
| [Input Guard Rail](InputGuardRail.md) | Working notes and diagram fragments for input screening |

## ADRs

Architecture decision records live in `docs/ADR/`, numbered `NNNN-title.md`, and are read individually by status.

| Record | Status | Decision |
| --- | --- | --- |
| [0001](ADR/0001-explicit-executor-egress.md) | REJECTED-REVOKED | Explicit executor egress — history only |
| [0002](ADR/0002-key-identified-provenance.md) | WITHDRAWN | Key-identified provenance — withdrawn before acceptance |
| [0003](ADR/0003-runtime-settings-consolidation.md) | ACCEPTED | Runtime settings consolidated onto the configuration pipeline: one document, one writer, one authority |

## Evidence convention

Design and Protocol documents are authoritative for intent and invariants respectively; they are not evidence of current behaviour. Code is the authority for what the system does today, and tests are the authority for what is protected. A TODO, a pass-through executor, or an unimplemented design is never treated as a completed feature.
