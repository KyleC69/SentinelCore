// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SentinelCoreServiceExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



#pragma warning disable MEAI001 // Experimental API


using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using ModelContextProtocol.Authentication;

using SentinelCore.CaseFlowEngine.Infrastructure.DependencyInjection;
using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Events;
using SentinelCore.Contracts.Mcp;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.Core.Tools;
using SentinelCore.Orchestrations.Agents.Middleware;
using SentinelCore.Orchestrations.Application;
using SentinelCore.Orchestrations.Infrastructure.Embeddings;
using SentinelCore.Orchestrations.Infrastructure.Providers;
using SentinelCore.Orchestrations.Infrastructure.Settings;
using SentinelCore.Orchestrations.Mcp;
using SentinelCore.Orchestrations.Rag;
using SentinelCore.Orchestrations.Services;
using SentinelCore.Orchestrations.Workflows;
using SentinelCore.Safety;
using SentinelCore.Safety.DependencyInjection;
using SentinelCore.Security;
using SentinelCore.Security.Infrastructure.DependencyInjection;




namespace SentinelCore.Orchestrations.Infrastructure.DependencyInjection;





/// <summary>
///     Provides extension methods for integrating SentinelCore into a host application.
///     This is the single public entry point for all SentinelCore library registration.
/// </summary>
public static class SentinelCoreServiceExtensions
{



