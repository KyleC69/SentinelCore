// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         App.xaml.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;

using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.CaseFlowEngine.Persistence.Schema;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Mcp;
using SentinelCore.Orchestrations.Application;
using SentinelCore.Orchestrations.Infrastructure;
using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;
using SentinelCore.Orchestrations.Infrastructure.Diagnostics;
using SentinelCore.Orchestrations.Mcp;
using SentinelCore.RemoteKb.Infrastructure.DependencyInjection;
using SentinelCore.RemoteKb.Persistence.Schema;
using SentinelCore.UI.Models;
using SentinelCore.UI.Services;
using SentinelCore.UI.Views;




#pragma warning disable MAAI001




namespace SentinelCore.UI;





/// <summary>
///     Composition root for the SentinelCore.UI application.
///     Wires the <see cref="IHost" /> container, registers all services,
///     and manages application lifecycle including graceful shutdown.
/// </summary>
public sealed partial class App
{
    private IHost? _host;

    /// <summary>
    ///     In-application console-output window that receives forwarded
    ///     Console.Out / Console.Error writes on the WinExe build.
    /// </summary>
    private OutputWindow? _outputWindow;

    /// <summary>
    ///     Writer installed over Console.Out / Console.Error so that first-touch
    ///     console initialization binds to the Output window instead of the raw
    ///     process stdout handle.
    /// </summary>
    private OutputConsoleWriter? _outputConsoleWriter;

    /// <summary>
    ///     Tracks whether the <see cref="IHost" /> has been started.
    /// </summary>
    private bool _hostStarted;

    /// <summary>
    ///     Runtime SentinelCore settings used by host-level logging and tracing configuration.
    /// </summary>
    private SentinelCoreSettings _sentinelSettings = new();

    /// <summary>
    ///     Shared cancellation token source that is cancelled when the application
    ///     begins shutting down (normal exit, unhandled exception, or OS session ending).
    ///     Services can observe <see cref="ShutdownToken" /> to cooperatively cancel work.
    /// </summary>
    private CancellationTokenSource _shutdownCts = new();

    /// <summary>
    ///     Guards <see cref="_shutdownCts" /> against double disposal when both the
    ///     unhandled-exception path and <see cref="OnExit" /> run.
    /// </summary>
    private bool _shutdownDisposed;

    /// <summary>
    ///     The process-wide tracer provider that exports SentinelCore spans to the console.
    ///     Created during startup and disposed during shutdown.
    /// </summary>
    private TracerProvider? _tracerProvider;

    public IServiceProvider Services
    {
        get => _host?.Services ?? throw new InvalidOperationException("The application host is not available.");
    }

    /// <summary>
    ///     A <see cref="CancellationToken" /> that is cancelled when the application is shutting down.
    ///     Thread this through long-running async operations (chat, orchestration, workflows)
    ///     so they can be cancelled gracefully on all exit paths.
    /// </summary>
    public CancellationToken ShutdownToken
    {
        get => _shutdownCts.Token;
    }








