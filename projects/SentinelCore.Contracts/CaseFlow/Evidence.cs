// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         Evidence.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     An observed item recorded on a <see cref="Case" />.
/// </summary>
/// <remarks>
///     The shape follows the report the Evidence Collector is instructed to produce: what was looked at, what was
///     found, how reliable the observation is, how it is classified, how it bears on the investigation, and how
///     strongly it affects the assessment. The optional <see cref="CollectionDate" /> is the audit stamp of when
///     the observation was made; a caller that leaves it unset has the database supply the moment of collection.
/// </remarks>
public sealed class Evidence
{

    /// <summary>
    ///     The record identifier of this evidence.
    /// </summary>
    /// <remarks>
    ///     Assigned by the database on insert and returned to the caller; it is not a value a caller chooses.
    /// </remarks>
    public int Id { get; set; }

    /// <summary>
    ///     The identifier the investigation report gives this observation.
    /// </summary>
    /// <remarks>
    ///     Assigned by the reporting model when it cites the observation, and stored alongside the record so a
    ///     report and the evidence it cites can be matched up. It is the model's own label, not a row key, which is
    ///     why it is text: the report is free to number its evidence however it reads best.
    /// </remarks>
    public string ReportEvidenceId { get; set; } = string.Empty;

    /// <summary>
    ///     What was looked at.
    /// </summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>
    ///     What was found.
    /// </summary>
    public string Observation { get; set; } = string.Empty;

    /// <summary>
    ///     How reliable the observation is. The canonical vocabulary is <see cref="EvidenceVocabulary.ReliabilityLevels" />.
    /// </summary>
    public string Reliability { get; set; } = string.Empty;

    /// <summary>
    ///     How the evidence is classified. The canonical vocabulary is <see cref="EvidenceVocabulary.Classifications" />.
    /// </summary>
    public string Classification { get; set; } = string.Empty;

    /// <summary>
    ///     How the evidence bears on the investigation's objective.
    /// </summary>
    public string Relevance { get; set; } = string.Empty;

    /// <summary>
    ///     How strongly the evidence affects the assessment.
    /// </summary>
    public string Impact { get; set; } = string.Empty;

    /// <summary>
    ///     When the observation was made, or <see langword="null" /> to let collection time be recorded on write.
    /// </summary>
    public DateTime? CollectionDate { get; set; }
}
