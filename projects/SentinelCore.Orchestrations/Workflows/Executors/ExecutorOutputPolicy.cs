// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ExecutorOutputPolicy.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Supplies the single executor output policy every Sentinel executor uses.
/// </summary>
/// <remarks>
///     <para>
///         MAF otherwise does two things with a non-void message handler's return value: it sends it
///         along the executor's outgoing edges (<see cref="ExecutorOptions.AutoSendMessageHandlerResultObject" />)
///         and it surfaces it as a <see cref="WorkflowOutputEvent" />
///         (<see cref="ExecutorOptions.AutoYieldOutputHandlerResultObject" />). Both are disabled here so
///         the return value is inert. Egress is the envelope's job: <see cref="SentinelExecutorBase" />
///         sends a <see cref="StepOutcome{T}.Continue" /> payload and yields notices explicitly.
///     </para>
///     <para>
///         Disabling auto-send is what makes a halted step silent. With auto-send on, a fault fallback
///         was routed along the edges as if it were work, which started the investigation team on error
///         prose.
///     </para>
///     <para>
///         <see cref="ExecutorOptions" /> has an internal constructor and its only public instance
///         (<see cref="ExecutorOptions.Default" />) is a shared process-wide singleton, so an isolated
///         instance is obtained through the public derived type <see cref="StatefulExecutorOptions" />,
///         which is inert for stateless executors because <see cref="Executor" /> consults only the two
///         auto flags.
///     </para>
/// </remarks>
internal static class ExecutorOutputPolicy
{

    /// <summary>
    ///     Creates isolated executor options that disable both MAF auto-send and auto-yield, leaving all
    ///     egress to the <see cref="SentinelExecutorBase" /> envelope.
    /// </summary>
    /// <returns>A new options instance with auto-send and auto-yield disabled.</returns>
    public static ExecutorOptions CreateExplicitEgress() => new StatefulExecutorOptions { AutoSendMessageHandlerResultObject = false, AutoYieldOutputHandlerResultObject = false };




}
