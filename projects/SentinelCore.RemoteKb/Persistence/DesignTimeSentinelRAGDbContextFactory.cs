// Solution: SentinelCore
// Project:   SentinelCore.RemoteKb
// File:         DesignTimeSentinelRAGDbContextFactory.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;




namespace SentinelCore.RemoteKb.Persistence;





/// <summary>
///     Provides a design-time <see cref="SentinelRAGDBContext" /> for EF Core tools.
///     The runtime host supplies the connection string through <c>AddRemoteKb(...)</c>, but design-time
///     operations (<c>dotnet ef dbcontext info</c>, Power Tools) need a concrete connection string. This
///     factory reads it from, in priority order:
///     1. Environment variable <c>REMOTEKB</c>
///     2. User secrets (via <c>dotnet user-secrets</c>)
///     3. <c>appsettings.json</c> / <c>appsettings.Development.json</c> in the project directory
/// </summary>
/// <remarks>
///     The environment variable matches the host's required <c>REMOTEKB</c> setting, so scaffolding and
///     the running application resolve the same database without duplicate configuration.
///     The remote knowledge schema is script-owned: the numbered scripts under <c>Persistence/Schema/Scripts</c>
///     are applied by <see cref="Schema.RemoteKbSchemaInitializer" /> on startup. EF migrations are not
///     used for this context, so this factory exists only so diagnostic tooling can read the model.
/// </remarks>
public sealed class DesignTimeSentinelRAGDbContextFactory : IDesignTimeDbContextFactory<SentinelRAGDBContext>
{
    private const string ConfigKey = "SentinelCore:RemoteKbConnectionString";
    private const string EnvVar = "REMOTEKB";








    public SentinelRAGDBContext CreateDbContext(string[] args)
    {
        string connectionString = GetConnectionString();

        DbContextOptionsBuilder<SentinelRAGDBContext> optionsBuilder = new();
        optionsBuilder.UseSqlServer(connectionString);
        return new(optionsBuilder.Options);
    }








    private static IConfigurationRoot BuildConfiguration()
    {
        // Get the project directory (where the .csproj file is located)
        string projectDir = AppContext.BaseDirectory;

        // Navigate up to find the project root (where appsettings.json would be)
        // In design-time context, we're typically in bin/Debug/net10.0-windows/
        DirectoryInfo? directory = new(projectDir);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "SentinelCore.RemoteKb.csproj")))
        {
            directory = directory.Parent;
        }

        string basePath = directory?.FullName ?? projectDir;

        return new ConfigurationBuilder().SetBasePath(basePath).AddJsonFile("appsettings.json", optional: true, reloadOnChange: false).AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: false).AddUserSecrets<DesignTimeSentinelRAGDbContextFactory>(optional: true).AddEnvironmentVariables().Build();
    }








    private static string GetConnectionString()
    {
        // 1. Explicit environment variable — the same one the host requires at startup.
        string? fromEnvironment = Environment.GetEnvironmentVariable(EnvVar);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment;
        }

        // 2. Configuration (user secrets, appsettings).
        IConfigurationRoot configuration = BuildConfiguration();
        string? fromConfiguration = configuration[ConfigKey];
        if (!string.IsNullOrWhiteSpace(fromConfiguration))
        {
            return fromConfiguration;
        }

        throw new InvalidOperationException($"No RemoteKb connection string found. Set the {EnvVar} environment variable, user secret '{ConfigKey}', or appsettings value before running EF tooling.");
    }
}
