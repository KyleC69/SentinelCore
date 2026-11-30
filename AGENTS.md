# AGENTS.md

Instructions for interactive and autonomous coding agents working in this repository.

## Agent skills

### Issue tracker

GitHub issues on `KyleC69/SentinelCore`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default label vocabulary — the five canonical roles, label strings as-is (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: root `GLOSSARY.md` plus `docs/ADR/`. See `docs/agents/domain.md`.

## Related constraint documentation

- `.github/copilot-instructions.md` — core conventions, design principles, and MAF platform notes that apply to every change in this repo
- `architecture/pattern-lock.md` — the locked architectural patterns (PL-n) that review and architecture tests enforce; changes must not violate these
- `docs/Documentation-Manifest.md` — the inventory of documentation and its authority status; consult it before trusting any doc's claims
- `GLOSSARY.md` — canonical domain vocabulary