    private void ConfigureServices(HostBuilderContext context, IServiceCollection services)
    {
        // SentinelCore orchestration, events, and case-flow.
        // The Model Configuration page starts with Ollama cloud defaults, which
        // are overridden by profiles from the persisted document.
        SentinelCoreSettings sentinelSettings = new()
        {
                SqlConnectionString = Environment.GetEnvironmentVariable("SENTINEL_CORE") ?? string.Empty,
                TraceEnabled = false,
                ChatClientLoggingEnabled = false,
                OpenTelemetryTracingEnabled = false,
                OpenTelemetryLoggingEnabled = true,
                TraceLogLevel = LogLevel.Trace,
                OrchestrationType = OrchestrationType.TheCore
        };

        // Seed every tier so the first orchestration can start with the default
        // profiles; saved profiles override the corresponding defaults.
        foreach (ModelTier tier in Enum.GetValues<ModelTier>())
        {
            sentinelSettings.TierModels[tier] = new(endpoint: "http://127.0.0.1:11434", modelId: "gpt-oss:120b-cloud", temperature: 0.1f, provider: ModelProfile.ModelProvider.Ollama, alias: tier.ToString());
        }

        FileModelConfigStore seedStore = new(NullLogger<FileModelConfigStore>.Instance);
        ModelConfigDocument? document = seedStore.Load();

        if (document is not null)
        {
            foreach (KeyValuePair<ModelTier, ModelProfile> entry in document.TierModels)
            {
                sentinelSettings.TierModels[entry.Key] = entry.Value;
            }
        }

        _sentinelSettings = sentinelSettings;

        // AddSentinelCore registers the platform *and* the Case Flow Engine, because the CFE is
        // required — it owns case lifecycle state and every SQL-backed store. The connection string
        // travels on the settings object so the host does not reference EF context types.
        services.AddSentinelCore(sentinelSettings);

        // The remote knowledge base is a second, independent database. It is registered here so the
        // host owns both persistence seams and can bring both schemas up before any work starts.
        services.AddRemoteKb(Environment.GetEnvironmentVariable("REMOTEKB") ?? throw new InvalidOperationException("The REMOTEKB connection string is required: the remote knowledge base is registered at startup."));

        // UI layer — services, ViewModels, Views, and navigation
        services.AddSentinelCoreUi();


        // Application shutdown token — injected into ViewModels so in-flight work
        // can be cancelled cooperatively when the app exits. CancellationToken is a
        // struct, so the non-generic registration overload is required.
        services.AddSingleton(typeof(CancellationToken), _ => ShutdownToken);

        // Configuration
        services.Configure<AppConfig>(context.Configuration.GetSection(nameof(AppConfig)));

    }








    /// <summary>
    ///     Creates a <see cref="TracerProvider" /> for the application, enabling OpenTelemetry tracing.
    /// </summary>
    /// <returns>
    ///     A configured <see cref="TracerProvider" /> instance that exports telemetry data.
    /// </returns>
    /// <remarks>
    ///     This method sets up tracing for the application by subscribing to the
    ///     <see cref="SentinelCoreDiagnostics.ActivitySourceName" /> root source, the
    ///     <see cref="SentinelCoreDiagnostics.ExecutorsActivitySourceName" /> executor source, and
    ///     <see cref="OpenTelemetryAgent.DefaultSourceName" />. These subscriptions ensure that spans generated by the
    ///     agent,
    ///     workflows, and other components are captured and exported. The tracer provider also includes a console exporter for
    ///     telemetry visualization.
    /// </remarks>
#pragma warning disable MAAI001 // OpenTelemetryAgent.DefaultSourceName is experimental but is the only public accessor for the name.
    private static TracerProvider CreateTracerProvider()
    {
        return Sdk.CreateTracerProviderBuilder().SetResourceBuilder(SentinelCoreDiagnostics.CreateResourceBuilder()).AddSource(SentinelCoreDiagnostics.ActivitySourceName).AddSource(SentinelCoreDiagnostics.ExecutorsActivitySourceName).AddSource(OpenTelemetryAgent.DefaultSourceName).AddConsoleExporter().AddInstrumentation(Sdk.CreateMeterProviderBuilder()).Build();
    }
#pragma warning restore MAAI001








    /// <summary>
    ///     Resolves a service from the DI container.
    /// </summary>
    public T? GetService<T>() where T : class
    {
        return _host?.Services.GetService(typeof(T)) as T;
    }








