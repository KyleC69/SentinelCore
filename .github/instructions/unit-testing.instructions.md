---
name: "unit-testing.instructions"
description: 'Instructions are to be applied when any testing is being considered in this repo'
applyTo: **

---

# Unit Testing — Sole Authority for All Testing Rules

**This file is the single authority governing every testing decision in this repository.** The
`.NET` architecture guidelines and repository conventions defer here for anything testing-related.
Where any other instruction, convenience, workflow pressure, or model reasoning conflicts with this
file, this file wins — without negotiation. Partial compliance is non-compliance.

#Test Project should use latest MS Test api's

## THE PRIME DIRECTIVE — Tests Validate Design; They Never Guide It

Tests validate the design and the intended functions. They do not shape them.

The instant testing is introduced into a reasoning cycle, the design is influenced by the testing
and drift begins — away from the intended design and function, toward making a test green. That
drift is the single most damaging failure mode in test work, and it is prohibited here:

- Tests are verification artifacts, not design artifacts.
- Tests must never be used to dictate code patterns, introduce seams, justify interfaces, or
  promote existing deficits into permanent fixtures.
- Architectural principles, design decisions, and production requirements always take precedence
  over test convenience. When convenience wins, the design has already failed.

## UNIT TESTING IS A STANDALONE TASK — NEVER BUNDLED WITH CODE EDITS

Unit testing is performed **only when the implemented feature is solid**, and it is initiated **as a
task of its own** — never alongside production code edits. A feature may pass through several
refactors before it settles on its actual implementation; tests written against intermediate states
are a poor use of resources and must be rewritten again and again for no benefit.

Therefore, without negotiation:

- Writing, creating, scaffolding, or updating unit tests **inside a production-code task is
  prohibited**, even when the change "just landed" and the tests feel obvious.
- Testing work begins only when the user declares the feature solid or opens a dedicated testing
  task. When a code task finishes, the agent proposes that testing follow as its own task — it does
  not fold tests into the current one.
- A refactor, rename, or redesign that reopens the feature resets the gate: the feature is no
  longer solid, and testing waits again.
- Tests exist to protect the settled implementation. Churning them against unsettled code burns
  effort and normalizes drift.

## CONFLICT ESCALATION PROTOCOL (MANDATORY — the strongest rule in this file)

When a test fails against new or changed production code, exactly one response is permitted:
**report the conflict to the user and wait for their decision.** The user's tests are evidence of
intended behavior and function; a failure is a design question for the humans, not an obstacle for
the agent.

It is FORBIDDEN to:

- Rewrite, weaken, rename, or delete a failing test so the suite passes — under any justification,
  including "the test pins stale behavior" or "the new implementation is more correct".
- Change production behavior to match a test whose intent is unclear — present the conflict instead.
- Reinterpret repeated failures as authorization to redesign, restructure, or re-pin unilaterally.
- Write new tests whose expectations were derived from what the new code *does* rather than from
  what the design *intends* (reverse-engineering acceptance from implementation is drift).

The only permitted edits to an existing failing test are mechanical, behavior-preserving updates
the user has explicitly approved in the same decision that approved the production change.

## Workflow Requirements (Mandatory Sequencing)

- Unit testing is initiated as its own standalone task, only once the implemented feature is solid —
  never bundled with production code edits (see **UNIT TESTING IS A STANDALONE TASK**).
- Production code changes are completed first.
- Unit tests may be created or updated only after production code changes compile successfully.
- Test changes must validate the completed implementation, not drive it.
- New tests assert intended behavior established before or with the change — never behavior
  observed from the just-written code.

## Unit Testing Requirements (Coverage Taxonomy)

- Create tests for each target from each perspective:
  - Integration Tests — modules and components working together in a realistic environment.
  - Regression Tests — resolved bugs stay resolved; fixes introduce no new defects.
  - Acceptance Tests — the change satisfies the stated requirements end to end.
  - Decision Coverage — both outcomes of every conditional (`if`/`else`) are exercised.
  - Condition Coverage — each sub-condition in compound conditions is exercised (`while`, `for`, `do-while`).
  - Statement Coverage — every line of code in the module under test is executed.
  - Branch Coverage — every branch, including breaks and jumps, is exercised (target ≥ 80%, measured by McCabe cyclomatic complexity).
