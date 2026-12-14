# MCP Server Registry Component

**Class:** Reference
**Status:** Current behavior

This document describes how the MCP server registry is implemented today. It is not authority for intent (see [MCP Server Registry Design](McpServerRegistryComponent-Design.md)) or for invariants (see [MCP Server Registry Protocol](McpServerRegistry-Protocol.md)).

## Components

| Type | Role |
| --- | --- |
| `McpServerDefinition` | Immutable persisted connection definition |
| `IMcpServerRegistry` | Registration, list, start/stop, and tool-cache contract |
| `McpServerRegistry` | In-memory registry and live connection owner |
| `JsonFileMcpServerRegistryStore` | Persistent JSON definitions |
| `McpConnectionFactory` | Creates stdio or HTTP MCP transports |
| `DpapiTokenCache` | OAuth token cache for HTTP servers |
| `McpToolTimeoutFunction` | Per-tool invocation timeout wrapper |

## Transports

### stdio

A stdio definition contains:

- executable command
- argument list
- optional working directory
- environment variable dictionary

The connection factory launches and owns the MCP client process through the Model Context Protocol SDK.

### HTTP

An HTTP definition contains an absolute endpoint and optional OAuth settings. OAuth uses a loopback callback and a DPAPI-backed token cache.

## Definition and persistence

Definitions are persisted by default to:

```text
%APPDATA%\SentinelCore\mcp-servers.json
```

`SENTINEL_MCP_REGISTRY_PATH` overrides the path. Definition saves use a temporary file and replacement to avoid readers observing a partial JSON document.

Registry mutations are transactional at the in-memory boundary:

- duplicate ids are rejected;
- a registration is removed from memory if persistence fails;
- removal stops the client and persists the updated definition set.

## Lifecycle

```mermaid
stateDiagram-v2
	[*] --> Stopped: loaded / registered
	Stopped --> Starting
	Error --> Starting
	Starting --> Connected: initialize + list tools
	Starting --> Error: start/list timeout or failure
	Starting --> Stopped: caller cancellation
	Connected --> Stopped: StopAsync
	Connected --> [*]: registry disposal
```

Start performs the MCP initialization handshake and lists tools within bounded time:

- handshake/list/start operation: 60 seconds
- per-server tool listing operation: 30 seconds
- client initialization handshake configured for 30 seconds

Connected clients become the source for the registry's `AITool` cache. Starting/stopping a server refreshes that cache and raises `ToolCacheChanged`.

## Startup behavior

The WPF host:

1. loads persisted definitions;
2. attempts to start every loaded server;
3. logs individual start failures and continues;
4. initializes the orchestration after the registry has been attempted.

`AISystemsInitialization` also contains a best-effort pass over registry entries before orchestration initialization. This protects the agent tool catalog from missing live tools, but orchestration initialization still succeeds with an empty tool group when no matching server is connected.

## Tool visibility

Only connected servers contribute tools. `SentinelAgentFactory` combines those live tools with local in-process tools, validates the naming scheme, and binds the resulting selection to an agent at construction time.

The registry does not push tools into already-built agents. Rebuilding/refreshing the agent after a server or tool change is required.

## Failure policy

- A corrupt/unreadable registry file produces an empty definition list after logging.
- One failed server start does not abort loading other definitions.
- One failed tool listing does not discard tools from all other connected servers.
- Duplicate tool names across MCP servers use the first encountered catalog entry and log a warning.
- A local tool name collision is a code defect and fails agent construction.

## UI

`McpServersViewModel` uses the registry to:

- list server rows;
- add definitions;
- start or stop a selected server;
- remove a server;
- refresh after registry events.

The server page is a lifecycle/configuration view, not a per-agent authorization view. Tool authorization is implemented through presets and call-site `AgentToolSelection`.
