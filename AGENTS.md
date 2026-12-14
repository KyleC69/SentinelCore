# AGENTS.md

Instructions for interactive and autonomous coding agents working in this repository.



## Agent constraints (non-negotiable)

**Constraint integrity** — agents must never create or edit agent customization files
(`.copilot/instructions/*`, `.github/copilot-instructions.md`, `AGENTS.md`), design docs (`docs/`,
`docs/ADR/`, `GLOSSARY.md`), or any design-pattern lock or drift-prevention document, except when
the user explicitly asks for exactly that change in the current request. When implementing or
refactoring per an existing design doc, follow it as written. If the requested work conflicts with
the documented design — including documented "deliberately absent" decisions in contracts — STOP and
alert the user that proceeding as requested would cause drift, present the conflict, and let the
user decide: proceed as documented, amend the doc via explicit instruction, or re-scope the work.
Silently adjusting the documentation to fit a refactor is prohibited: the user must see the drift
before it is recorded as accepted design (see ADR-0001 precedent: pure DTOs, deliberate omissions).

## Agent skills

### Issue tracker

GitHub issues on `KyleC69/SentinelCore`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default label vocabulary — the five canonical roles, label strings as-is (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: root `GLOSSARY.md`, ADRs at `docs/ADR/` (each record is read by its own status; rejected or withdrawn records are history only and are never cited as active authority), design docs indexed by `docs/Documentation-Manifest.md`, which is also the authority register and naming convention. See `docs/agents/domain.md`.

## Related constraint documentation

- `.github/copilot-instructions.md` — core conventions, design principles, and MAF platform notes that apply to every change in this repo
- `GLOSSARY.md` — canonical domain vocabulary


## Repo Root see `docs/repository-layout.md`
