// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         McpServerRegistry.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

using ModelContextProtocol.Client;

using SentinelCore.Contracts.Mcp;




namespace SentinelCore.Orchestrations.Mcp;





/// <summary>
///     In-memory registry of MCP servers with persistence backed by an
///     <see cref="IMcpServerRegistryStore" />.
/// </summary>
public sealed class McpServerRegistry : IMcpServerRegistry, IDisposable, IAsyncDisposable
{
    private readonly List<AITool> _aiToolCache = new();

    private readonly IMcpConnectionFactory _connectionFactory;
    private bool _disposed;
    private readonly ConcurrentDictionary<string, McpServerEntry> _entries = new();
    private readonly ILogger<McpServerRegistry> _logger;

    /// <summary>
    ///     Tracks whether the MCP tool manifest was already logged this process; manifest logging happens once.
    /// </summary>
    private bool _manifestLogged;

    private readonly IMcpServerRegistryStore _store;
    private readonly SemaphoreSlim _toolCacheLock = new(1, 1);

    /// <summary>
    ///     Maximum time allowed for listing tools on a single connected server.
    /// </summary>
    private static readonly TimeSpan ListToolsTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Maximum time allowed for starting a server and listing its tools.
    /// </summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);








    /// <summary>
    ///     Initializes a new instance of the <see cref="McpServerRegistry" /> class.
    /// </summary>
    /// <param name="store">The persistence store for server definitions.</param>
    /// <param name="connectionFactory">The factory used to establish MCP connections.</param>
    /// <param name="logger">The logger for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">Thrown when any parameter is null.</exception>
    public McpServerRegistry(IMcpServerRegistryStore store, IMcpConnectionFactory connectionFactory, ILogger<McpServerRegistry> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }








    /// <summary>
    ///     Disposes the registry synchronously: runs the shared dispose path and suppresses finalization.
    /// </summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }








