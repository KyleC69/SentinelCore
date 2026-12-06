// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         InvestigationObjective.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.ComponentModel;




namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     The structured statement of what a case must answer, derived from its signal.
/// </summary>
/// <remarks>
///     <para>
///         A pure transport DTO: it carries no persistence attributes and no JSON serialization
///         attributes. The <see cref="DescriptionAttribute" /> metadata is the schema's documentation
///         channel for the model and is intentionally retained.
///     </para>
///     <para>
///         Authored by the classifier agent and consumed by the investigation team. Case identity and
///         timestamps are owned by the Case Flow Engine and are deliberately absent from this contract.
///         Required-field enforcement is the classification service's responsibility; a missing field is
///         a rejected classification, never a deserialization failure.
///     </para>
/// </remarks>
public sealed class InvestigationObjective
{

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
    public string Source { get; init; }





    /// <summary>
    ///     Gets the kind of source the signal originated from.
    /// </summary>
    [Description("The kind of source: event log, security alert, application log, file log, anomaly detector.")]
    public string SourceType { get; init; }





    /// <summary>
    ///     Gets the severity of the signal.
    /// </summary>
    [Description("The severity of the signal: low, medium, high, or critical.")]
    public string Severity { get; init; } = "low";




    /// <summary>
    /// Gets a value indicating whether the signal requires escalation for human intervention.
    /// </summary>
    /// <remarks>
    /// This property must be set to <c>true</c> if the signal is ambiguous, incomplete, or if a summary 
    /// cannot be provided for any reason. It serves as an indicator that the case must be escalated to human
    /// for further investigation.
    /// </remarks>
    [Description("If you are unable to provide a summary for any reason, this must be true. If the signal is ambiguous or incomplete, you must answer true here. This indicates that this must be escalated for human intervention")]
    public bool Escalate { get; init; } = false;
}