    /// <summary>
    ///     Adds the core SentinelCore services to the specified <see cref="IServiceCollection" />.
    ///     This method configures essential services and dependencies required for the SentinelCore framework.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection" /> to which the services will be added.</param>
    /// <param name="configuration">
    ///     The host configuration. Runtime settings are bound from it as sections, so the value a
    ///     consumer reads is the value the settings surface saved — there is no second copy.
    /// </param>
    /// <returns>The updated <see cref="IServiceCollection" /> with the SentinelCore services registered.</returns>
    /// <remarks>
    ///     This method performs the following actions:
    ///     <list type="bullet">
    ///         <item>Binds every runtime settings section from <paramref name="configuration" />.</item>
    ///         <item>Registers the runtime settings store, service, and section validators.</item>
    ///         <item>Registers the orchestration, agent, safety, provenance, and MCP services.</item>
    ///     </list>
    ///     Database connection strings are environment material, not settings: they come from
    ///     <c>SENTINEL_CORE</c> and <c>REMOTEKB</c> and are never persisted.
    /// </remarks>
    public static IServiceCollection AddSentinelCore(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // -- Case Flow Engine: required persistence seam --
        // The CFE owns case lifecycle state and every SQL-backed store, so it is registered here as
        // part of the platform rather than left to the host: a host that calls only AddSentinelCore
        // gets a resolvable graph. The connection string is environment material, and a host that
        // cannot supply one cannot run the platform, so registration fails fast instead of failing
        // on the first case query or on the startup schema pass.
        services.AddCaseFlowEngine(Environment.GetEnvironmentVariable("SENTINEL_CORE") ?? throw new InvalidOperationException("The SENTINEL_CORE connection string is required: the Case Flow Engine is registered by AddSentinelCore."));

        // -- Bind every runtime settings section -- nope broken by copilot
        services.Configure<OrchestrationOptions>(configuration.GetSection("Orchestration"));
        services.Configure<DiagnosticsOptions>(configuration.GetSection("Diagnostics"));
        services.Configure<NotificationOptions>(configuration.GetSection("Notifications"));
        services.Configure<RagSearchOptions>(configuration.GetSection("Rag"));
        services.Configure<DomainKnowledgeOptions>(configuration.GetSection("DomainKnowledge"));

        // -- Runtime settings document: one store, one writer, one set of validators --
        services.AddRuntimeSettings();

        // -- SentinelCoreSettings: one instance behind both seams --
        // SentinelAgentFactory injects the settings directly while ModelResolver, OrchestrationControl,
        // and the UI consume IOptions<SentinelCoreSettings> — bridging the singleton onto the options
        // value keeps every seam on a single settings object; there is no second copy.
        services.AddOptions<SentinelCoreSettings>();
        services.AddSingleton<SentinelCoreSettings>(sp => sp.GetRequiredService<IOptions<SentinelCoreSettings>>().Value);

        // Cards are decisions, not defaults: no per-tier seeding exists. An unconfigured card is a
        // gate condition the operator resolves on the Model Configuration page; the migrated configuration
        // document supplies the cards for an upgrade, not the code.

        // -- Signal whitelist component -- //TODO: MUST verify that the whitelist is actually working and that the whitelist admin service is reachable from the UI
        // Entries stay with the whitelist facility; only its options share the settings document.
        // The embedder resolves the platform's single embedding card and reports card health, which the
        // model gate reads to raise system degradation.
        services.AddSingleton<EmbeddingCardHealthMonitor>();
        services.AddSingleton<IEmbeddingCardHealth>(sp => sp.GetRequiredService<EmbeddingCardHealthMonitor>());
        services.AddSingleton<ISignalEmbedder, ModelCardSignalEmbedder>();
        services.AddSingleton<IWhitelistStore, WhitelistStore>();
        services.AddTransient<IWhitelistAdminService, WhitelistAdminService>();
        

        // -- Signal embedding backfill utility --
        // One operator-invoked run fills the Embedding column of signals recorded without a vector. It
        // shares the embedder with the whitelist facility, so its AI dependency stays on this side of the
        // seam exactly as the whitelist admin surface keeps it.
        services.AddTransient<ISignalEmbeddingBackfillService, SignalEmbeddingBackfillService>();

        services.AddSingleton<IWorkflowEventProcessor, WorkflowEventProcessor>();

        // -- Always-on core services --


        services.AddTransient<IPatternMatcher, SemanticPatternMatcher>();

        // -- RAG Search Services --
        // Register RAG search options with defaults from settings
        services.AddSingleton<IRagSearchService, RagSearchService>();



        services.AddSingleton<IOrchestrationControl, OrchestrationControl>();
        // The provider factory is a single instance across both seams so the endpoint-keyed transport cache
        // actually outlives individual resolutions; it keeps no scoped state.
        services.AddSingleton<ModelProviderFactory>();
        services.AddSingleton<IChatClientFactory>(sp => sp.GetRequiredService<ModelProviderFactory>());//<---- Why is this  GetService necessary??
        services.AddSingleton<IEmbeddingGeneratorFactory>(sp => sp.GetRequiredService<ModelProviderFactory>());
        services.AddSingleton<ISentinelCoreEvents, SentinelCoreEvents>();
        // The local tool catalog defers materialization until first use: the spawn-agent tool is
        // itself one of the registered local tools and it consumes the agent factory, so the factory
        // must be constructible before its tools are.
        services.AddSingleton<ILocalToolCatalog>(sp => new LocalToolCatalog(() => sp.GetServices<AITool>()));
        services.AddSingleton<ISentinelAgentFactory, SentinelAgentFactory>();
        // Register the model resolver used by AgentProfileBuilder
        services.AddSingleton<IModelResolver, ModelResolver>();
        // AgentProfileBuilder is obsolete – no longer registered.
        services.AddSingleton<ISystemReporter, SystemReporter>();
        services.AddSingleton<IWorkflowEventProcessor, WorkflowEventProcessor>();
        // Executor creation lives behind the port so TheCoreWorkflow does not consume IServiceProvider
        // (dependency inversion at the composition root).
        services.AddSingleton<IExecutorFactory, ExecutorFactory>();
        services.AddSingleton<TheCoreWorkflow>();
        services.AddSingleton<CaseEngineTools>();
        RegisterLocalAgentTools(services);



        services.AddSingleton<IOrchestrationFactory, OrchestrationFactory>();

        services.RegisterExecutors();

        // -- Safety engine --
        // One options type: the engine, its rules, and the executors that stamp safety metadata
        // all read the section bound from configuration.
        SafetyEngineOptions safetyOptions = new();
        configuration.GetSection("Safety").Bind(safetyOptions);
        services.AddSentinelCoreSafety(safetyOptions);

        // -- Message provenance security --
        // Signs messages stamped by approved entry points and quarantines anything that
        // fails validation. Registered for every host that uses AddSentinelCore.
        // The signing key remains install material read by the key provider; only the runtime
        // provenance options are bound from configuration.
        SentinelSecurityOptions provenanceOptions = new();
        configuration.GetSection("Provenance").Bind(provenanceOptions);
        services.AddSentinelSecurity(existing =>
        {
            existing.MaxReplayCacheSize = provenanceOptions.MaxReplayCacheSize;
            existing.QuarantineDirectory = provenanceOptions.QuarantineDirectory;
            existing.TimestampTolerance = provenanceOptions.TimestampTolerance;
        });

        // -- MCP server registry --
        // Stores server definitions in %APPDATA%\SentinelCore\mcp-servers.json unless
        // the SENTINEL_MCP_REGISTRY_PATH environment variable overrides it.
        string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string defaultRegistryPath = Path.Combine(appDataPath, "SentinelCore", "mcp-servers.json");
        string registryPath = Environment.GetEnvironmentVariable("SENTINEL_MCP_REGISTRY_PATH") ?? defaultRegistryPath;
        string tokenCachePath = Path.Combine(Path.GetDirectoryName(registryPath)!, "mcp-tokens.bin");

        services.AddSingleton<IMcpServerRegistry, McpServerRegistry>();
        services.AddSingleton<IMcpServerRegistryStore>(sp => new JsonFileMcpServerRegistryStore(registryPath, sp.GetRequiredService<ILogger<JsonFileMcpServerRegistryStore>>()));
        services.AddSingleton<ITokenCache>(_ => new DpapiTokenCache(tokenCachePath));
        services.AddSingleton<IMcpConnectionFactory, McpConnectionFactory>();
        // McpServerRegistryInitializer moved to App.xaml.cs OnStartup for explicit control


        return services;
    }








