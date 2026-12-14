# SentinelCore Design Documentation

These documents describe the application that is present in this repository. They distinguish implemented behavior from extension seams and known stubs.

This manifest is the **index and authority register** for the design documentation: it lists every design document, states its scope, and carries the evidence convention that decides which source wins when documents and code disagree.

## Start here

- [Solution Architecture](SolutionArchitecture.md) - system boundaries, dependency direction, runtime topology, and principal data flows.
- [Getting Started](GettingStarted.md) - host prerequisites, required environment variables, persistence, model configuration, and MCP startup.
- [Project Terminology](ProjectTerminology.md) - the compact design vocabulary; the canonical glossary is [`GLOSSARY.md`](../GLOSSARY.md).

## Component designs

| Document | Scope |
| --- | --- |
| [Orchestration](OrchestrationComponent.md) | MAF workflows, agents, routing graph, sessions, events, and timeouts |
| [Case Flow Engine](CaseFlowEngineComponent.md) | Case aggregate, state transitions, persistence, evidence, and whitelist storage |
| [Safety Engine](SafetyEngineComponent.md) | Rule evaluation, routing verdicts, and current review-path behavior |
| [Security](SecurityComponent.md) | Message stamps, key-identified provenance, HMAC validation, replay protection, and quarantine |
| [Fan-In Inlet](FanInInletComponent.md) | Admission boundary for authorized automated systems: identity, source policy, correlation, quota, and headless operation |
| [Operator Attention](OperatorAttentionComponent.md) | Attention Items, disposition, snooze budgets, the Hot Sheet, reconciliation, and presentation policy |
| [Retry and Freeze](RetryAndFreezeComponent.md) | Re-entry at the pipeline head, new Case per retry, freeze-and-succeed lineage, audit record, and work queue |
| [MCP Server Registry](McpServerRegistryComponent.md) | MCP definitions, transports, lifecycle, persistence, and tool cache |
| [Memory Layer](MemoryLayerComponent.md) | In-memory RAG, pattern memory, and whitelist embeddings |
| [Tooling](ToolingComponent.md) | Local/MCP tool catalog, groups, selection, and agent presets |

## Design records

| Document | Scope |
| --- | --- |
| [Executor egress contract](design/executor-egress-contract.md) | Frozen executor egress protocol, classification contracts, and verification requirements |

## Evidence convention

Each component document identifies the source types that establish the design. When implementation and product wording differ, the implementation is the authority for current behavior. A TODO or pass-through executor is not treated as a completed feature.

## ADRs

Architecture decision records live in `docs/ADR/` (uppercase), numbered `NNNN-title.md`.

| Record | Decision |
| --- | --- |
| [0001](ADR/0001-explicit-executor-egress.md) | Explicit executor egress (REJECTED-REVOKED; history only) |
| [0002](ADR/0002-key-identified-provenance.md) | Key identifier in the signed payload, key registry, rotation, revocation, and Source-scoped replay |
