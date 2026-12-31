# Getting Started

## Supported runtime

The current projects target .NET 10. The WPF, orchestration, and case-flow projects target Windows 10 platform assemblies and declare a runtime floor of Windows 10 build 17763. Do not substitute .NET 11 packages.

## Required configuration

The UI host fails fast when either database setting is absent:

| Environment variable | Purpose |
| --- | --- |
| `SENTINEL_CORE` | SQL Server connection string used by the Case Flow Engine |
| `REMOTEKB` | Required startup marker for the remote knowledge-base connection |
| `SENTINEL_KEY` | Shared HMAC signing key read once by the security module |

Optional:

| Environment variable | Purpose | Default |
| --- | --- | --- |
| `SENTINEL_MCP_REGISTRY_PATH` | JSON file containing MCP server definitions | `%APPDATA%\SentinelCore\mcp-servers.json` |

Use strong secrets and do not place connection strings or `SENTINEL_KEY` in source control.

`REMOTEKB` is the SQL Server connection string of the remote knowledge base. The host registers it with `AddRemoteKb(...)` and brings its schema to the shape its stores expect before any work starts, using embedded SQL scripts; a database that is missing or has drifted is repaired in place, and a shape that cannot be repaired fails startup.

## Database readiness

The Case Flow Engine is registered by `AddSentinelCore(...)` itself — it is a required part of the platform, not an opt-in module. A SQL Server database and the modelled tables/sequences must exist before case creation or querying; the engine validates and persists but does not provision schema on first run. Schema deployment is therefore an external prerequisite in the current codebase.

No complete database provisioning script ships in the repository. The remote knowledge base is the counter-example: its schema is initialized at startup from embedded SQL scripts.

## Start the model provider

Model profiles are persisted under:

```text
%LOCALAPPDATA%\SentinelCore\model-configuration.json
```

Runtime settings — including the settings sections consumed by the host — are persisted under:

```text
%LOCALAPPDATA%\SentinelCore\runtime-settings.json
```

`SentinelCoreSettings` is registered by `AddSentinelCore` itself and overlaid by the persisted model configuration document. Nothing is seeded and nothing falls back: model cards are keyed by the alias each preset binds through, a card entry is a decision, and a preset without a card is a gate condition. The Model Configuration page is where cards are reviewed and saved; `ModelResolver` requires a matching profile.

Supported provider values are implemented in `ModelProviderFactory` (behind `IChatClientFactory`):

- Ollama
- OpenAI
- Azure OpenAI
- GitHub Models
- Anthropic
- Azure AI Foundry OpenAI-compatible endpoint
- Azure AI inference endpoint
- ONNX Runtime GenAI

For Ollama, the conventional local endpoint is `http://127.0.0.1:11434`. The single embedding card (`SentinelCoreSettings.EmbeddingModel`) warrants the platform embedding dimension and serves every vector consumer; unset or unusable, vector capabilities suspend and investigation continues. If a card names an Ollama cloud model, Ollama must be running, signed in to an account with cloud access, and able to reach the cloud service.

## Build and run

From the repository root:

```powershell
dotnet restore ../SentinelCore.slnx
dotnet build ../SentinelCore.slnx --tl:off
dotnet run --project projects/SentinelCore.UI/SentinelCore.UI.csproj
```

The WPF host is the current runnable application. It requires Windows and a usable graphical session.

## Host composition example

The following mirrors the current UI composition boundary:

```csharp
services.AddSentinelCore(hostConfiguration); // reads SENTINEL_CORE from the environment and registers the Case Flow Engine
services.AddRemoteKb(remoteKbConnectionString);
services.AddSentinelCoreUi();
```

Other hosts should preserve the same separation:

- `AddSentinelCore(IConfiguration)` for the platform **and** the required Case Flow Engine; connection strings are environment material read inside the registration, never persisted.
- `AddRemoteKb(...)` for the remote knowledge base, if the host uses one.
- Host-owned presentation services only in the host.

## Startup order

1. Generic host starts.
2. The remote knowledge-base schema is brought up to the shape its stores expect; an unrepairable shape fails startup.
3. Persisted MCP definitions are loaded.
4. Each persisted MCP server is started best-effort.
5. The WPF main window is shown.
6. `AISystemsInitialization` starts/validates MCP servers again and initializes the selected orchestration.
7. Agent construction resolves each preset's model card and builds the workflow.

An MCP server failure is logged; it does not prevent the rest of the host from starting. A preset without a bound model card is a gate condition: agent construction fails rather than falling back, and that can prevent orchestration initialization.

## First operator action

1. Configure the model cards on **Model Configuration** and save. Every preset that agent construction needs must resolve to a card; a missing card is a gate condition. Ensure the endpoint a card names is reachable.
2. Configure MCP servers on the **MCP Servers** page.
3. Use **Chat** mode for a direct answer.
4. Use **Investigation** mode to create a case and invoke the investigation graph.

The UI stamps every outbound operator message with the fixed `CoreUi` source and a per-message HMAC signature. Inputs without those stamps do not reach a model.

## Known setup gaps

- No complete database provisioning script for the case database is present.
- Installer/deployment packaging is not present.
- Whitelist storage exists, but its match and retrieval methods are unimplemented seams and the whitelist executor is not wired into the connected workflow graph.
- Some hosts or non-WPF entry points may require the same registrations to be added explicitly.
- Agent initialization depends on external model endpoints being available.

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 | Documented the AddRemoteKb seam and startup schema initialization; removed the stale migration.sql and default-model claims; updated the composition example to AddSentinelCore(IConfiguration); added the runtime settings document path; refreshed known gaps |
