// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SentinelOutputEventArgs.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.Events;





/// <summary>
///     Unified output event payload for all normal agent/tool/workflow activity
///     flowing from the SentinelCore library to the host UI.
///     Uses a single event with an <see cref="ActivityType" /> discriminator
///     to tell the UI which category the payload belongs to.
/// </summary>
/// <param name="AgentName">The name of the agent or component that produced the output.</param>
/// <param name="Message">A human-readable description of the output event.</param>
/// <param name="ActivityType">The category of activity being reported.</param>
/// <param name="MemberName">The source member that produced the report, when caller information is available.</param>
/// <param name="FilePath">The source file that produced the report, when caller information is available.</param>
/// <param name="LineNumber">The source line that produced the report, or zero when unknown.</param>
public sealed record SentinelOutputEventArgs(
        string AgentName,
        string Message,
        ActivityType ActivityType,
        string MemberName = "",
        string FilePath = "",
        int LineNumber = 0);
