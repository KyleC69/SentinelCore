// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         InvestigationObjective.cs
// Author: Kyle L. Crowder
// Build Num:  121010



using System.ComponentModel;




namespace SentinelCore.Orchestrations.Contracts;





/// <summary>
///     DTO object to carry information through the workflow.
/// </summary>
/// <remarks>
/// </remarks>
public sealed class InvestigationObjective
{

    /// <summary>
    ///     Gets the unique identifier for the case associated with this investigation objective.
    /// </summary>
    /// <remarks>
    ///     This property represents the case identity as managed by the Case Flow Engine.
    ///     It is a required field, ensuring that every investigation objective is tied to a specific case.
    /// </remarks>
    [Description("The unique identifier for the case associated with this investigation objective. Include this value in the case report generated.")]
    public string CaseID { get; set; } = string.Empty;



    /// <summary>
    ///     Carries the final case report to connecting executors
    /// </summary>
    public string CaseReport { get; set; } = string.Empty;

    /// <summary>
    ///     Gets a value indicating whether the signal requires escalation for human intervention.
    /// </summary>
    /// <remarks>
    ///     This property must be set to <c>true</c> if the signal is ambiguous, incomplete, or if a summary
    ///     cannot be provided for any reason. It serves as an indicator that the case must be escalated to human
    ///     for further investigation.
    /// </remarks>
    [Description("If you are unable to provide a summary for any reason, this must be true. If the signal is ambiguous or incomplete, you must answer true here. This indicates that this must be escalated for human intervention")]
    public bool Escalate { get; set; } = false;

    /// <summary>
    ///     Gets the original signal that entered the system.
    /// </summary>
    [Description("The original signal that entered the system.")]
    public required string OriginalSignal { get; init; }



    /// <summary>
    ///     Gets a concise summarization of the signal and what it might indicate.
    /// </summary>
    [Description("A concise summary of the signal and what it may indicate.")]
    public required string SignalSummary { get; init; }



    /// <summary>
    ///     Gets the subsystem or source that generated the signal.
    /// </summary>
    [Description("The subsystem that generated the signal.")]
    public string Source { get; set; } = string.Empty;
}