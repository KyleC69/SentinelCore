// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         WhitelistStore.cs
// Author: Kyle L. Crowder
// Build Num:  122918



using SentinelCore.Contracts.CaseFlow;

namespace SentinelCore.CaseFlowEngine.Persistence;

public interface IWhitelistStore
{
    Task<bool> DeactivateWhitelistEntryAsync(int signalWhitelistId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WhitelistEntryItem>> GetEntriesAsync(CancellationToken cancellationToken = default);


    Task<WhitelistMatch?> FindMatchAsync(string signalText,  CancellationToken ct);
}
