// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DiagnosticsOptions.cs
// Author: Kyle L. Crowder
// Build Num:  121418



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
///     These values are read once while the host is being built, so a change to them requires a
///     restart. The previous <c>TraceEnabled</c> alias is collapsed into
///     <see cref="ChatClientLoggingEnabled" /> so one fact has one property.
/// </remarks>
public sealed class DiagnosticsOptions
{

    /// <summary>
    ///     Enables the trace diagnostic chat-client logging wrapper around the agent pipeline.
    /// </summary>
    public bool ChatClientLoggingEnabled { get; set; } = true;

    /// <summary>
    ///     Enables OpenTelemetry log export in the host logging pipeline.
    /// </summary>
    public bool OpenTelemetryLoggingEnabled { get; set; } = true;

    /// <summary>
    ///     Enables OpenTelemetry tracing on agents through <c>UseOpenTelemetry</c>.
    /// </summary>
    public bool OpenTelemetryTracingEnabled { get; set; } = true;

    /// <summary>
    ///     Minimum log level emitted when agent tracing is enabled.
    /// </summary>
    public LogLevel TraceLogLevel { get; set; } = LogLevel.Trace;
}
