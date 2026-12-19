// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         AgentCreationRequest.cs
// Author: Kyle L. Crowder
// Build Num:  121307



using SentinelCore.Orchestrations.Agents.AgentPresets;





namespace SentinelCore.Orchestrations.Abstractions;






/// <summary>
///     Describes one agent construction: the preset the agent is built from plus the optional
///     call-site overrides. One request drives one creation method, so a new configuration axis is
///     a new member on this record instead of another <c>CreateAgentAsync</c> overload.
/// </summary>
/// <remarks>
///     A supplied <see cref="AgentToolSelection" /> is an override that replaces the preset's tool
///     groups; a supplied name or description overrides the preset default; task instructions are
///     appended to the instructions the preset declares. Anything left <c>null</c> keeps the
///     preset's declaration.
/// </remarks>
public sealed record AgentCreationRequest
{
    /// <summary>
    ///     Gets the preset that supplies the agent's role, instructions and default tool groups.
    /// </summary>
    public required AgentPreset Preset { get; init; }

    /// <summary>
    ///     Gets the display name overriding the preset's default name, or <c>null</c> to keep the
    ///     preset name.
    /// </summary>
    public string? AgentName { get; init; }

    /// <summary>
    ///     Gets the description overriding the preset's default description, or <c>null</c> to keep
    ///     the preset description.
    /// </summary>
    public string? AgentDescription { get; init; }

    /// <summary>
    ///     Gets the task-specific instructions appended to the instructions the preset declares, or
    ///     <c>null</c> for none. Call sites omit this when the preset's role instructions already
    ///     carry the text, so instructions are injected exactly once.
    /// </summary>
    public string? TaskInstructions { get; init; }

    /// <summary>
    ///     An array of tool groups that override the preset's default tool groups, or <c>null</c> to keep the
    ///     preset's default tool groups.
    /// </summary>
    public AgentToolSelection? ToolSelection { get; init; }

    /// <summary>
    ///     Gets the response format to enforce, or <c>null</c> for free-form text.
    /// </summary>
    public ChatResponseFormat? ResponseFormat { get; init; }
}