    /// <summary>
    ///     Registers the in-process agent tools that <see cref="AgentToolSelection" /> can bind to an agent
    ///     alongside MCP-server tools.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection" /> to which the tools will be added.</param>
    /// <returns>The updated <see cref="IServiceCollection" /> with the local agent tools registered.</returns>
    /// <remarks>
    ///     Only invocable tools are registered here: every registration creates its tool through
    ///     AIFunctionFactory.Create, so each derives from <see cref="AIFunction" />. Plain
    ///     <see cref="AITool" /> metadata stubs cannot be invoked by an agent and are not registered in
    ///     this catalog.
    /// </remarks>
    [Experimental("MEAI001")]
    private static IServiceCollection RegisterLocalAgentTools(IServiceCollection services)
    {
        services.AddSingleton<MsLearnMcpTools>();
        services.AddSingleton<AITool>(sp =>
        {
            MsLearnMcpTools learnTools = sp.GetRequiredService<MsLearnMcpTools>();
            return AIFunctionFactory.Create(learnTools.SearchDocs, "sc_knowledge_search_docs", "Performs semantic search against Microsoft official technical documentation.");
        });

        services.AddSingleton<AITool>(sp =>
        {
            MsLearnMcpTools learnTools = sp.GetRequiredService<MsLearnMcpTools>();
            return AIFunctionFactory.Create(learnTools.FetchDocs, "sc_knowledge_fetch_docs", "Fetches a Microsoft documentation page and converts it into markdown format.");
        });

        services.AddSingleton<AITool>(sp =>
        {
            MsLearnMcpTools learnTools = sp.GetRequiredService<MsLearnMcpTools>();
            return AIFunctionFactory.Create(learnTools.SearchCodeSamples, "sc_knowledge_search_code_samples", "Searches for official Microsoft and Azure code snippets and examples.");
        });

        services.AddSingleton<AgentSpawnTools>();
        services.AddSingleton<AITool>(sp =>
        {
            AgentSpawnTools spawnTools = sp.GetRequiredService<AgentSpawnTools>();
            return AIFunctionFactory.Create(spawnTools.SpawnAgent, "sc_internal_spawn_agent", "Spawns a one-shot utility agent with the requested tool groups, runs the supplied task and returns the agent's answer.");
        });

        services.AddSingleton<AITool>(sp =>
        {
            CaseEngineTools caseEngineTools = sp.GetRequiredService<CaseEngineTools>();
            return AIFunctionFactory.Create(caseEngineTools.CreateCaseAsync, "sc_internal_case_create", "Creates a new investigative case for the Sentinel Core platform from a natural-language signal description.");
        });

        services.AddSingleton<AITool>(sp =>
        {
            CaseEngineTools caseEngineTools = sp.GetRequiredService<CaseEngineTools>();
            return AIFunctionFactory.Create(caseEngineTools.InsertReport, "sc_internal_case_insert_report", "Inserts the final investigation report for a case.");
        });



        return services;
    }
}
