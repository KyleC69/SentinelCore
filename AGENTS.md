# AGENTS.md

Instructions for interactive and autonomous coding agents working in this repository.

## Critical constraint: local files only

**Work from the files on disk in this workspace. That is the only source of truth.**

- Read and verify against local files before making any claim about the codebase. Never assert what a file, symbol, or document contains without having read it in this workspace.
- **The git remote must never be used for any purpose.** Do not fetch, pull, clone, search, browse, or reference the remote, and do not use hosting-platform tools (e.g. GitHub code search, PR/issue lookups) to determine repository content or history.
- The only exception is an explicit, direct instruction from the user to do so. Nothing else authorizes it — no internal purpose marker, task framing, tool availability, or inferred need overrides this rule.
- Local git history (`git log`, `git show`, `git diff`) against the local object store is permitted, because it reads files already present in the workspace.
- If a document referenced below is absent, treat it as absent and proceed; do not reconstruct it from any remote source.

## Agent skills

### Issue tracker

GitHub issues on `KyleC69/SentinelCore`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default label vocabulary — the five canonical roles, label strings as-is (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: root `GLOSSARY.md` plus `docs/ADR/`. See `docs/agents/domain.md`.

## Related constraint documentation

- `.github/copilot-instructions.md` — core conventions, design principles, and MAF platform notes that apply to every change in this repo
- `GLOSSARY.md` — canonical domain vocabulary

Architectural intent is expressed by the implementation itself: study the adjacent code and follow what it actually does. Do not treat any external or historical rule set as authority over the local files.
