// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         EmbeddingCardHealthMonitor.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.Logging;

using SentinelCore.Orchestrations.Abstractions;





namespace SentinelCore.Orchestrations.Infrastructure.Providers;





/// <summary>
///     Single-instance recorder of the embedding card's health, shared by the model gate and the signal
///     embedder so one failure surfaces everywhere at once.
/// </summary>
/// <remarks>
///     A repeat report of the same problem is silent, so one failing card produces one loud finding, not
///     one per attempted vector. The monitor is deliberately transport-free: it owns no client and never
///     probes on a schedule — the provider pipeline's own results are the source of health.
/// </remarks>
public sealed class EmbeddingCardHealthMonitor : IEmbeddingCardHealth
{
    private readonly object _lock = new();
    private readonly ILogger<EmbeddingCardHealthMonitor> _logger;
    private bool _hasHealthySignal;
    private string _modelId = string.Empty;
    private string? _problem;





    /// <summary>
    ///     Initializes a new instance of the <see cref="EmbeddingCardHealthMonitor" /> class.
    /// </summary>
    /// <param name="logger">The logger for health changes.</param>
    public EmbeddingCardHealthMonitor(ILogger<EmbeddingCardHealthMonitor> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }





    /// <inheritdoc />
    public string ModelId
    {
        get { lock (_lock) { return _hasHealthySignal ? _modelId : string.Empty; } }
    }





    /// <inheritdoc />
    public bool IsKnownHealthy
    {
        get { lock (_lock) { return _hasHealthySignal && _problem is null; } }
    }





    /// <inheritdoc />
    public string? Problem
    {
        get { lock (_lock) { return _problem; } }
    }





    /// <inheritdoc />
    public DateTime? CheckedAtUtc
    {
        get { lock (_lock) { return _checkedAtUtc; } }
    }

    private DateTime? _checkedAtUtc;





    /// <inheritdoc />
    public event EventHandler? Changed;





    /// <inheritdoc />
    public void ReportHealthy(string modelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);

        bool changed;
        lock (_lock)
        {
            string modelIdCopy = modelId;
            changed = !_hasHealthySignal || _modelId != modelIdCopy || _problem is not null;
            _hasHealthySignal = true;
            _modelId = modelIdCopy;
            _problem = null;
            _checkedAtUtc = DateTime.UtcNow;
        }

        if (changed)
        {
            _logger.LogInformation("The embedding card is healthy: model {ModelId} produces vectors the platform accepts.", modelId);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }





    /// <inheritdoc />
    public void ReportProblem(string problem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(problem);

        bool changed;
        lock (_lock)
        {
            string problemCopy = problem;
            changed = _problem != problemCopy;
            _problem = problemCopy;
            _checkedAtUtc = DateTime.UtcNow;
        }

        // One failing card is one loud finding, not one per attempted vector.
        if (changed)
        {
            _logger.LogError("System degraded: the embedding card cannot serve vectors. {Problem}", problem);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
