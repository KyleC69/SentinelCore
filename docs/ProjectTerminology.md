# Project Terminology

[`GLOSSARY.md`](../GLOSSARY.md) is the canonical domain vocabulary. This document summarizes the terms needed to navigate the current design.

## Cases and investigation

| Term | Design meaning |
| --- | --- |
| Signal | Verbatim observed/operator-supplied text plus source |
| Case | Durable record created for one investigation |
| Investigation Objective | Structured statement generated for an investigation |
| CFE / Case Flow Engine | Sole deterministic owner of case status |
| Evidence | Observed item linked to a case |
| Remediation | Recommendation; not an executed environment change |
| Report | Structured team output for human review |
| Outcome | Determined result, including an honest inconclusive result |

## Runtime

| Term | Design meaning |
| --- | --- |
| The Core | Primary reasoning agent and direct-answer surface |
| Preset | Construction-time agent role definition |
| Tier | Model selection category: Core, Manager, Worker, Utility |
| Workflow | MAF graph of executors and edges |
| Executor | Typed non-model or model-adjacent graph step |
| Sub-workflow | Bounded Magentic team nested inside the parent graph |
| Chat type | Host-stamped deterministic route: `Chat` or `Investigation` |
| Shared state | Run-local MAF values; not persistent case state |

## Trust and safety

| Term | Design meaning |
| --- | --- |
| Provenance | Registered source id/type stamp on a message |
| Signature | Timestamped, nonced HMAC bound to message content |
| Replay | A previously consumed signature nonce |
| Quarantine | Durable unchanged record of a failed provenance check |
| Safety rule | One typed check returning Allow/Warn/Block and severity |
| Safety review | Workflow branch for non-approved verdicts; currently a placeholder |
| Fail closed | Uncertain/unverifiable input is stopped |
| Fail open | Component failure allows normal processing; used only by non-trust components such as whitelist |

## Tools and knowledge

| Term | Design meaning |
| --- | --- |
| MCP server | External process/endpoint exposing `AITool` functions |
| Tool group | Prefix-derived capability category |
| Local tool | In-process `AIFunction` hosted by the application |
| RAG | In-memory keyword/fuzzy knowledge search in the current implementation |
| Pattern memory | Previous-case summaries and embeddings intended for verified recall |
| Signal whitelist | Operator-curated benign-signal suppression and hit audit |

## Operator/host terminology

- The **Operator** is the human who supplies signals, reviews reports, and decides whether to change the environment.
- The **host** is the executable composition root; currently the WPF UI.
- A **model provider** supplies `IChatClient`; provider selection is separate from agent role.
- A **tool server** supplies capabilities; server registration is separate from agent authorization.

## Wording constraints

Avoid:

- treating a `Complete` case as `Closed`;
- treating a report as an automatic verdict;
- calling a model an orchestrator;
- calling workflow shared state a persistent transcript;
- treating a pass-through stub as implemented persistence, review, or memory recall;
- describing a Signal as a generic chat message when it is the investigation trigger.

