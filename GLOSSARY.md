# SentinelCore

SentinelCore is an AI-assisted forensic investigation platform: it turns **Signals** into **Cases**, works each case with a coordinated **Investigation Team**, and produces a **Report** for human decision. This glossary is the single shared language for the whole solution.

## Signals and Routing

**Signal**:
Anything the host system can generate, telemetry or an observed condition(when 'X' occurs, 'Y' happens), described by operator — a log line, event log entry, an alert, an error code, a service log entry, when the source is substantive a **case** may be opened. If the source cannot be traced back, it is escalated to the human operator.
_Avoid_: message, ticket

**Message**: (ChatMessage)
A unit of conversation travelling through the platform. Messages carry **Provenance**; a **Signal** is the domain trigger a message may carry.
_Avoid_: prompt, signal

**Signal Source**:
A valid source of information for the current domain it cannot be fabricated.-  origin of a **Signal** — event log, security alert, application log, file log, anomaly detector, or the operator console.
_Avoid_: origin, feed

**Inlet**:
The admission boundary for authorized automated systems: it terminates transport, authenticates the caller, maps identity to a **Signal Source**, applies source policy, stamps **Provenance**, and hands the message to the one pipeline at its first gate. An inlet is an entry point, never a second pipeline.
_Avoid_: endpoint, API, ingestion service

**Signal Severity**:
The low / medium / high / critical weight a signal carries into its **Investigation Objective**. Distinct from **Safety Severity**.

**Direct Answer**:
A conversational reply from **The Core** that answers a message without opening a **Case**.
_Avoid_: chat, quick answer

**Investigation Objective**:
The structured statement of what a **Case** must answer, derived from its **Signal**: a summary, the **Signal Severity**, the source, and the questions the investigation should answer. This is handed to the **Investigation Team** to guide the evidence gathering and analysis. It is a pure transport object: it carries no persistence or serialization attributes, and it holds no case identity or timestamp.
_Avoid_: plan, hypothesis

**Classification Request**:
The typed handoff that carries a **Signal** and its case id from case creation to classification. Being a distinct type, an operator status line cannot be dispatched as a classification job.
_Avoid_: prompt, job

**Classification Outcome**:
The result of classifying one **Signal**: either a validated **Investigation Objective** or a rejection with an operator-readable reason. It never carries message text, so prose can never be read as an objective.
_Avoid_: result, response

**Step Outcome**:
What an executor returns. A **Continue** outcome sends exactly one payload along the executor's typed edges; a **Halt** outcome sends nothing. Faults, timeouts and null input always halt.
_Avoid_: result, output

**Halt**:
Ending an executor's branch without sending anything. The operator may still see a notice; nothing crosses the graph. Replaces the old convention of returning `null`.
_Avoid_: null return, no-op

**Pattern Check Executor**:
The MAF Executor that compares incoming **Signals** to known patterns in the database to determine if they are new, duplicates, or whitelisted as benign. It helps prevent alerting on known benign signals and serves as a duplicate case filter.
_Avoid_: matcher, filter

**Patterns**: Used to reference vector columns used throughout the platform for semantic similarity checks. These include Signals, Summaries and other key fields that may be stored as vectors.





## Cases and Lifecycle

**Case**:
The record of one investigation: its status, **Investigation Objective**, **Evidence**, **Remediation**, **Case Transcript**, and **Investigation Outcome**. Opened from a **Signal** and only ever advanced through the **Case Flow Engine**.
_Avoid_: incident, ticket, issue

**Case Flow Engine**:
The deterministic owner of case lifecycle state. No agent, workflow, or host may change a **Case**'s status except through it — it validates transitions and persists; it never reasons.
_Avoid_: orchestrator, workflow

**Case Status**:
The lifecycle stage a **Case** occupies, from `Open` to `Closed`. The **Case Flow Engine** is its only writer; no agent, workflow, or host changes it. Urgency is derived from it, never added to it.
_Avoid_: state, phase, stage