    /// <summary>
    ///     Loads persisted MCP server definitions and starts each server connection.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task InitializeMcpServersAsync(CancellationToken cancellationToken)
    {
        try
        {
            IMcpServerRegistry registry = _host!.Services.GetRequiredService<IMcpServerRegistry>();
            ILogger<App> logger = _host.Services.GetRequiredService<ILogger<App>>();

            if (registry is McpServerRegistry serverRegistry)
            {
                logger.LogInformation("Loading persisted MCP server definitions.");
                await serverRegistry.LoadPersistedAsync(cancellationToken).ConfigureAwait(false);

                // Start all loaded MCP servers.
                IReadOnlyList<McpServerInfo> serverInfos = await serverRegistry.ListAsync(cancellationToken);
                foreach (McpServerInfo info in serverInfos)
                    try
                    {
                        logger.LogInformation("Starting MCP server {ServerId}.", info.Definition.Id);
                        await serverRegistry.StartAsync(info.Definition.Id, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Failed to start MCP server {ServerId}.", info.Definition.Id);
                    }
            }
            else
            {
                logger.LogWarning("MCP registry initializer expected {ExpectedType} but received {ActualType}.", typeof(McpServerRegistry).Name, registry.GetType().Name);
            }
        }
        catch (Exception ex)
        {
            ILogger<App> logger = _host!.Services.GetRequiredService<ILogger<App>>();
            logger.LogError(ex, "Failed to initialize MCP servers.");
        }
    }








    /// <summary>
    ///     Cancels the shared <see cref="ShutdownToken" />, stops the <see cref="IHost" />,
    ///     and disposes resources. Safe to call from any exit path and idempotent.
    /// </summary>
    private async Task InitiateShutdownAsync()
    {
        if (!_shutdownCts.IsCancellationRequested)
        {
            await _shutdownCts.CancelAsync();
        }

        if (_host is not null)
        {
            try
            {
                // The shutdown token is already cancelled; stopping the host with it
                // would abort graceful hosted-service shutdown. Use a fresh timeout
                // token so IHostedService.StopAsync implementations get a chance to run.
                using CancellationTokenSource stopCts = new(TimeSpan.FromSeconds(10));
                await _host.StopAsync(stopCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error stopping host: {ex}");
            }

            _host.Dispose();
            _host = null;
        }

        // Released after the host so spans produced while it stopped are still exported.
        _tracerProvider?.Dispose();
        _tracerProvider = null;

        if (!_shutdownDisposed)
        {
            _shutdownDisposed = true;
            _shutdownCts.Dispose();
        }
    }








    /// <summary>
    ///     Writes startup exception details to the startup error log.
    /// </summary>
    /// <param name="ex">The exception to log.</param>
    private static void LogStartupException(Exception ex)
    {
        string logPath = Path.Combine(AppContext.BaseDirectory, "SentinelCoreHost-startup-errors.log");
        string message = $"[{DateTime.Now:O}] {ex}\n";
        File.AppendAllText(logPath, message);
    }








    [LoggerMessage(LogLevel.Error, "Unhandled UI exception.")]
    static partial void LogUnhandledUiException(ILogger<App> logger, Exception exception);








    /// <summary>
    ///     Handles the current application domain's unhandled exception.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">Provides data for the unhandled exception.</param>
    private static void OnCurrentDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            LogStartupException(ex);
        }
    }








    /// <summary>
    ///     Handles an unhandled exception raised on the UI dispatcher.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The event data for the unhandled dispatcher exception.</param>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ILogger<App>? logger = _host?.Services.GetService<ILogger<App>>();
        if (logger != null)
        {
            LogUnhandledUiException(logger, e.Exception!);
        }

        LogStartupException(e.Exception!);
        MessageBox.Show($"Unhandled dispatcher exception:\n\n{e.Exception}", "SentinelCore Error", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }








    private async void OnExit(object? sender, ExitEventArgs? e)
    {
        await InitiateShutdownAsync();
    }








    /// <summary>
    ///     Initializes application-wide exception handling and starts the application during startup.
    /// </summary>
    /// <param name="sender">The source of the startup event.</param>
    /// <param name="e">The startup event data.</param>
    private async void OnStartup(object? sender, StartupEventArgs e)
    {

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnCurrentDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {



#pragma warning disable MAAI001
            await StartApplicationAsync(e);
#pragma warning restore MAAI001

            ILogger<App>? logger = Services.GetService<ILogger<App>>();
            logger?.LogInformation("SentinelCore Host application started successfully.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[FATAL] Startup failed: {ex}");

            // Ensure the shutdown token is cancelled so in-flight work stops.
            if (!_shutdownCts.IsCancellationRequested)
            {
                await _shutdownCts.CancelAsync();
            }

            MessageBox.Show($"A critical error occurred during startup: {ex.Message} See the debug output for details.", "SentinelCore — Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);

            this.Shutdown(1);
        }





    }








    /// <summary>
    ///     Logs an unobserved task exception and marks it as observed.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The event data that contains the unobserved exception.</param>
    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogStartupException(e.Exception);
        e.SetObserved();
    }








