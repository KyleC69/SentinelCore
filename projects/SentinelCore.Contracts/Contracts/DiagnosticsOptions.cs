// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DiagnosticsOptions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DiagnosticsOptions.cs
// Author: Kyle L. Crowder



using Microsoft.Extensions.Logging;




namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Runtime diagnostics settings consumed by the host's logging and telemetry setup and by
///     the agent factory when it builds chat clients.
/// </summary>
/// <remarks>
///     The switches have two lifetimes. The agent-side switches
///     (<see cref="ChatClientLoggingEnabled" />, <see cref="OpenTelemetryTracingEnabled" />) are
///     read when <c>SentinelAgentFactory</c> builds each agent, so a change saved on the
///     Settings page applies to every agent built afterwards without a restart. The host-side
///     <see cref="OpenTelemetryLoggingEnabled" /> is read once while the host is being built, so
///     a change to it requires a restart. Saving the settings document reloads the bound
///     configuration, which republishes this section. The previous <c>TraceEnabled</c> alias is
///     collapsed into <see cref="ChatClientLoggingEnabled" /> so one fact has one property.
/// </remarks>
public sealed class DiagnosticsOptions
{

    /// <summary>
    ///     Enables the trace diagnostic chat-client logging wrapper around the agent pipeline.
    ///     Read when <c>SentinelAgentFactory</c> builds each agent, so a saved change applies to
    ///     agents built afterwards.
    /// </summary>
    public bool ChatClientLoggingEnabled { get; set; } = true;

    /// <summary>
    ///     Enables OpenTelemetry log export in the host logging pipeline. Read once while the
    ///     host is built, so a change requires a restart.
    /// </summary>
    public bool OpenTelemetryLoggingEnabled { get; set; } = true;

    /// <summary>
    ///     Enables OpenTelemetry tracing on agents through <c>UseOpenTelemetry</c>. Read when
    ///     <c>SentinelAgentFactory</c> builds each agent, so a saved change applies to agents
    ///     built afterwards.
    /// </summary>
    public bool OpenTelemetryTracingEnabled { get; set; } = true;

    /// <summary>
    ///     Minimum log level emitted when agent tracing is enabled.
    /// </summary>
    public LogLevel TraceLogLevel { get; set; } = LogLevel.Trace;
}