**Investigation**:
The process a **Case** goes through — evidence gathering, research, hypothesis testing, **Adversarial Review**, and reporting. Also the **Case Status** naming the stage where the **Investigation Team** is actively working the case.
_Avoid_: analysis (that is the earlier stage)

**Open**:
The initial state of a created case awaiting analysis.
_Avoid_: new, initialized

**Analysis**:
The stage where the signal is analyzed and the **Investigation Objective** and initial hypotheses are formed.
_Avoid_: triage


**Awaiting Input**:
The platform cannot continue until the **Operator** supplies information or clarification; the case resumes **Investigation** once it arrives.
_Avoid_: pending, blocked

**Escalated**:
A case handed to a human — stalled in **Investigation**, tripped a safety rule, or otherwise needing intervention.
_Avoid_: alerted, blocked

**Alerted**:
A serious condition has fired an alert or notification and demands immediate human attention.
_Avoid_: escalated

**Blocked**:
A terminal **Safety Rule** stopped the case; only human intervention can move it forward.
_Avoid_: awaiting input, escalated

**Complete**:
The platform is confident in its findings — not a final state; the **Operator** must confirm before the case is closed.
_Avoid_: resolved, done

**Cancelled**:
The **Operator** cancelled the investigation before completion; terminal but reopenable, with justification.
_Avoid_: closed

**Closed**:
The terminal state: a human confirmed the resolution and the case is archived.
_Avoid_: complete, cancelled

**Investigation Outcome**:
The recorded result of a case: the **Root Cause** (or an honest lack of one), resolution, impact, recommended **Remediation**, and **Confidence**.
_Avoid_: findings, report

**Root Cause**:
The underlying cause an investigation determines for its **Signal**. A probable cause, or no cause at all, are equally valid outcomes when the evidence says so.
_Avoid_: conclusion

**Inconclusive**:
A valid, respected outcome: the evidence does not support a conclusion, and the **Report** says so plainly.
_Avoid_: failure, unresolved

**Case Transcript**:
The running record of everything said and done on a **Case**; the basis for auditing how a conclusion was reached.
_Avoid_: log, history

**Case File**:
The accumulated contents of a **Case**: its **Report**, the notes appended to its **Case Transcript**, its **Evidence**, and its **Remediation**. One module owns it, and it never changes **Case Status** — that belongs to the **Case Flow Engine** alone. Distinct from the **Case Transcript** (the running conversational record) and from the **Audit Record** (the append-only fact log): the Case File holds what a case *has*, not what was *said* about it or what *happened* to it.
_Avoid_: case data, case record, case contents

## Attention and Record

The terms in this section describe the current design. The components that implement them are marked design-only in their component documents and in `docs/Documentation-Manifest.md`; they are vocabulary, not shipped behaviour.

**Attention Item**:
Durable state recording that a **Case** needs an **Operator**, why, and with what disposition history. It carries an urgency tier derived from **Case Status**, a reason and evidence reference, acknowledgement, and a **Snooze** budget. It is not a notification and it never changes **Case Status**.
_Avoid_: alert, notification, toast

**Snooze**:
A bounded, recorded deferral of an **Attention Item** with a reason and an expiry. Each use is shorter than the last, the budget is persisted, and exhaustion leaves acknowledgement as the only action; expiry re-raises the item at the next higher urgency without resetting its age.
_Avoid_: mute, dismiss, silence

**Hot Sheet**:
The ordered list of open **Attention Items** — urgency first, then age — with the evidence that justifies each row and the disposition history behind it.
_Avoid_: queue, inbox, alert list

**Audit Record**:
The append-only, tamper-evident fact log of every action in the system, including actions on frozen entities. It is the sole authority for what happened; the **Case Transcript** is a projection over it.
_Avoid_: log file, event history