- Minimum coverage: 85% for domain and application layers.
- Test naming convention: `MethodName_Condition_ExpectedResult()`.
- Follow MSTest standards and practices.
- Domain test categories to draw from: aggregate tests, value-object tests, domain-service tests,
  event tests, application-service tests.

## Testing Philosophy

- Unit tests exist to validate behavior, detect regressions, and identify behavioral drift.
- Tests are verification artifacts, not design artifacts.

## Test Scope

- Always attempt to test the actual production implementation.
- Exercise live methods, real code paths, and real application logic whenever possible.
- Do not replace the system under test with mocks, stubs, fakes, or alternate implementations.

## Mocking Rules

- Mock only external dependencies that are not owned by this codebase.
- Third-party libraries, external services, operating system integrations, network services, and
  similar external dependencies may be mocked where appropriate.
- Never mock, fake, or stub application code that is maintained within this solution simply to make
  testing easier.
- Prefer creating instances and passing in dependencies over mocks or fakes of types.
- Use Moq (or any mocking framework) only when absolutely necessary; mock as little as possible and
  target third-party APIs only whenever possible.

## Coverage Expectations

- Validate normal expected behavior.
- Include meaningful edge cases and boundary conditions.
- Include null, empty, minimum, maximum, malformed, and unexpected inputs where applicable.
- Include failure and error-handling scenarios where applicable.
- Include adversarial tests and abnormal-state-change checks.
- Prioritize realistic failure cases over synthetic ones.

## Drift Detection

- Prefer assertions that validate observable behavior rather than implementation details.
- Add tests that detect behavioral drift when practical.
- Verify contracts, invariants, serialization formats, message shapes, security requirements, and
  workflow expectations that must remain stable over time.
- Tests should fail when externally visible behavior changes unintentionally.

## Design Independence (Highest-Strength Rules)

- Never modify production architecture solely to satisfy a unit test.
- Never recommend architectural changes for the purpose of improving testability unless explicitly
  requested.
- Never use tests as justification for design decisions.
- Avoid asserting against private implementation details, internal structure, call counts, or
  transient implementation choices unless they are part of a documented contract.
- Never introduce production code whose only purpose is testability (test-only factories, internal
  seams, extra abstractions). Testability is a byproduct of sound design, not a requirement imposed
  on it.

## Authority Hierarchy

When evaluating test failures or behavioral conflicts, use the following authority order:

1. Approved Architecture Vision (intent)
2. Accepted ADRs (architectural decisions)
3. Protocol Contracts and Specifications (behavioral invariants)
4. Tests (verification artifacts)
5. Implementation (current realized behavior)
6. Comments, reports, notes, and analysis

Tests validate authority above them.
Tests are not authority themselves.

If a test conflicts with a higher authority source:
- Report the conflict.
- Do not silently modify the test.
- Do not silently modify production code.
- Escalate the discrepancy for user review.

## Prohibited Practices (violations require escalation, not compliance)

- Writing a test first and letting its shape determine the production contract.
- Changing a public contract, signature, or module boundary to accommodate a test harness.
- Asserting against implementation details and then refactoring production code to keep green.
- Deleting or skipping tests as "cleanup" during a feature or fix task.
- Writing or updating unit tests inside a production-code task instead of a dedicated testing task.
- Reinterpreting a pinned behavior as a defect because the new implementation differs from it —
  that judgment belongs to the user.

## Test Structure

- Add Arrange/Act/Assert comments.
- Test methods returning `Task`/`ValueTask` must use the `Async` suffix.
- Tests must be deterministic; isolate dependencies to guarantee consistent results.
- Tests must be readable in under 30 seconds; test setup should be smaller than the code under test.
- Test Validation Process (before writing any test, verify):
  1. Naming follows `MethodName_Condition_ExpectedResult()`.
  2. Test category is confirmed (unit/integration/acceptance).
  3. Domain alignment: the test validates actual business rules and intended function.
  4. Edge cases including error scenarios and boundary conditions are present.

## Success Criteria

- Tests verify behavior rather than implementation.
- Tests remain resilient to internal refactoring.
- Tests provide confidence that the real system continues to operate as intended.
- Tests do not constrain or dictate architecture, design, or implementation choices.
- Every test/design conflict encountered during the work was escalated and resolved by the user.
