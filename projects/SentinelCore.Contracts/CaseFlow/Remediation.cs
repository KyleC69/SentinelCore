// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         Remediation.cs
// Author: Kyle L. Crowder
// Build Num:  121706



#nullable disable
using System.ComponentModel.DataAnnotations;




namespace SentinelCore.Contracts.CaseFlow;





public sealed class Remediation
{
    /// <summary>
    ///     The case data and metadata for the current case used by workflows and agents.
    /// </summary>
    /// <remarks>
    ///     Optional and never read: a remediation is always scoped to a case by the identifier its writer is
    ///     handed, so requiring a caller to fabricate a <see cref="Case" /> here would be a lie about what the
    ///     record needs. This file disables nullable annotations, so the type is nullable without an annotation.
    /// </remarks>
    public Case Case { get; set; }

    /// <summary>
    ///     Foreign key to the CaseEntity table, linking this remediation to a specific case.
    /// </summary>
    public int CaseID { get; set; }

    /// <summary>
    ///     The command or action to be executed as part of the remediation.
    /// </summary>
    public string Command { get; set; }

    /// <summary>
    ///     The confidence level of the remediation action, typically a value between 0 and 1.
    /// </summary>
    public double Confidence { get; set; }



    [Key] public int Id { get; set; }
    public string Impact { get; set; }
    public string Notes { get; set; }

    /// <summary>
    ///     A brief summary of the remediation action.
    /// </summary>
    public string Summary { get; set; }
}
