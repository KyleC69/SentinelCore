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





    /// <summary>
    ///     The model id of the last vector the card accepted, or an empty string until one has passed.
    /// </summary>
    public string ModelId
    {
        get { lock (_lock) { return _hasHealthySignal ? _modelId : string.Empty; } }
    }





    /// <summary>
    ///     Whether the card can serve vectors: true only after a vector has passed and no problem is
    ///     recorded, so a never-exercised card is unknown rather than healthy.
    /// </summary>
    public bool IsKnownHealthy
    {
        get { lock (_lock) { return _hasHealthySignal && _problem is null; } }
    }





    /// <summary>The problem that currently blocks the card, or <c>null</c> when none is known.</summary>
    public string? Problem
    {
        get { lock (_lock) { return _problem; } }
    }





    /// <summary>When the card's health last changed, as a UTC timestamp.</summary>
    public DateTime? CheckedAtUtc
    {
        get { lock (_lock) { return _checkedAtUtc; } }
    }

    private DateTime? _checkedAtUtc;





    /// <summary>Raised when a report actually changes the card's state; repeats of the same state stay silent.</summary>
    public event EventHandler? Changed;





    /// <summary>
    ///     Records a vector the platform accepts: sets the model, clears the problem, timestamps the
    ///     change, and raises <see cref="Changed" /> once when the state actually changed.
    /// </summary>
    /// <param name="modelId">The identifier of the embedding model that produced the vector.</param>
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





    /// <summary>
    ///     Records why the card cannot serve vectors: a repeat of the same problem stays silent, and a
    ///     new problem raises <see cref="Changed" /> exactly once.
    /// </summary>
    /// <param name="problem">The operator-readable problem.</param>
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
