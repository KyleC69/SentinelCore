# Tooling Component Design

## Tool sources

An agent may receive tools from:

1. connected MCP servers through `McpServerRegistry`;
2. local in-process `AITool` functions registered by `AddSentinelCore`.

Local tools currently include:

- Microsoft Learn search
- Microsoft Learn document fetch
- Microsoft Learn code-sample search
- one-shot utility agent spawn
- case creation
- final report insertion
- pattern summary insertion

The final catalog is built when an agent is constructed, not when a server definition is created.

## Tool groups

Tool groups are derived from names, not a per-tool allowlist. Every conforming group name owns a unique prefix:

```text
sc_<lowercase-group-name>_
```

Registered groups include:

- CaseWork
- Execution
- Persistence
- Forensics
- MemoryInspection
- Identity
- NetworkAccess
- Cryptography
- Hardening
- Configuration
- Hardware
- Utilities
- WebResearch
- Knowledge
- Internal

The definitions live in `AgentToolGroupCatalog`.

## Classification rules

| Tool name | Classification |
| --- | --- |
| Starts with a registered `sc_<group>_` prefix | Claimed by that group |
| Starts with `sc_` but matches no group | Suspect; excluded and logged as an error |
| Does not start with `sc_` | Uncategorized; excluded from group/catch-all selection but selectable by explicit name |

The prefix convention makes duplicate or nested group ownership structurally impossible. Unknown group names are configuration defects and fail agent construction.

## Agent tool selection

`AgentToolSelection` supports:

- `None` - bind no tools;
- `All` - bind all claimed, conforming tools;
- `FromGroups(...)` - bind the union of named groups;
- `FromNames(...)` - bind exact names, including foreign uncategorized tools.

A call-site selection replaces a preset's default groups; it does not add to them. This is necessary because MAF agent-level tools and per-run tool options are additive in the framework, so per-call options cannot remove preset tools.

## Preset defaults

| Preset | Default tier | Default tool groups |
| --- | --- | --- |
| Core | Core | Internal, Knowledge, Utilities |
| Manager | Manager | None |
| Classifier | Utility | Utilities (overridden to None by the active workflow call) |
| Safety | Utility | Hardening, Identity, Configuration, Utilities |
| Evidence collector | Worker | Forensics, Persistence, Execution, MemoryInspection, Identity, NetworkAccess, Cryptography, Utilities |
| Worker/researcher | Worker | Same forensic/tool breadth as Evidence collector |
| Adversarial | Worker | Same forensic/tool breadth as Evidence collector |
| Report writer | Utility | Internal, Utilities |
| Utility | Utility | Utilities |
| Aggregator | Utility | Internal, Utilities |

`SentinelAgentFactory` enforces that a Manager is never built with tools, regardless of overrides.

## Tool cache refresh

The factory reads the MCP registry cache plus local tools. On an MCP start/stop:

1. the registry rebuilds its wrapped MCP `AITool` list;
2. `ToolCacheChanged` is raised;
3. the agent factory refreshes its copy and reports the merged manifest;
4. future agents see the new catalog.

Existing agent instances retain their construction-time catalog.

## Invocation controls

- MCP tools are wrapped with `McpToolTimeoutFunction`.
- `AllowMultipleToolCalls` is enabled on agent chat options.
- Tool mode is automatic.
- Duplicate MCP tool names use the first registration.
- Duplicate local tool names abort construction because they are a code defect.
- Suspect names are unreachable even through named resolution.

## Investigation and remediation boundary

Tool groups are observational and investigative by design. The platform's safety claim depends on MCP servers honoring read-only behavior; the registry itself does not inspect a tool implementation or remotely prove that it cannot mutate state.

New destructive/remediating capabilities require a separate human-approval design and should not be hidden behind an existing investigative group.

## Adding a tool

For an MCP tool:

1. choose the owning `sc_<group>_` prefix;
2. expose it from a registered MCP server;
3. ensure list-tools returns it;
4. confirm the required agents include that group;
5. verify startup manifest and timeout behavior.

For a local tool:

1. implement a concrete boundary service;
2. register a real `AIFunction` via `AIFunctionFactory.Create`;
3. give it a unique conforming name;
4. add it to the desired preset groups;
5. avoid registering metadata-only `AITool` stubs that cannot be invoked.

