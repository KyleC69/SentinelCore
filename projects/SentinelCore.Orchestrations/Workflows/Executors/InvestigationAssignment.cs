// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         InvestigationAssignment.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Contracts;





namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Workflow-internal carrier that binds a classified <see cref="InvestigationObjective" /> to the
///     case it was produced for. The objective DTO deliberately carries no case identity
///     (ADR-0001: case identity is owned by the Case Flow Engine), so the binding travels beside it
///     as a typed payload instead of inside it.
/// </summary>
/// <remarks>
///     Replaces the bare <see cref="InvestigationObjective" /> on the
///     <c>SignalClassifierExecutor → SubWorkflowExecutor</c> edge so case attribution survives the
///     classifier seam; the investigation team receives the objective, persistence receives the case id.
/// </remarks>
public sealed record InvestigationAssignment(int CaseId, InvestigationObjective Objective);
