// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         OrchestrationOptions.cs
// Author: Kyle L. Crowder
// Build Num:  121613



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Runtime orchestration settings: which orchestration runs, and the time budgets every
///     run is held to. This is the single owner of the orchestration budgets; the workflow
///     classes consume it instead of declaring their own constants.
/// </summary>
public sealed class OrchestrationOptions
{



    /// <summary>Gets <see cref="AgentCallTimeoutMinutes" /> as a time span.</summary>
    public TimeSpan AgentCallTimeout
    {
        get => TimeSpan.FromMinutes(AgentCallTimeoutMinutes);
    }

    /// <summary>
    ///     Upper bound for a single agent call.
    /// </summary>
    public int AgentCallTimeoutMinutes { get; set; } = 5;

    /// <summary>Gets <see cref="AgentInitializationTimeoutMinutes" /> as a time span.</summary>
    public TimeSpan AgentInitializationTimeout
    {
        get => TimeSpan.FromMinutes(AgentInitializationTimeoutMinutes);
    }

    /// <summary>
    ///     Upper bound for creating every agent the workflow needs.
    /// </summary>
    public int AgentInitializationTimeoutMinutes { get; set; } = 5;

    /// <summary>Gets <see cref="ClassificationTimeoutMinutes" /> as a time span.</summary>
    public TimeSpan ClassificationTimeout
    {
        get => TimeSpan.FromMinutes(ClassificationTimeoutMinutes);
    }

    /// <summary>
    ///     Upper bound for the classifier agent call that produces the investigation objective.
    /// </summary>
    public int ClassificationTimeoutMinutes { get; set; } = 10;

    /// <summary>Gets <see cref="ExecutionTimeoutMinutes" /> as a time span.</summary>
    public TimeSpan ExecutionTimeout
    {
        get => TimeSpan.FromMinutes(ExecutionTimeoutMinutes);
    }

    /// <summary>
    ///     Upper bound for the whole streaming run.
    /// </summary>
    public int ExecutionTimeoutMinutes { get; set; } = 18;

    /// <summary>Gets <see cref="RunShutdownTimeoutSeconds" /> as a time span.</summary>
    public TimeSpan RunShutdownTimeout
    {
        get => TimeSpan.FromSeconds(RunShutdownTimeoutSeconds);
    }

    /// <summary>
    ///     Upper bound for disposing a run once streaming has ended.
    /// </summary>
    public int RunShutdownTimeoutSeconds { get; set; } = 30;

    /// <summary>Gets <see cref="RunStartupTimeoutMinutes" /> as a time span.</summary>
    public TimeSpan RunStartupTimeout
    {
        get => TimeSpan.FromMinutes(RunStartupTimeoutMinutes);
    }

    /// <summary>
    ///     Upper bound for starting a run and scheduling the turn token.
    /// </summary>
    public int RunStartupTimeoutMinutes { get; set; } = 2;

    /// <summary>Gets <see cref="SubWorkflowTimeoutMinutes" /> as a time span.</summary>
    public TimeSpan SubWorkflowTimeout
    {
        get => TimeSpan.FromMinutes(SubWorkflowTimeoutMinutes);
    }

    /// <summary>
    ///     Upper bound for a nested sub-workflow run (currently the evidence-gathering team).
    /// </summary>
    public int SubWorkflowTimeoutMinutes { get; set; } = 18;

    /// <summary>
    ///     The orchestration pattern used to coordinate agents.
    /// </summary>
    public OrchestrationType Type { get; set; }
}
