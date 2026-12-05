// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         ClassificationRequest.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.AI;




namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     The investigation branch's typed handoff: the signal to classify, together with the case it
///     belongs to.
/// </summary>
/// <remarks>
///     The handoff is a distinct type rather than a bare <see cref="ChatMessage" /> so that only an
///     intended signal can traverse the edge between case creation and classification. An operator
///     status line is not a <see cref="ClassificationRequest" /> and therefore cannot be dispatched as
///     work.
/// </remarks>
/// <param name="Signal">The signal created for the case. Must not be <see langword="null" />.</param>
/// <param name="CaseId">The case identifier assigned by the Case Flow Engine.</param>
public sealed record ClassificationRequest(ChatMessage Signal, int CaseId);
