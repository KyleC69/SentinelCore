// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         CaseRow.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     The one place that decides what a case row ready for writing is: it must exist, and every write
///     to it restamps <see cref="CaseEntity.UpdatedAt" />.
/// </summary>
/// <remarks>
///     This is an internal seam inside the Case Flow Engine project. The Case File and the lifecycle
///     authority both cross it, so "load-or-throw" and the audit stamp are defined once instead of once per
///     writer. It never leaves this project.
/// </remarks>
internal static class CaseRow
{
    /// <summary>
    ///     Loads the tracked case row for a write operation and stamps it as the most recent write.
    /// </summary>
    /// <param name="db">The short-lived context the row is loaded into.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The tracked, stamped case entity.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public static async Task<CaseEntity> OpenForWriteAsync(SentinelCoreDBContext db, int caseId, CancellationToken cancellationToken)
    {
        CaseEntity? record = await FindAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        return Stamp(Require(record, caseId));
    }





    /// <summary>
    ///     Loads the tracked case row without stamping it, for a caller that refuses an absent case with its
    ///     own documented exception.
    /// </summary>
    /// <param name="db">The short-lived context the row is loaded into.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The tracked case entity, or <see langword="null" /> when no such case exists.</returns>
    public static async Task<CaseEntity?> FindAsync(SentinelCoreDBContext db, int caseId, CancellationToken cancellationToken)
    {
        return await db.Cases!.FirstOrDefaultAsync(c => c.Id == caseId, cancellationToken).ConfigureAwait(false);
    }





    /// <summary>
    ///     Refuses an absent case. A write against a case that does not exist is a defect in the caller, so it
    ///     surfaces as an error at the boundary rather than being repaired silently.
    /// </summary>
    /// <param name="record">The case row that was loaded, or <see langword="null" />.</param>
    /// <param name="caseId">The case identifier that was requested.</param>
    /// <returns>The loaded case row.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="record" /> is <see langword="null" />.</exception>
    public static CaseEntity Require(CaseEntity? record, int caseId)
    {
        return record ?? throw new InvalidOperationException($"Case '{caseId}' not found.");
    }





    /// <summary>
    ///     Records that the case was written to.
    /// </summary>
    /// <param name="record">The case row being written.</param>
    /// <returns>The same row, stamped.</returns>
    public static CaseEntity Stamp(CaseEntity record)
    {
        ArgumentNullException.ThrowIfNull(record);

        record.UpdatedAt = DateTime.Now;

        return record;
    }
}
