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

The current host validates `REMOTEKB` but does not show a complete remote knowledge-base wiring path. Treat it as a required deployment setting rather than evidence that the RAG store is persistent or remote.

## Database readiness

The Case Flow Engine is registered by `AddSentinelCore(...)` itself — it is a required part of the platform, not an opt-in module. A SQL Server database and the modelled tables/sequences must exist before case creation or querying.

`projects/SentinelCore.CaseFlowEngine/migration.sql` currently contains only EF migration-history setup; it does not provision the complete SentinelCore schema. Schema deployment is therefore an external prerequisite in the current codebase.

## Start the model provider

Model profiles are persisted under:

```text
%LOCALAPPDATA%\SentinelCore\model-configuration.json
```

The UI starts with a model card for every tier, configured to use Ollama's `gpt-oss:120b-cloud` model at the local Ollama endpoint. Saved profiles override these defaults tier by tier, so a first-run profile file is not required. The Model Configuration page can be used to review or change the defaults and save them. The selected `AgentPresetDefinition` supplies the tier; `ModelResolver` requires a matching profile, which the UI host provides.

Supported provider values are implemented in `SentinelChatClientFactory`:

- Ollama
- OpenAI
- Azure OpenAI
- GitHub Models
- Anthropic
- Azure AI Foundry OpenAI-compatible endpoint
- Azure AI inference endpoint
- ONNX Runtime GenAI

For Ollama, the default chat and embedding endpoint is `http://127.0.0.1:11434`. The whitelist defaults to the `nomic-embed-text` embedding model. The default chat model is an Ollama cloud model; Ollama must be running, signed in to an account with cloud access, and able to reach the cloud service.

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
SentinelCoreSettings settings = new()
{
    SqlConnectionString = caseFlowConnectionString,
    OrchestrationType = OrchestrationType.TheCore,
    TierModels = loadedTierModels
};

services.AddSentinelCore(settings);
services.AddSentinelCoreUi();
```

Other hosts should preserve the same separation:

- `AddSentinelCore(...)` for the platform **and** the required Case Flow Engine (`SqlConnectionString` must be set).
- Host-owned presentation services only in the host.

## Startup order

1. Generic host starts.
2. Persisted MCP definitions are loaded.
3. Each persisted MCP server is started best-effort.
4. The WPF main window is shown.
5. `AISystemsInitialization` starts/validates MCP servers again and initializes the selected orchestration.
6. Agent construction resolves each required model tier and builds the workflow.

An MCP server failure is logged; it does not prevent the rest of the host from starting. A missing required model tier can prevent orchestration initialization because an agent cannot be constructed without its tier profile.

## First operator action

1. Review the prefilled profiles on **Model Configuration** and save any changes. Ensure the local Ollama service and cloud access are available.
2. Configure MCP servers on the **MCP Servers** page.
3. Use **Chat** mode for a direct answer.
4. Use **Investigation** mode to create a case and invoke the investigation graph.

The UI stamps every outbound operator message with the fixed `CoreUi` source and a per-message HMAC signature. Inputs without those stamps do not reach a model.

## Known setup gaps

- No complete database provisioning script is present.
- Installer/deployment packaging is not present.
- `REMOTEKB` is required but the current RAG index is in memory.
- Some hosts or non-WPF entry points may require the same registrations to be added explicitly.
- Agent initialization depends on external model endpoints being available.

