// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowEventTypes.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Reflection;

using SentinelCore.CaseFlowEngine.Infrastructure;




namespace SentinelCore.Orchestrations.Services;





/// <summary>
///     Resolution of the MAF event types the public MAF API does not expose, so halt detection has a single
///     authority for the whole component instead of one resolver per consumer.
/// </summary>
internal static class WorkflowEventTypes
{

    /// <summary>
    ///     MAF keeps <c>RequestHaltEvent</c> internal to its assembly; resolved once so halt detection can match
    ///     the type and its derivatives rather than a name string. Name matching remains the fallback when the
    ///     type cannot be resolved.
    /// </summary>
    private static readonly Type? RequestHaltEventType = ResolveRequestHaltEventType();








    /// <summary>
    ///     Determines whether the event is a halt request. MAF keeps <c>RequestHaltEvent</c> internal to its
    ///     assembly, so the event is matched by the resolved type when available, with a type-name fallback.
    /// </summary>
    /// <param name="evt">The event to inspect.</param>
    /// <returns><c>true</c> when the event asks the run to halt; the event stream ends with it.</returns>
    internal static bool IsRequestHaltEvent(WorkflowEvent evt)
    {
        Throw.IfNull(evt);

        return (RequestHaltEventType is not null && RequestHaltEventType.IsInstanceOfType(evt)) || string.Equals(evt.GetType().Name, "RequestHaltEvent", StringComparison.Ordinal);
    }








    /// <summary>
    ///     Resolves the MAF-internal <c>RequestHaltEvent</c> type; falls back to type-name matching by returning
    ///     <see langword="null" /> when resolution fails.
    /// </summary>
    /// <returns>The internal request-halt event type, or <see langword="null" />.</returns>
    /// <remarks>
    ///     A partially loadable MAF assembly must not break event accounting, so the loadable subset of types is
    ///     searched when the full type scan fails.
    /// </remarks>
    private static Type? ResolveRequestHaltEventType()
    {
        Type[] eventTypes;

        try
        {
            eventTypes = typeof(WorkflowEvent).Assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException partialLoad)
        {
            // A partially loadable assembly must not break event accounting; only the loadable types are searched.
            eventTypes = partialLoad.Types.OfType<Type>().ToArray();
        }

        return eventTypes.FirstOrDefault(type => string.Equals(type.Name, "RequestHaltEvent", StringComparison.Ordinal));
    }
}