// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         WhitelistEntryItem.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
/// Represents an entry in the whitelist, containing details about a signal that has been flagged
/// as benign and recorded by the platform.
/// </summary>
/// <remarks>
/// This class encapsulates metadata about a whitelisted signal, including its identifier, 
/// the time it was added, the operator who added it, and its activity status. 
/// It is used across various services and components to manage and display whitelist entries.
/// </remarks>
public sealed class WhitelistEntryItem
{
    /// <summary>
    /// Gets the unique identifier for this whitelist entry.
    /// </summary>
    /// <value>
    /// An integer representing the unique identifier of the whitelist entry.
    /// </value>
    public int Id { get; init; }
   /// <summary>
   /// Gets or initializes the identifier of the whitelisted signal.
   /// </summary>
   /// <remarks>
   /// The foreign key into the Signal record. The signal's text and source stay in the Signal table;
   /// this row links to the signal by identifier only.
   /// </remarks>
    public int SignalId { get; init; }
    /// <summary>
    /// Gets the date and time when the whitelist entry was added.
    /// </summary>
    /// <value>
    /// A <see cref="DateTime"/> representing the timestamp of when the entry was added.
    /// </value>
    public DateTime AddedAt { get; init; }
    /// <summary>
    /// Gets the identifier of the user or system that added this whitelist entry.
    /// </summary>
    /// <remarks>
    /// This property indicates who or what was responsible for creating the whitelist entry. 
    /// It is intended to provide traceability and accountability for the addition of the entry.
    /// </remarks>
    public string AddedBy { get; init; } = string.Empty;
    /// <summary>
    /// Gets the number of times the whitelist has suppressed a matching signal.
    /// </summary>
    /// <value>
    /// An integer representing the total count of suppressed signals.
    /// </value>
    public int HitCount { get; init; }

    /// <summary>
    /// Gets the timestamp of the most recent occurrence of the signal associated with this whitelist entry.
    /// </summary>
    /// <remarks>
    /// This property indicates the last time the platform recorded a hit for the signal.
    /// It is useful for tracking the recency of signal activity.
    /// </remarks>
    public DateTime LastHit { get;  init; }

    /// <summary>
    /// Gets a value indicating whether the whitelist entry is currently active.
    /// </summary>
    /// <value>
    /// <c>true</c> if the whitelist entry is active; otherwise, <c>false</c>.
    /// </value>
    /// <remarks>
    /// This property reflects the current status of the whitelist entry. An active entry
    /// indicates that the associated signal is still considered benign and should remain
    /// in the whitelist.
    /// </remarks>
    public bool IsActive { get; init; }


/// <summary>
/// Gets or initializes the notes associated with this whitelist entry.
/// </summary>
/// <remarks>
/// This property contains additional information or comments about the whitelist entry.
/// It can be used to provide context or clarification regarding the entry's purpose or history.
/// </remarks>
    public string Notes { get; init; } = string.Empty;
}
