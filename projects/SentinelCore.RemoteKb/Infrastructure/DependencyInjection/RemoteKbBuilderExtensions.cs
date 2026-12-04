// Solution: SentinelCore
// Project:   SentinelCore.RemoteKb
// File:         RemoteKbBuilderExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.RemoteKb.Persistence;
using SentinelCore.RemoteKb.Persistence.Schema;




namespace SentinelCore.RemoteKb.Infrastructure.DependencyInjection;





/// <summary>
///     Registers the Remote Knowledge Base's persistence seam.
///     <para>
///         RemoteKb owns a <b>second, independent database</b> (<c>REMOTEKB</c>) alongside the Case Flow
///         Engine's <c>SENTINEL_CORE</c>. The knowledge source is remotely hosted and indexed locally;
///         entity types stay inside this project so consumers never inherit remote-model shape or
///         overhead.
///     </para>
///     <para>
///         This project exists separately from <c>SentinelCore.CaseFlowEngine</c> so the two databases
///         stay independent: knowledge retrieval can be referenced (and regenerated, and shipped) without
///         taking a dependency on the case lifecycle engine, and Power Tools regeneration for this
///         database is scoped to its own project.
///     </para>
///     <para>
///         <b>Status:</b> the EF surface is scaffolded but no consumer is wired yet. The registration is
///         provided so the host can opt in with one call once tables are generated — mirroring
///         <c>AddCaseFlowEngine</c> so the two seams stay symmetric.
///     </para>
/// </summary>
public static class RemoteKbBuilderExtensions
{
    /// <summary>
    ///     Registers the RemoteKb EF Core context factory.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="connectionString">The SQL Server connection string for the remote knowledge database.</param>
    /// <returns>The updated service collection.</returns>
    /// <remarks>
    ///     Idempotent: the factory registration is removed first, so a repeated call replaces rather than
    ///     duplicates. Store implementations are added here as they are generated, keeping the same
    ///     "register the factory together with the stores it feeds" rule the Case Flow Engine follows.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services" /> is <see langword="null" />.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="connectionString" /> is empty or whitespace.</exception>
    public static IServiceCollection AddRemoteKb(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        // The factory is the seam every store resolves through. It is registered in the same call as the
        // stores so the persistence graph can never be partially wired.
        services.RemoveAll<IDbContextFactory<SentinelRAGDBContext>>();
        services.AddDbContextFactory<SentinelRAGDBContext>(options => options.UseSqlServer(connectionString));

        // The schema is script-owned, not migration-owned: the host runs this before any store touches
        // the database, so the shape is repaired in place on startup.
        services.RemoveAll<IRemoteKbSchemaInitializer>();
        services.AddTransient<IRemoteKbSchemaInitializer, RemoteKbSchemaInitializer>();

        // Transient, matching the Case Flow Engine's stores: each store injects the singleton factory and
        // creates a short-lived context per operation, so it never captures a scoped dependency.
        services.RemoveAll<IDomainKnowledgeStore>();
        services.AddTransient<IDomainKnowledgeStore, DomainKnowledgeStore>();

        return services;
    }
}
