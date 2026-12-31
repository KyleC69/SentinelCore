# Repository Layout

This document records where the repository root actually is, so that agents and contributors do not assume the workspace folder and the git root are the same directory.

## Workspace and repository root

- The editor/agent workspace folder is `F:\Solutions\SentinelCore`. This folder is **not** a git repository.
- The git root is `F:\Solutions\SentinelCore\SentinelCore`, one directory below the workspace folder.
- The workspace folder contains the repository as a subdirectory, not as its root.

## Working directory rules

- Run every git command from `F:\Solutions\SentinelCore\SentinelCore`. Running `git` from the workspace folder fails or resolves to an unrelated repository.
- Treat `F:\Solutions\SentinelCore\SentinelCore` as the base for all root-relative paths: `docs/`, `GLOSSARY.md`, ADRs, and solution or project files all live there.
- Do not create `docs/`, ADRs, glossaries, or source files in the workspace folder. Content placed there is outside version control and will not be reviewed, diffed, or committed.
- Confirm the root before any path-sensitive work by running `git rev-parse --show-toplevel`; the expected result is `F:/Solutions/SentinelCore/SentinelCore`.

## Documentation and artifact locations

- Project documentation lives in `docs/` at the git root, as required by the documentation manifest.
- Document change tables can use real values: `git config user.name` returns a valid author, and `git log` returns commit dates.
- Branches for prototypes or side work are created in the git root repository, since they require a repository to exist.

Use this document when determining where to run commands, where to create or edit files, or where documentation and version-controlled artifacts belong.

## Outside the repository

The workspace folder contains items the repository deliberately does not track. They belong to the solution that is open in the IDE, but they are outside version control and have no review or diff trail:

- `Intelligence/` — the private, Native AOT skills-infrastructure library (`SentinelCore.Intelligence`), intentionally in its own repository; the host consumes it over a narrow C ABI. See its own README for the ABI contract.
- `Intelligence.Tests/` — the private test suite that validates the Intelligence catalogue at build time.
- `SentinelCore.slnx`, `SentinelCore.code-workspace`, `global.json`, dot-settings files, `.vs/`, and `Diagrams/` — workspace-level tooling state.

Everything an agent creates as repository content (code, docs, ADRs, configuration) belongs inside `F:\Solutions\SentinelCore\SentinelCore`, not here.

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | 2026-12-12 | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 |Added the outside-the-repository section recording the private Intelligence binary and workspace-level tooling state |
