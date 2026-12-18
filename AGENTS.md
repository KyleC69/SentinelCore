# AGENTS.md

Instructions for interactive and autonomous coding agents working in this repository.

## Reading order (binding)

`AGENTS.md` (this file) and `.github/copilot-instructions.md` load automatically. Every other governing
document is reached by following the links below, and following them is required, not optional:

1. **Before naming any domain concept in code, issues, tests, or reports** — read `GLOSSARY.md` and use
   its vocabulary. The `_Avoid_` entries are prohibited terms. A missing term is reported for
   `/domain-modeling`; it is never invented.
2. **Before citing any component document as authority** — read `docs/Documentation-Manifest.md`. It is
   the index and the authority register: design documents state intent, protocol documents state
   invariants, reference documents describe current behavior, and ADRs are read by their status
   (rejected and withdrawn records are history only). A document the manifest indexes but the
   repository lacks is a defect to report, not a source to cite.
3. **Before working in a governed area** — read the related `<Component>-Design.md` and
   `<Component>-Protocol.md`. If the task conflicts with any of them, stop and report the conflict to
   the user (see "Governing Document conflicts" below); never adjust the documentation to fit the work.
4. **Instruction files** under `.github/instructions/` bind the work their `applyTo` scope covers:
   `unit-testing.instructions.md` is the single authority for every testing rule,
   `architectural-conflict-protocol.instructions.md` defines the authority hierarchy and drift
   detection, and `dotnet-architecture-good-practices.instructions.md` governs DDD and .NET practice.



## Agent constraints (non-negotiable)

**Constraint integrity** — agents must never create or edit agent customization files
(`.copilot/instructions/*`, `.github/copilot-instructions.md`, `.github/instructions/*`, `AGENTS.md`),
design docs (`docs/`,
`docs/ADR/`, `GLOSSARY.md`), or any design-pattern lock or drift-prevention document, except when
the user explicitly asks for exactly that change in the current request. When implementing or
refactoring per an existing design doc, follow it as written. If the requested work conflicts with
the documented design — including documented "deliberately absent" decisions in contracts — STOP and
alert the user that proceeding as requested would cause drift, present the conflict, and let the
user decide: proceed as documented, amend the doc via explicit instruction, or re-scope the work.
Silently adjusting the documentation to fit a refactor is prohibited: the user must see the drift
before it is recorded as accepted design.
- Use of git commands are strictly forbidden unless explicitly requested by the user. Agents must never make changes to the repository without explicit user instruction.




## Agent skills

### Issue tracker

GitHub issues on `KyleC69/SentinelCore`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default label vocabulary — the five canonical roles, label strings as-is (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Governing Document conflicts
**A document that allows behavior that another document prohibits is a critical alignment issue. The reverse is also true. A document that prohibits behavior that another document allows is also a critical alignment issue.** These are extremely important to the integrity of the system and must be treated with the highest priority and the user must be alerted immediately. The full authority hierarchy, conflict-resolution rules, and drift-detection criteria live in `.github/instructions/architectural-conflict-protocol.instructions.md`.


Single-context: root `GLOSSARY.md`, ADRs at `docs/ADR/` (each record is read by its own status; rejected or withdrawn records are history only and are never cited as active authority), design docs indexed by `docs/Documentation-Manifest.md`, which is also the authority register and naming convention. See `docs/agents/domain.md`.

## Related constraint documentation

- `.github/copilot-instructions.md` — core conventions, design principles, and MAF platform notes that apply to every change in this repo
- `GLOSSARY.md` — canonical domain vocabulary



## Repo Root see `docs/repository-layout.md`