**Lineage Root**:
The stable identity shared by every **Case** in a chain of successors. A **retry** opens a new **Case**; the previous one is frozen and linked forward to the retry's output, so lineage keeps the evidence one thread without mutating or removing anything.
_Avoid_: parent case, clone, copy

## Evidence and Findings

**Evidence**:
An observed item recorded on a **Case** — what was looked at, what was found, how reliable the observation is, how it is classified, how it bears on the **Investigation Objective**, and how strongly it affects the assessment; stamped with when it was collected and always linked to its case. Evidence is append-only: a correction is a new observation, never an edit of the one already recorded.
_Avoid_: log, data, artifact

**Hypothesis**:
A candidate explanation under test. It stays a hypothesis until it has survived **Adversarial Review** with supporting evidence.
_Avoid_: guess, theory, conclusion

**Adversarial Review**:
The deliberate attack on the leading explanation: competing theories are weighed, and supporting, contradicting, and missing evidence are all reported. Disagreement is a feature.
_Avoid_: verification, sign-off

**Evidence Gap**:
Something that could not be established, stated plainly with the reason — rotated logs, missing sources. Reported, never papered over.
_Avoid_: caveat, unknown

**Report**:
The structured deliverable of a case: findings, supporting and contradicting evidence, research findings, assumptions, hypotheses, conclusions, **Evidence Gaps**, and next steps. A report is not a verdict — the **Operator** decides.
_Avoid_: verdict, answer

**Remediation**:
A recommended action attached to a **Case** — command, impact, and **Confidence**. The platform recommends; it never executes changes to the environment.
_Avoid_: fix, patch, action

**Confidence**:
The 0-to-1 certainty attached to **Evidence**, **Remediation**, and the **Investigation Outcome**; always reported, never implied.
_Avoid_: score, certainty

## The Investigation Team

**Investigation Team**:
The coordinated specialists that work a **Case**: the **Manager**, **Evidence Collector**, **Researcher**, **Adversarial Analyst**, and **Report Writer**.
_Avoid_: swarm, crew

**The Core**:
The persistent reasoning agent and primary conversational surface; it answers directly or opens a **Case** and routes accordingly.
_Avoid_: chatbot, assistant

**Agent**:
A model-backed role built from a **Preset**. Each role may run on a different model without changing the investigative discipline.
_Avoid_: bot, model

**Preset**:
The named, predefined role definition — identity, instructions, tool access — from which an **Agent** is constructed.
_Avoid_: template, profile

**Manager**:
The team member that plans the investigation and keeps the team on task; it carries no tools of its own.
_Avoid_: coordinator, orchestrator

**Evidence Collector**:
The team member that gathers the facts — logs, configuration, system state, tool output — and records them as **Evidence**.
_Avoid_: harvester

**Researcher**:
The team member that consults authoritative documentation so nobody has to guess.
_Avoid_: search agent

**Adversarial Analyst**:
The team member whose job is to break the leading theory before anyone relies on it; performs the **Adversarial Review**.
_Avoid_: critic, devil's advocate

**Report Writer**:
The team member that composes the **Report** from the team's output. The Report Writer owns no case surfaces: it never opens a **Case** and never writes into one, so it carries no case tools.
_Avoid_: aggregator, summarizer

**Persona**:
One of the fixed expert perspectives a team member may reason from, chosen to produce genuine disagreement and better reasoning.
_Avoid_: character, role

**Bounded Rounds**:
The team works in bounded rounds so an investigation converges instead of wandering; adaptation comes from the evidence, not an open-ended loop.
_Avoid_: iterations

## Safety and Trust

**Safety Gate**:
The screening every inbound message passes before it may reach a model.
_Avoid_: firewall, filter

**Safety Rule**:
A named check against a message — prompt injection, code injection, data exfiltration, PII detection, role escalation, system-prompt extraction, and others — returning Allow, Warn, or Block with a **Safety Severity**.
_Avoid_: policy, control

**Safety Severity**:
None / low / medium / high / critical — the weight of a **Safety Rule** violation; high and critical block. Distinct from **Signal Severity**.