    /// <summary>
    ///     Initializes the application host and validates required startup configuration.
    /// </summary>
    /// <remarks>
    ///     The host is created with default configuration, the application base path is set, services
    ///     and logging are configured, and the host is started once.
    /// </remarks>
    /// <param name="e">The startup event arguments used to initialize the host.</param>
    /// <returns>A task that represents the asynchronous startup operation.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the required SENTINEL_CORE or REMOTEKB environment variables
    ///     are missing.
    /// </exception>
    [Experimental("MAAI001")]
    private async Task StartApplicationAsync(StartupEventArgs e)
    {
        // Startup breadcrumb — visible in the VS Output window.
        Debug.WriteLine("Starting host…");

        // Defuse the console-subsystem startup hang (OutputType Exe): first-touch
        // Console.Out initialization probes the raw process stdout handle, which
        // blocks forever when the host pipe (e.g. a stale Visual Studio debug
        // console) has no active reader. Installing the Output-window writer here
        // binds console initialization to managed code before any logger or tracer
        // exporter can touch the native handle.
        _outputWindow = new OutputWindow();
        _outputConsoleWriter = new OutputConsoleWriter(_outputWindow);
        Console.SetOut(_outputConsoleWriter);
        Console.SetError(_outputConsoleWriter);

        // Fail fast with a clear message when required configuration is missing;
        // otherwise EF Core surfaces a cryptic activation error much later.
        string? caseFlowConnection = Environment.GetEnvironmentVariable("SENTINEL_CORE");
        string? remoteKbConnection = Environment.GetEnvironmentVariable("REMOTEKB");

        if (string.IsNullOrWhiteSpace(caseFlowConnection) || string.IsNullOrWhiteSpace(remoteKbConnection))
        {
            throw new InvalidOperationException("Required environment variables are missing. Set SENTINEL_CORE (case flow database connection string) " + "and REMOTEKB (remote knowledge base connection string) before starting SentinelCore.");
        }





        string jPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SentinelCore", $"SentinelCore_json{DateTime.Now:yyyyMMdd}.log");

        string? appLocation = Path.GetDirectoryName(Assembly.GetEntryAssembly()?.Location);

        // Spans emitted by the agent pipeline flow through this provider to the console.
        if (_sentinelSettings.OpenTelemetryTracingEnabled)
        {
            _tracerProvider = CreateTracerProvider();
        }

        _host = Host.CreateDefaultBuilder(e.Args)
                .ConfigureAppConfiguration(c => { c.SetBasePath(appLocation ?? string.Empty); })
                .ConfigureServices(ConfigureServices)
                .ConfigureLogging(logging =>
                {
                    logging.ClearProviders();
                    // WinExe has no attached console — Debug output surfaces in the VS Output window.
                    logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
                    logging.AddFilter("Microsoft.Hosting", LogLevel.Warning);
                    logging.AddFilter("ModelContextProtocol.Client", LogLevel.Warning);
                    // Custom JSON logger provider is registered via DI in AddSentinelCore()
                    // and will be automatically resolved by the logging infrastructure.
                    // -- Custom Logging --
                    // Register CustomMAFFormatter and JsonLoggerProvider for structured logging
                    logging.AddFileLogger();


                    if (_sentinelSettings.OpenTelemetryLoggingEnabled)
                    {
                        logging.AddOpenTelemetry(builder =>
                        {
                            // Without this the log exporter reports the default resource, so every log record
                            // is stamped 'unknown_service:<process name>' while spans report ServiceName.
                            builder.SetResourceBuilder(SentinelCoreDiagnostics.CreateResourceBuilder());
                            builder.AddConsoleExporter();
                            builder.IncludeFormattedMessage = true;
                        });
                    }

                    // Add the JsonLoggerProvider here explicitly
                    CustomMAFFormatter formatter = new();
                    JsonLoggerOptions loggerOptions = new() { MinimumLevel = LogLevel.Trace, Indented = true, Output = JsonLoggerOutput.Console };
                    //       logging.AddProvider(new JsonLoggerProvider(loggerOptions, formatter));

                    // Forward log entries to the in-application Output window instead of the
                    // console subsystem; the writer is already installed over Console.Out.
                    logging.AddProvider(new OutputWindowLoggerProvider(_outputConsoleWriter
                        ?? throw new InvalidOperationException("Console output writer must be installed before the host is built.")));

                    // Restore the Visual Studio Output-window sink for development logging.
                    logging.AddDebug();

                    logging.SetMinimumLevel(LogLevel.Trace);
                })
                .Build();


        await EnsureDatabaseSchemasAsync(ShutdownToken);

        await StartHostOnceAsync(ShutdownToken);


        AISystemsInitialization aiStartlup = Services.GetRequiredService<AISystemsInitialization>();
        await aiStartlup.ExecuteAsync(ShutdownToken);
    }





