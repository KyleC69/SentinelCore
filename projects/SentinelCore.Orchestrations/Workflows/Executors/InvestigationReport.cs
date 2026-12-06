// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         InvestigationReport.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.AI;





namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Workflow-internal carrier that binds the investigation team's synthesized report message to the
///     case the investigation was opened for, so evidence persistence receives a case-attributed
///     artifact instead of an unattributed chat message.
/// </summary>
/// <remarks>
///     Replaces the bare <see cref="ChatMessage" /> on the
///     <c>SubWorkflowExecutor → PersistEvidence</c> edge (ADR-0003). Workflow-internal: not serialized
///     to any model; only <see cref="Report" /> reaches the team-facing surface.
/// </remarks>
public sealed record InvestigationReport(int CaseId, ChatMessage Report);