**Provenance**:
The cryptographic identity attached to every inbound message: a registered source, signature, timestamp, and nonce, verified fail-closed at entry and re-checked at the model boundary. Stamps detect tampering and replay.
_Avoid_: watermark, metadata

**Source Registry**:
The registered set of **Signal Sources** a **Provenance** stamp may claim — the sources permitted to feed signals to a particular host. Anything outside it is unknown and fails closed. It is the only registry in the platform; the install-time signing key is not registered, resolved, or looked up through one.
_Avoid_: allowlist (that is the **Signal Whitelist**), key registry

**Replay Detection**:
Recognising a message re-presented with an already-consumed nonce for the same source; a replayed message is treated as tampered and **Quarantined**.
_Avoid_: duplicate detection

**Quarantine**:
Where messages that fail **Provenance** validation are held unchanged, with the failure reason recorded. Quarantine is a provenance outcome, not a safety verdict, and quarantined content never reaches a model.
_Avoid_: block, recycle bin

**Fail-Closed**:
The trust stance: any doubt about a message — missing, malformed, or unverifiable provenance — means it is rejected rather than guessed at.
_Avoid_: fail-safe

**Operator**:
The human in the loop: submits **Signals**, supplies input when asked, reviews the **Report**, and owns every decision and any change to the environment.
_Avoid_: user, analyst, end user

## Runtime Settings

**Setting**:
A runtime option that changes how the platform behaves, as distinct from a record such as a **Case**, a **Signal Whitelist** entry, or an MCP definition. One setting has exactly one value and one editor.
_Avoid_: config, flag, preference

**Settings Section**:
The named group a **Setting** belongs to and the unit that is validated, saved, and applied together. Its options are owned by the area that consumes them, not by the settings surface.
_Avoid_: settings category, config block

**Settings Document**:
The single persisted record of every runtime **Setting**. The host configuration is built from it, so the value a consumer reads and the value the Operator saved are the same value. Install material and environment material are never written to it.
_Avoid_: config file, app settings

**Model Catalog**:
The model configuration for agent roles: an optional profile per **Preset** plus the tier defaults those roles inherit. A role resolves to its own profile, then its tier default, then a reported gap — never a silent substitution.
_Avoid_: model settings, tier mapping

## Memory and Knowledge

**Signal Whitelist**:
An operator-curated list of benign, expected signals; whitelisted signals are logged but open no **Case**. The list is scoped globally, matched semantically against the verbatim signal text, and every suppression is recorded as a **Whitelist Hit**.
_Avoid_: allowlist, ignore list, suppression list

**Whitelist Hit**:
The audit record of a signal that matched the **Signal Whitelist**: it was received, recognised as benign, logged, and deliberately not investigated. A hit is evidence of a decision, never a **Case**.
_Avoid_: suppression, drop, discard

**Fail-Open**:
The stance of the **Signal Whitelist** and other non-trust components: if the component cannot do its job — no embedding, store unreachable — the **Signal** continues to normal investigation. Only the trust boundaries (**Provenance**, **Safety Gate**) fail closed.
_Avoid_: permissive, silent failure

**Pattern Memory**:
The platform's memory of past cases — how a signal looked and how its case resolved. A present signal that matches a past pattern may reuse that conclusion, but only after the **Adversarial Analyst** re-verifies it; a near-miss is investigated fresh.
_Avoid_: cache, history

**Knowledge Layer**:
The pluggable sources of documentation and domain knowledge the team consults — keyword and fuzzy search today, vector search as it matures.
_Avoid_: RAG, retrieval

## Tools

**Tool**:
A capability an agent may invoke to interrogate the environment and gather **Evidence**. Tools read; they do not change the system.
_Avoid_: command, function

**Tool Group**:
The named family a tool belongs to, carried in the tool's own name; a role's **Preset** names the groups it needs, and the tools follow.
_Avoid_: category, namespace
