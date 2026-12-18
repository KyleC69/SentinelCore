// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         CaseStatus.cs
// Author: Kyle L. Crowder
// Build Num:  121706



//AGENTS - DO NOT MODIFY THIS FILE - SOURCE OF TRUTH: THERE ARE NO VALID STATES BEYOND THIS FILE.



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     Status values for a case lifecycle.
///     As a case flows through the system workflows, it will transition through various states that represent its
///     last successful step. A case will only move to the next status when the step is successfully completed.
///     If a step fails, the case will remain in its current status until the issue is resolved and the step can be
///     retried.
///     This ensures that the case is always in a valid state and can not be corrupted due to a system failure.
/// </summary>
public enum CaseStatus
{
    // This is the first status that a case will have when it is created. It indicates that the case has been AND a signal has been attached to the case.
    // A case in this status typically means an analysis was attempted but did not finish
    Initialized,

    /// <summary>
    ///     The case has entered the workflow pipeline and is being looked at.
    ///     This is the first step in case flow, A signal has been received and a case number assigned to it.
    /// </summary>
    Open,

    /// <summary>
    ///     The case is being analyzed for safety concerns and validity
    ///     **The InvestigationObjective object has been generated**
    /// </summary>
    Analysis,

    /// <summary>
    ///     The case has been passed to the investigation stage (Magentic Group Orchestration Team) and is being investigated.
    ///     **The case has been investigated and the report has been generated**
    /// </summary>
    Investigation,

    /// <summary>
    ///     The case is being reviewed by the report writer (aggregation agent). The report writer is responsible for reviewing
    ///     all the findings and evidence collected and generates the final report.
    ///     **The case report has been reviewed by the AI and verified to be complete and accurate**
    /// </summary>
    Review,

    /// <summary>
    ///     This is a special failure mode that indicates that the case has been paused and is waiting for input from a human
    ///     operator. The status of the investigation  report may indicate
    ///     that more information is needed to get a better conclusion, it may be information that a tool does not provide or a
    ///     massive tool outage.
    ///     The case will be in this status until human intervention occurs and the status is updated.
    /// </summary>
    AwaitingInput,

    /// <summary>
    ///     Another special status that indicates that the case has been escalated to a higher level of authority for review or
    ///     action.
    ///     This could be due to the complexity of the case, the severity of the findings, or other factors that require
    ///     additional oversight.
    /// </summary>
    Escalated,

    /// <summary>
    ///     The severity of the case or special conditions have triggered a Red Alert and the case has been flagged for
    ///     immediate attention.
    ///     This status indicates that the case requires urgent action and may be prioritized over other cases in the workflow.
    ///     This is reserved for the most critical cases that require immediate attention and action.
    ///     It could be an intrusion, a breach, or hardware failure is imminent.
    /// </summary>
    Alerted,

    /// <summary>
    ///     THE CASE TRIGGERED A TERMINAL SAFETY RULE AND CANNOT PROCEED WITHOUT HUMAN INTERVENTION.
    /// </summary>
    Blocked,

    /// <summary>
    ///     THE LEVEL OF CONFIDENCE THRESHOLD HAS BEEN ACHIEVED AND THE CASE IS CONSIDERED COMPLETE BY THE AI.
    ///     THIS IS NOT A FINAL STATE IT SIMPLY MEANS THAT THE AI IS CONFIDENT ENOUGH IN ITS FINDINGS TO CONSIDER THE CASE
    ///     COMPLETE.
    ///     A HUMAN OPERATOR MUST CONFIRM RESOLUTION STEPS AND CLOSE THE CASE. THE CASE WILL REMAIN IN THIS STATUS UNTIL A
    ///     HUMAN OPERATOR REVIEWS AND CONFIRMS THE FINDINGS.
    /// </summary>
    Complete,

    /// <summary>
    ///     The investigation was cancelled by user. This is a terminal state and would require justification. The case could
    ///     be reopened by user if needed.
    /// </summary>
    Cancelled,

    /// <summary>
    ///     THIS IS A TERMINAL STATE INDICATING THAT THE CASE HAS BEEN CLOSED AND NO FURTHER ACTION IS REQUIRED. THE CASE IS
    ///     CONSIDERED RESOLVED.
    ///     /
    /// </summary>
    /// <remarks>
    ///     This status is typically set by a human operator after reviewing the case and confirming that all necessary actions
    ///     have been taken and that the case can be considered closed.
    ///     Once a case is in this status, it should not be reopened or modified without a valid reason and proper
    ///     authorization.
    /// </remarks>
    /// <example>
    ///     A case may be closed after a successful investigation and resolution of the issue, or after a human operator has
    ///     determined that no further action is required.
    /// </example>
    /// <seealso cref="CaseStatus.Complete" />
    /// <seealso cref="CaseStatus.Cancelled" />
    /// <seealso cref="CaseStatus.Escalated" />
    /// <seealso cref="CaseStatus.Alerted" />
    /// <seealso cref="CaseStatus.Blocked" />
    /// <seealso cref="CaseStatus.AwaitingInput" />
    /// <seealso cref="CaseStatus.Review" />
    /// <seealso cref="CaseStatus.Investigation" />
    /// <seealso cref="CaseStatus.Analysis" />
    /// <seealso cref="CaseStatus.Open" />
    Closed
}