    /// <summary>
    ///     Disposes the registry asynchronously: disposes each connected server's client, clears the
    ///     entries and the tool cache, then runs the shared dispose path.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore().ConfigureAwait(false);
        Dispose(disposing: false);
        GC.SuppressFinalize(this);
    }








    /// <summary>
    ///     Lists the tools of every connected server, wrapping each tool in a per-tool timeout. A server
    ///     whose listing fails or exceeds the listing timeout is logged and skipped, so the returned
    ///     catalog carries the tools of the servers that did respond.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token to cancel the operation.</param>
    /// <returns>A read-only list of the connected servers' wrapped tools.</returns>
    public async Task<IReadOnlyList<AITool>> GetAllToolsAsync(CancellationToken cancellationToken = default)
    {
        var tools = new List<AITool>();

        foreach (McpServerEntry entry in _entries.Values)
        {
            if (entry.Status != McpServerStatus.Connected || entry.Client is null)
            {
                continue;
            }

            try
            {
                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(ListToolsTimeout);
                IList<McpClientTool> serverTools = await entry.Client.ListToolsAsync(cancellationToken: timeoutCts.Token).ConfigureAwait(false);
                tools.AddRange(serverTools.Select(static t => new McpToolTimeoutFunction(t)));
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError("Timed out after {Timeout} listing tools from MCP server {ServerId}.", ListToolsTimeout, entry.Definition.Id);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to list tools from MCP server {ServerId}.", entry.Definition.Id);
            }
        }

        return tools.AsReadOnly();
    }








    /// <summary>
    ///     Looks up one registered server by id in the in-memory registry, without contacting the server.
    /// </summary>
    /// <param name="id">The server definition identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The server's current info, or <c>null</c> when no server with that id is registered.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="id" /> is null or whitespace.</exception>
    public Task<McpServerInfo?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (_entries.TryGetValue(id, out McpServerEntry? entry))
        {
            return Task.FromResult<McpServerInfo?>(entry.ToInfo());
        }

        return Task.FromResult<McpServerInfo?>(null);
    }








    /// <summary>
    ///     Builds the synchronous point-in-time snapshot of every registered server's definition and
    ///     connection state, without contacting the servers.
    /// </summary>
    /// <returns>A read-only snapshot of the current server states.</returns>
    public IReadOnlyList<McpServerInfo> GetServersSnapshot()
    {
        return [.. _entries.Values.Select(e => e.ToInfo())];
    }








    /// <summary>
    ///     Returns the current wrapped-tool cache under the cache lock: the low-latency read the agent
    ///     factory consumes at construction, populated on every connect, stop, and refresh.
    /// </summary>
    /// <returns>A read-only snapshot of the current tool cache.</returns>
    public IReadOnlyList<AITool> GetToolsFromCache()
    {
        lock (_aiToolCache)
        {
            return _aiToolCache.AsReadOnly();
        }
    }








    /// <summary>
    ///     Lists every registered server, connected or not, as the point-in-time snapshot the interface
    ///     documents: the list is not updated after the call.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A read-only snapshot of the registered servers.</returns>
    public Task<IReadOnlyList<McpServerInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        List<McpServerInfo> infos = _entries.Values.Select(e => e.ToInfo()).ToList();
        return Task.FromResult<IReadOnlyList<McpServerInfo>>(infos);
    }








    /// <summary>
    ///     Loads persisted definitions into the in-memory registry without starting connections: each
    ///     definition is validated as it is entered, the load raises <c>ServersChanged</c>, and a failure
    ///     is logged and rethrown rather than silently producing a partial registry.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that represents the asynchronous load operation.</returns>
    public async Task LoadPersistedAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        try
        {
            IReadOnlyList<McpServerDefinition> definitions = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);

            foreach (McpServerDefinition definition in definitions)
            {
                ValidateDefinition(definition);
                _entries[definition.Id] = new(definition);
            }

            _logger.LogInformation("Loaded {Count} persisted MCP server definition(s).", definitions.Count);
            _logger.LogDebug("Loaded {Count} persisted MCP server definition(s) into server entry cache.", _entries.Count);

            OnServersChanged();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load persisted MCP server definitions.");
            throw;
        }
    }








    /// <summary>
    ///     Validates and registers a definition, persists it to the store, and raises <c>ServersChanged</c>.
    ///     A failed persistence removes the entry again so the registry and the store stay in agreement;
    ///     an id that is already registered fails.
    /// </summary>
    /// <param name="definition">The server definition to register.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="InvalidOperationException">Thrown when the id is already registered.</exception>
    public async Task RegisterAsync(McpServerDefinition definition, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        ArgumentNullException.ThrowIfNull(definition);
        ValidateDefinition(definition);

        if (_entries.ContainsKey(definition.Id))
        {
            throw new InvalidOperationException($"MCP server with ID '{definition.Id}' is already registered.");
        }

        _entries[definition.Id] = new(definition);

        try
        {
            await PersistAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Registered MCP server {ServerId} ({DisplayName}).", definition.Id, definition.DisplayName);
            OnServersChanged();
        }
        catch (OperationCanceledException)
        {
            _entries.TryRemove(definition.Id, out _);
            throw;
        }
        catch (Exception ex)
        {
            _entries.TryRemove(definition.Id, out _);
            _logger.LogError(ex, "Failed to persist MCP server {ServerId} after registration.", definition.Id);
            throw;
        }
    }








    /// <summary>
    ///     Removes the definition by id: stops its connection if it had one, persists the removal, and
    ///     raises <c>ServersChanged</c>. An unknown id logs and returns without changing anything.
    /// </summary>
    /// <param name="id">The server definition identifier to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (_entries.TryRemove(id, out McpServerEntry? entry))
        {
            try
            {
                await StopAsync(id, cancellationToken).ConfigureAwait(false);
                await PersistAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Removed MCP server {ServerId}.", id);
                OnServersChanged();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to remove MCP server {ServerId}.", id);
                throw;
            }
        }
    }








    /// <summary>
    ///     Occurs when the list of registered servers has changed (servers loaded, added, or removed).
    /// </summary>
    public event Action? ServersChanged;








    /// <summary>
    ///     Connects the server within the start budget, lists its tools, marks it Connected, and refreshes
    ///     the wrapped-tool cache (raising <c>ToolCacheChanged</c>). A start that times out or fails marks
    ///     the entry in Error with the reason and rethrows; caller cancellation is not a timeout. A server
    ///     already in a connected or starting state skips the start.
    /// </summary>
    /// <param name="id">The server definition identifier to start.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="InvalidOperationException">Thrown when the id is not registered.</exception>
    /// <exception cref="TimeoutException">Thrown when the connection exceeds the start budget.</exception>
    public async Task StartAsync(string id, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (!_entries.TryGetValue(id, out McpServerEntry? entry))
        {
            throw new InvalidOperationException($"MCP server '{id}' is not registered.");
        }

        if (entry.Status is not (McpServerStatus.Stopped or McpServerStatus.Error))
        {
            _logger.LogDebug("MCP server {ServerId} is already in status {Status}, skipping start.", id, entry.Status);
            return;
        }

        entry.Status = McpServerStatus.Starting;
        entry.LastError = null;

        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(StartTimeout);

            McpClient client = await _connectionFactory.ConnectAsync(entry.Definition, timeoutCts.Token).ConfigureAwait(false);

            IList<McpClientTool> tools;
            try
            {
                tools = await client.ListToolsAsync(cancellationToken: timeoutCts.Token).ConfigureAwait(false);
            }
            catch
            {
                await client.DisposeAsync().ConfigureAwait(false);
                throw;
            }

            entry.Client = client;
            entry.ToolNames = tools.Select(t => t.Name).ToList().AsReadOnly();
            entry.Status = McpServerStatus.Connected;

            await RefreshToolCacheAsync(cancellationToken).ConfigureAwait(false);

            _logger.LogInformation("MCP server {ServerId} ({DisplayName}) connected with {ToolCount} tool(s) from {CommandOrEndpoint} {Arguments} (working directory {WorkingDirectory}).", id, entry.Definition.DisplayName, entry.ToolNames.Count, entry.Definition.CommandOrEndpoint, entry.Definition.Arguments is { Count: > 0 } ? string.Join(" ", entry.Definition.Arguments) : "(none)", string.IsNullOrWhiteSpace(entry.Definition.WorkingDirectory) ? "(none)" : entry.Definition.WorkingDirectory);

            await LogManifestToolOnceAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            entry.Status = McpServerStatus.Error;
            entry.LastError = $"Timed out after {StartTimeout}.";
            _logger.LogError("MCP server {ServerId} timed out during start after {Timeout}.", id, StartTimeout);
            throw new TimeoutException($"MCP server '{id}' did not start within {StartTimeout}.");
        }
        catch (OperationCanceledException)
        {
            entry.Status = McpServerStatus.Stopped;
            entry.LastError = "Operation cancelled";
            throw;
        }
        catch (Exception ex)
        {
            entry.Status = McpServerStatus.Error;
            entry.LastError = ex.Message;
            _logger.LogError(ex, "Failed to start MCP server {ServerId}.", id);
            throw;
        }
    }








    /// <summary>
    ///     Disposes the server's client, marks it Stopped, clears its tool names, and refreshes the tool
    ///     cache. An unknown id logs and returns; disposal errors are logged, not propagated.
    /// </summary>
    /// <param name="id">Server identifier.</param>
    /// <param name="cancellationToken">Cancellation token to observe while stopping the server.</param>
    public async Task StopAsync(string id, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (!_entries.TryGetValue(id, out McpServerEntry? entry))
        {
            _logger.LogDebug("MCP server {ServerId} not found for stop operation.", id);
            return;
        }

        McpClient? client = entry.Client;
        entry.Client = null;

        if (client is not null)
        {
            try
            {
                await client.DisposeAsync().ConfigureAwait(false);
                _logger.LogDebug("Disposed MCP client for server {ServerId}.", id);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error disposing MCP client for server {ServerId}.", id);
            }
        }

        entry.Status = McpServerStatus.Stopped;
        entry.ToolNames = Array.Empty<string>();
        entry.LastError = null;

        await RefreshToolCacheAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Stopped MCP server {ServerId}.", id);
    }








    /// <summary>
    ///     Occurs when the tool cache has been updated.
    /// </summary>
    public event Action? ToolCacheChanged;



    /// <summary>
    ///     Gets the number of wrapped tools currently in the cache, read under the cache lock.
    /// </summary>
    public int ToolCount
    {
        get
        {
            lock (_aiToolCache)
            {
                return _aiToolCache.Count;
            }
        }
    }








    private void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            _toolCacheLock.Dispose();
        }

        _disposed = true;
    }








    private async ValueTask DisposeAsyncCore()
    {
        CancellationToken cancellationToken = CancellationToken.None;

        foreach (McpServerEntry entry in _entries.Values)
            if (entry.Client is not null)
            {
                try
                {
                    await entry.Client.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error disposing MCP client for server {ServerId} during registry disposal.", entry.Definition.Id);
                }
            }

        _entries.Clear();
        _aiToolCache.Clear();
    }








    /// <summary>
    ///     Invokes the MCP tool manifest tool once per process, after the first successful server start, so the
    ///     tool manifest is available in the logs for troubleshooting.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the invocation.</param>
    /// <remarks>
    ///     The flag is set before the attempt so exactly one attempt is made per process, regardless of outcome.
    ///     Cancellation during the invocation is logged rather than propagated: the server start already succeeded,
    ///     and a cancelled diagnostic must not fail the start.
    /// </remarks>
    private async Task LogManifestToolOnceAsync(CancellationToken cancellationToken)
    {
        if (_manifestLogged)
        {
            return;
        }

        _manifestLogged = true;

        AIFunction? manifestTool = _aiToolCache.Select(static tool => tool as AIFunction).FirstOrDefault(tool => tool is not null && tool.Name.Contains("manifest", StringComparison.OrdinalIgnoreCase));

        if (manifestTool is null)
        {
            _logger.LogWarning("No MCP tool whose name contains 'manifest' is available; the tool manifest could not be logged.");

            return;
        }

        try
        {
            object? result = await manifestTool.InvokeAsync(new AIFunctionArguments(), cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("MCP tool manifest: {Manifest}", result?.ToString() ?? "(empty)");
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("The MCP tool manifest invocation was cancelled before it completed; the tool manifest is not available in the logs.");
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Invoking the MCP tool manifest '{ToolName}' failed; the tool manifest is not available in the logs.", manifestTool.Name);
        }
    }








    private void OnServersChanged()
    {
        ServersChanged?.Invoke();
    }








    private void OnToolCacheChanged()
    {
        ToolCacheChanged?.Invoke();
    }








    /// <summary>
    ///     Persists the registered MCP server definitions.
    /// </summary>
    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        List<McpServerDefinition> definitions = _entries.Values.Select(e => e.Definition).ToList();
        await _store.SaveAsync(definitions, cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Refreshes the tool cache from all connected servers.
    /// </summary>
    private async Task RefreshToolCacheAsync(CancellationToken cancellationToken = default)
    {
        await _toolCacheLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _aiToolCache.Clear();
            IReadOnlyList<AITool> tools = await GetAllToolsAsync(cancellationToken).ConfigureAwait(false);
            _aiToolCache.AddRange(tools);
            OnToolCacheChanged();
        }
        finally
        {
            _toolCacheLock.Release();
        }
    }








    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(McpServerRegistry));
        }
    }








    /// <summary>
    ///     Validates an MCP server definition for required fields.
    /// </summary>
    private static void ValidateDefinition(McpServerDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.DisplayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.CommandOrEndpoint);

        if (definition.TransportType == McpServerTransportType.Http)
        {
            if (!Uri.TryCreate(definition.CommandOrEndpoint, UriKind.Absolute, out _))
            {
                throw new ArgumentException($"Invalid HTTP endpoint URI: '{definition.CommandOrEndpoint}'", nameof(definition.CommandOrEndpoint));
            }
        }
    }








    /// <summary>
    ///     Tracks the definition and runtime state of an MCP server, including its client, status, available tools, and
    ///     most recent error.
    /// </summary>
    private sealed class McpServerEntry
    {
        private McpClient? _client;








        public McpServerEntry(McpServerDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Status = McpServerStatus.Stopped;
            ToolNames = Array.Empty<string>();
        }








        public McpClient? Client
        {
            get => _client;
            set => _client = value;
        }

        public McpServerDefinition Definition { get; }
        public string? LastError { get; set; }
        public McpServerStatus Status { get; set; }
        public IReadOnlyList<string> ToolNames { get; set; }








        public McpServerInfo ToInfo()
        {
            return new(Definition, Status, ToolNames, LastError);
        }
    }
}
