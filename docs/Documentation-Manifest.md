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
- [Project Terminology](../GLOSSARY.md) — the design vocabulary. The canonical glossary is [`GLOSSARY.md`](../GLOSSARY.md).

## Design

| Document | Scope |
| --- | --- |
| [Case Flow Engine](CaseFlowEngineComponent-Design.md) | Case lifecycle ownership, state transitions, persistence, and evidence ownership |
| [Safety Engine](SafetyEngineComponent-Design.md) | Why the platform screens inbound input, and what it refuses to trade away to do it |
| [Operator Attention](OperatorAttention-Design.md) | Making a case that needs a human reach that human, accountably — design only |
| [MCP Server Registry](McpServerRegistryComponent-Design.md) | MCP definitions, transports, lifecycle, and persistence ownership |
| [Whitelist](WhiteList-Design.md) | Operator-declared benign signals: pattern check, whitelist storage, and alerting intent |

## Protocol

| Document | Scope |
| --- | --- |
| [Safety Engine](SafetyEngine-Protocol.md) | Screening, verdict, routing, failure, and recording invariants |
| [Case Flow Engine](CaseFlowEngine-Protocol.md) | Ownership, transition, integrity, persistence, and UI invariants |
| [MCP Server Registry](McpServerRegistry-Protocol.md) | Separation, lifecycle, failure, persistence, and agent-binding invariants |
| [Operator Attention](OperatorAttention-Protocol.md) | Urgency, acknowledgement, snooze, discovery, and presentation invariants — design only |
| [MAF Executor](MAFExecutor-Protocol.md) | ChatMessage provenance fidelity when executors hand messages to agents |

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
| [Safety Flow](SafetyFlow.md) | Early working note: detectors, facts, rule engine, and policy decision for input screening |
| [Operator Notification](Operator-notification-design.md) | Early working fragment on operator attention signals; superseded by the Operator Attention Design and Protocol |

## ADRs

Architecture decision records live in `docs/ADR/`, numbered `NNNN-title.md`, and are read individually by status.

| Record | Status | Decision |
| --- | --- | --- |
| [0001 Explicit executor egress](ADR/0001-explicit-executor-egress.md) | REJECTED-REVOKED | Handler egress through a StepOutcome envelope; rejected because the reported defect could not be verified; history only, never cited as active authority |


## Evidence convention

Design and Protocol documents are authoritative for intent and invariants respectively; they are not evidence of current behaviour. Code is the authority for what the system does today, and tests are the authority for what is protected. A TODO, a pass-through executor, or an unimplemented design is never treated as a completed feature.

## Omitted documentation sections

The following standard documentation sections are deliberately absent from this repository. Each omission is a decision, not an oversight.

| Section | Reason omitted |
| --- | --- |
| Operational runbook | The platform is pre-release with no deployed installation to operate; startup behaviour is covered by [Getting Started](GettingStarted.md) |
| Deployment and release process | No installer, packaging, or release pipeline exists yet; deployment is an external prerequisite documented in [Getting Started](GettingStarted.md) |
| Testing strategy | Testing rules are governed by `.github/instructions/unit-testing.instructions.md`, which is written for the agents and contributors who run tests |
| Configuration reference | Configuration is documented as part of [Getting Started](GettingStarted.md); runtime settings are a governed design area without a standalone reference yet |

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 | Replaced the deleted ProjectTerminology reference with GLOSSARY.md; indexed ADR-0001 and the unindexed Whitelist, MAF Executor, Safety Flow, and Operator Notification documents; recorded omitted core documentation sections |
