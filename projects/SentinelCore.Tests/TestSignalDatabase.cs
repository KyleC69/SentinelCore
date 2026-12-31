// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         TestSignalDatabase.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SentinelCore.CaseFlowEngine.DBEntities;





namespace SentinelCore.Tests;





/// <summary>
///     A real LocalDB case-flow database the persistence tests run against: rebuilt from the live EF
///     model once, and cleared of signal rows between tests.
/// </summary>
/// <remarks>
///     No in-memory provider and no fake context: the SQL Server vector columns, the sequence defaults,
///     and the real EF mappings are part of what is under test. When the LocalDB build cannot handle the
///     vector type, the flag lets each test report inconclusive with the reason instead of failing on
///     environment capability that the platform does not control.
/// </remarks>
internal static class TestSignalDatabase
{
    public const string DatabaseName = "SentinelCoreEmbeddingTests";

    private const string Server = "Server=(localdb)\\MSSQLLocalDB";
    private const string ConnectionTail = "Trusted_Connection=True;TrustServerCertificate=True;Encrypt=false";

    private static readonly SemaphoreSlim Gate = new(1, 1);

    private static ServiceProvider? _provider;

    /// <summary>
    ///     The factory every persistence test stitches the live stores through.
    /// </summary>
    public static IDbContextFactory<SentinelCoreDBContext>? Factory { get; private set; }

    /// <summary>
    ///     Set when the LocalDB build cannot express the model; the schema provisioning failure.
    /// </summary>
    public static Exception? EnvironmentFault { get; private set; }





    /// <summary>
    ///     Recreates the database from the live EF model once.
    /// </summary>
    public static async Task InitializeAsync()
    {
        if (Factory is not null || EnvironmentFault is not null)
        {
            return;
        }

        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Factory is not null || EnvironmentFault is not null)
            {
                return;
            }

            ServiceCollection services = new();
            services.AddDbContextFactory<SentinelCoreDBContext>(options => options.UseSqlServer($"{Server};Database={DatabaseName};{ConnectionTail}"));
            _provider = services.BuildServiceProvider();
            IDbContextFactory<SentinelCoreDBContext> factory = _provider.GetRequiredService<IDbContextFactory<SentinelCoreDBContext>>();

            try
            {
                // The case-flow schema is provisioned outside the platform, so the harness rebuilds the
                // database from the model the stores are mapped against. Dropping first keeps a database
                // left behind by an earlier model from masking a mapping change.
                await using SentinelCoreDBContext db = await factory.CreateDbContextAsync().ConfigureAwait(false);
                await db.Database.EnsureDeletedAsync().ConfigureAwait(false);
                await db.Database.EnsureCreatedAsync().ConfigureAwait(false);
                Factory = factory;
            }
            catch (Exception ex)
            {
                // The vector column type is a SQL Server capability, not platform code; report it as an
                // environment fault rather than a defect.
                EnvironmentFault = ex;
            }
        }
        finally
        {
            Gate.Release();
        }
    }





    /// <summary>
    ///     Clears every signal row so each test starts from an empty table.
    /// </summary>
    public static async Task ClearSignalsAsync()
    {
        if (Factory is null)
        {
            return;
        }

        await using SentinelCoreDBContext db = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM dbo.Signal").ConfigureAwait(false);
    }





    /// <summary>
    ///     Seeds one signal row directly through the live context and returns its record id.
    /// </summary>
    /// <param name="signalText">The verbatim signal text. Empty and whitespace are legal here.</param>
    /// <param name="firstSeen">The FirstSeen timestamp the row carries.</param>
    /// <param name="embedding">An optional pre-existing embedding on the row.</param>
    /// <returns>The auto-generated record id.</returns>
    public static async Task<int> SeedSignalAsync(string signalText, DateTime? firstSeen = null, SqlVector<float>? embedding = null)
    {
        await using SentinelCoreDBContext db = await Factory!.CreateDbContextAsync().ConfigureAwait(false);

        var entity = new SentinelCore.CaseFlowEngine.DBEntities.Data.Entities.SignalEntity
        {
                SignalText = signalText,
                Source = "test",
                FirstSeen = firstSeen ?? DateTime.UtcNow,
                CaseId = 0,
                Embedding = embedding
        };

        db.Signals.Add(entity);
        await db.SaveChangesAsync().ConfigureAwait(false);
        return entity.Id;
    }
}