    /// <summary>
    ///     Brings both databases to the shape the EF model expects before any store runs a query.
    /// </summary>
    /// <remarks>
    ///     The schema is owned by embedded SQL scripts rather than migrations. Running them here — before
    ///     the host starts its services — means a database that is missing or has drifted is repaired in
    ///     place, and a shape that cannot be repaired fails startup instead of the first write.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that represents the asynchronous initialization.</returns>
    private async Task EnsureDatabaseSchemasAsync(CancellationToken cancellationToken)
    {
        ICaseFlowSchemaInitializer caseFlowSchema = Services.GetRequiredService<ICaseFlowSchemaInitializer>();
        await caseFlowSchema.EnsureSchemaAsync(cancellationToken);

        IRemoteKbSchemaInitializer remoteKbSchema = Services.GetRequiredService<IRemoteKbSchemaInitializer>();
        await remoteKbSchema.EnsureSchemaAsync(cancellationToken);
    }








    /// <summary>
    ///     Starts the <see cref="IHost" /> exactly once to ensure the application host is initialized and running.
    /// </summary>
    /// <param name="cancellationToken">
    ///     A <see cref="CancellationToken" /> that can be used to cancel the asynchronous operation.
    /// </param>
    /// <remarks>
    ///     This method ensures that the host is started only once, even if called multiple times.
    ///     If the host has already been started, the method returns immediately.
    ///     If the host fails to start, the <see cref="InvalidOperationException" /> is thrown.
    ///     Once the host is started, the application's main window is displayed.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown if the <see cref="IHost" /> instance is null or if the host fails to start.
    /// </exception>
    /// <returns>
    ///     A <see cref="Task" /> representing the asynchronous operation.
    /// </returns>
    private async Task StartHostOnceAsync(CancellationToken cancellationToken = default)
    {
        if (_hostStarted)
        {
            return;
        }

        Throw.IfNull(_host);

        _hostStarted = true;
        try
        {
            await _host.StartAsync(cancellationToken);
        }
        catch
        {
            _hostStarted = false;
            throw;
        }

        // Initialize MCP servers after host is started
        await InitializeMcpServersAsync(cancellationToken);

        // Show the main window after the host is running
        if (Current is null)
        {
            return;
        }

        MainWindow = new MainWindow(_host.Services.GetRequiredService<INavigationService>());

        // WPF queries the session connect state (wtsapi32!WTSQuerySessionInformation) for every top-level window.
        // With TermService disabled that RPC call fails and the debugger reports a first-chance 0x000006BA
        // (RPC server unavailable). WPF swallows it and treats the session as active, so it is benign.
        MainWindow.Show();

        // Surface forwarded console output for development diagnostics; the
        // window is non-modal and closing it does not shut the application down.
        _outputWindow?.Show();
    }
}
