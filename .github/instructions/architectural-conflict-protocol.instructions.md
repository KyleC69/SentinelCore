---
name: "architectural-authority-protocol"
description: "Defines authority ordering, conflict resolution, and architectural drift detection for Sentinel Core"
applyTo: **
---

# Sentinel Core Authority Hierarchy and Conflict Resolution

When conflicting information is discovered, resolve conflicts according to the following authority hierarchy.

Authority is granted to repository artifacts, not concepts. Any authority source must be identifiable within the repository.

The design lifecycle is:

    Design (Intent)
            ↓
          ADRs
            ↓
          Code
            ↓
          Tests

Each level answers a different question and should not be used outside its authority domain.

---

## 1. Design Documents (Intent Authority)

Highest authority for system intent.

Purpose:

Defines why a component exists, what problem it solves, what objectives it must achieve, and the principles that guide its design.

Design documents describe intended behavior and architectural direction, not implementation details.

Naming Convention:

    <Component>-Design.md

Examples:

    InvestigationWorkflow-Design.md
    CaseManagement-Design.md
    EvidencePipeline-Design.md

Authoritative For:

- System intent
- Component purpose
- Architectural objectives
- Design philosophy
- Success criteria
- Non-functional requirements
- Architectural constraints
- Long-term direction

Not Authoritative For:

- Current implementation behavior
- Runtime execution details
- Protocol semantics
- Verified behavior

If implementation conflicts with design intent:

- Treat as potential implementation drift.
- Identify the source and reach of the drift.
- Do not assume implementation is correct merely because it executes.
- Do not make corrections alert user automatically; notify and require review instead.

---

## 2. Accepted ADRs (Architectural Decision Authority)

Highest authority for approved design decisions.

Purpose:

Record approved architectural decisions and the rationale behind them.

ADRs explain how design intent is realized structurally.

Authoritative For:

- Ownership boundaries
- Responsibility allocation
- Architectural patterns
- Component relationships
- Technology choices
- Approved implementation approaches

Not Authoritative For:

- Runtime behavior
- Current implementation correctness

ADRs must align with component design documents.

If an ADR conflicts with design intent:

- Design intent governs.
- ADR may be obsolete, incomplete, or require revision.
- Record the discrepancy explicitly.
- Notify user and require review and approvalbefore making changes.

---

## 3. Protocol Contracts and Specifications (Invariant Authority)

Highest authority for system invariants.

Purpose:

Define behavior that must always remain true regardless of implementation.

Authoritative For:

- Message flow
- Ownership transfer
- Lifecycle rules
- State transitions
- Integration contracts
- Safety guarantees
- Workflow invariants

Name convention:

<component>-Protocol.md

Examples:

- One outcome produces one dispatch.
- Halt produces no payload.
- Operator notices are not routable work.
- Ownership transfer occurs exactly once.

If implementation violates a contract:

- Treat as a defect.

If an ADR conflicts with a contract:

- Investigate whether the contract or ADR is stale.
- Do not bypass the conflict with implementation changes.
- Seek clarification, approval, and resolution through the user.

---

## 4. Implementation (Runtime Authority)

Highest authority for actual system behavior.

Purpose:

Represents what the system currently does.

Authoritative For:

- Runtime execution behavior
- Observable system behavior
- Data flow
- Current functionality

Important:

Implementation is not automatically correct because it executes.

Implementation may contain:

- Defects
- Drift
- Legacy behavior
- Incomplete migrations

If implementation conflicts with Design, ADRs, or Contracts:

- Record the discrepancy.
- Determine whether intentional drift occurred.
- Correct the implementation or governing authority as appropriate.

---

## 5. Tests (Behavior Verification Authority)

Highest authority for verified behavior.

Purpose:

Provide executable verification of expected behavior.

Tests exist to validate implementation against contracts, ADRs, and design intent.

Authoritative For:

- Verified behavior
- Protected invariants
- Regression prevention
- Behavioral expectations

Tests should enforce:

- Protocol contracts
- ADR commitments
- Critical design requirements

If tests conflict with implementation:

- Investigate both.
- Do not automatically assume either is correct.

If tests conflict with ADRs or contracts:

- Determine whether the test is stale.
- Determine whether the governing authority is obsolete.
- Record the discrepancy explicitly.

---

## 6. Comments, Reports, Agent Analysis, and Design Notes

Purpose:

Provide context, observations, investigation findings, and historical information.

Authoritative For:

- Historical context
- Investigation observations
- Design reasoning
- Research findings

Not Authoritative For:

- Architectural intent
- Architectural decisions
- Protocol guarantees
- Behavioral guarantees

Comments and reports must never override:

- Design Documents
- ADRs
- Contracts
- Implementation
- Tests

---

# Conflict Resolution Rules

When sources disagree:

Intent Questions:
    Design Document
        → ADR
        → Contract

Design Questions:
    ADR
        → Design Document
        → Contract

Invariant Questions:
    Contract
        → ADR
        → Design Document

Behavior Questions:
    Tests
        → Implementation

Runtime Questions:
    Implementation
        → Diagnostics

Historical Questions:
    ADR
        → Reports
        → Comments

---

# Change Process

Before modifying code:

1. Determine whether the change alters system intent.
   - If yes, update the appropriate <Component>-Design.md first.

2. Determine whether the change alters an approved architectural decision.
   - If yes, create or update an ADR.

3. Modify implementation.

4. Update or create tests that verify the expected behavior.

Expected flow:

    Design (Intent)
            ↓
          ADR
            ↓
          Code
            ↓
          Tests

Architectural authority flows downward.
Verification flows upward.

---

# Drift Detection

The following indicate architectural drift:

- Multiple valid ways to perform the same action.
- Multiple ownership authorities.
- Multiple lifecycle authorities.
- Multiple routing authorities.
- Comments describing behavior not enforced structurally.
- ADRs contradicted by implementation.
- Design intent contradicted by ADRs.
- Design intent contradicted by implementation.
- Tests requiring exceptions to documented rules.
- Tests protecting behavior not aligned with design intent.

When drift is observed:

1. Identify the highest authority involved.
2. Determine which source deviates.
3. Record the discrepancy.
4. Prefer structural correction over documentation patches.
5. Restore a single authoritative mechanism whenever possible.

The goal is not merely consistency.

The goal is preserving the chain:

    Design Intent
            ↓
     Architectural Decision
            ↓
       Implementation
            ↓
        Verification