// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         CaseFlowEngineBuilderExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.CaseFlowEngine.Persistence.Schema;
using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.CaseFlowEngine.Infrastructure.DependencyInjection;





/// <summary>
///     Registers the Case Flow Engine's persistence seam.
///     <para>
///         The Case Flow Engine (CFE) is <b>required</b>: it owns case lifecycle state and every
///         SQL-backed store in the platform. There is no disconnected mode and no null-object
///         implementation — a host that cannot reach the database cannot run the platform.
///     </para>
///     <para>
///         This lives in the CFE project rather than in <c>AddSentinelCore</c> to keep the seam
///         honest: the CFE owns its own EF model, its own context factory, and its own store
///         implementations, so the dependency points CFE → Contracts and never
///         Orchestrations → CFE internals. <c>AddSentinelCore</c> depends on this method because
///         the workflow layer resolves <see cref="ICaseFlowEngine" /> and <see cref="IWhitelistStore" />.
///     </para>
/// </summary>
public static class CaseFlowEngineBuilderExtensions
{
    /// <summary>
    ///     Registers the EF Core-backed Case Flow Engine, its persistence stores, the case data
    ///     gateway, and the <see cref="SentinelCoreDBContext" /> factory they all resolve through.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="connectionString">
    ///     The SQL Server connection string for the case-flow database.
    /// </param>
    /// <returns>The updated service collection.</returns>
    /// <remarks>
    ///     Transient lifetimes are deliberate: each store and the case data gateway inject the
    ///     singleton context factory and create a short-lived <see cref="SentinelCoreDBContext" /> per
    ///     operation, so a transient service never captures a scoped dependency and resolves safely
    ///     from any scope.
    ///     The registrations are idempotent — <c>RemoveAll</c> first means a repeated call replaces
    ///     rather than duplicates.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services" /> is <see langword="null" />.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="connectionString" /> is empty or whitespace.</exception>
    public static IServiceCollection AddCaseFlowEngine(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        // The factory is the seam every store resolves through. It is registered in the same call as
        // the stores so the persistence graph can never be partially wired.
        services.AddDbContextFactory<SentinelCoreDBContext>(options => options.UseSqlServer(connectionString));

        // The gateway is what the workflow's evidence executor resolves; it follows the same
        // short-lived-context convention as the stores rather than capturing a context.
        services.RemoveAll<ICaseDataGateway>();
        services.AddScoped<ICaseDataGateway, EfCaseDataGateway>();

        // The schema is script-owned, not migration-owned: the host runs this before any store touches
        // the database, so the shape is repaired in place on startup.
        services.RemoveAll<ICaseFlowSchemaInitializer>();
        services.AddTransient<ICaseFlowSchemaInitializer, CaseFlowSchemaInitializer>();

        services.RemoveAll<ICaseFlowEngine>();
        services.AddTransient<ICaseFlowEngine, Lifecycle.CaseFlowEngine>();

        services.RemoveAll<IEvidenceStore>();
        services.AddTransient<IEvidenceStore, EvidenceStore>();

        services.RemoveAll<IPatternMemoryStore>();
        services.AddTransient<IPatternMemoryStore, PatternMemoryStore>();

        services.RemoveAll<ISignalRepository>();
        services.AddTransient<ISignalRepository, SignalRepository>();

        // The whitelist store is always registered: enablement of the workflow gate is a runtime
        // option, not a registration decision, and the operator must be able to curate the list
        // even when the gate is switched off.
        services.RemoveAll<IWhitelistStore>();
        services.AddTransient<IWhitelistStore, WhitelistStore>();

        return services;
    }
}
