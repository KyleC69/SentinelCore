// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SentinelCoreCompositionTests.cs
// Author: Kyle L. Crowder
// Build Num:  121512



using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.CaseFlowEngine.Persistence.Schema;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;




namespace SentinelCore.Tests;





/// <summary>
///     Verifies that <see cref="SentinelCoreServiceExtensions.AddSentinelCore" /> registers the
///     required persistence seams by itself.
/// </summary>
/// <remarks>
///     The host resolves the schema initializers before the host starts, so a case-flow seam left to
///     the host to register fails startup with "No service for type ..." rather than at the first
///     query. These tests move that failure to the test run.
///     The Case Flow Engine connection string is process-wide environment material, so the tests
///     restore the previous value and opt out of parallel execution.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class SentinelCoreCompositionTests
{
    private const string CaseFlowConnectionStringVariable = "SENTINEL_CORE";




    /// <summary>
    ///     Every Case Flow Engine service the host resolves must be registered by AddSentinelCore.
    /// </summary>
    [TestMethod]
    public void AddSentinelCoreRegistersCaseFlowEngineSeam()
    {
        const string ConnectionString = "Server=(localdb)\\MSSQLLocalDB;Database=SentinelCoreComposition;Trusted_Connection=True;TrustServerCertificate=True";

        string? previous = Environment.GetEnvironmentVariable(CaseFlowConnectionStringVariable);
        try
        {
            Environment.SetEnvironmentVariable(CaseFlowConnectionStringVariable, ConnectionString);

            ServiceCollection services = new();
            services.AddSentinelCore(new ConfigurationBuilder().Build());

            Type[] requiredServiceTypes =
            [
                typeof(ICaseFlowSchemaInitializer),
                typeof(ICaseFlowEngine),
                typeof(ICaseDataGateway),
                typeof(IEvidenceStore),
                typeof(IPatternMemoryStore),
                typeof(ISignalRepository),
                typeof(IWhitelistStore)
            ];

            foreach (Type serviceType in requiredServiceTypes)
            {
                Assert.IsTrue(services.Any(descriptor => descriptor.ServiceType == serviceType), $"AddSentinelCore did not register {serviceType.FullName}.");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(CaseFlowConnectionStringVariable, previous);
        }
    }




    /// <summary>
    ///     The Case Flow Engine is required, so a missing connection string must fail registration
    ///     instead of producing a container that cannot resolve the persistence seams.
    /// </summary>
    [TestMethod]
    public void AddSentinelCoreRequiresCaseFlowConnectionString()
    {
        string? previous = Environment.GetEnvironmentVariable(CaseFlowConnectionStringVariable);
        try
        {
            Environment.SetEnvironmentVariable(CaseFlowConnectionStringVariable, null);

            ServiceCollection services = new();

            Assert.ThrowsExactly<InvalidOperationException>(() => services.AddSentinelCore(new ConfigurationBuilder().Build()));
        }
        finally
        {
            Environment.SetEnvironmentVariable(CaseFlowConnectionStringVariable, previous);
        }
    }
}
