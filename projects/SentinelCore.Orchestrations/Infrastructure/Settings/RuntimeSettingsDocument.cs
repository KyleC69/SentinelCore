// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         RuntimeSettingsDocument.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.Contracts;
using SentinelCore.Safety;
using SentinelCore.Security;




namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     The persisted shape of every runtime setting. One document, one file, one writer.
/// </summary>
/// <remarks>
///     This type is a serialization carrier, not an authority. The values in force are the ones
///     bound into <see cref="Microsoft.Extensions.Configuration.IConfiguration" /> from the same
///     file, so a saved document and a consumed value cannot diverge. Install-time and environment
///     material is deliberately absent: it is never persisted.
/// </remarks>
public sealed class RuntimeSettingsDocument
{

    public DiagnosticsOptions Diagnostics { get; set; } = new();

    public DomainKnowledgeOptions DomainKnowledge { get; set; } = new();

    public NotificationOptions Notifications { get; set; } = new();

    public OrchestrationOptions Orchestration { get; set; } = new();

    public SentinelSecurityOptions Provenance { get; set; } = new();

    public RagSearchOptions Rag { get; set; } = new();

    public SafetyEngineOptions Safety { get; set; } = new();

    public SignalWhitelistOptions SignalWhitelist { get; set; } = new();
}