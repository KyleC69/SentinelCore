// Solution: SentinelCore
// Project:   SentinelCore.Security
// File:         ISentinelKeyRegistry.cs
// Author: Kyle L. Crowder
// Build Num:  121326



namespace SentinelCore.Security.Cryptography;





/// <summary>
///     A key-identified extension of <see cref="ISentinelKeyProvider" />: it supplies the
///     default host key for legacy stamps and resolves key material by identifier for
///     keyed stamps.
/// </summary>
/// <remarks>
///     <para>
///         The identifier selects key material only. It never selects a trust tier, a source,
///         a safety verdict, or a policy bypass — those come from the verified provenance
///         source pair after verification succeeds.
///     </para>
///     <para>
///         Implementations must fail closed: an unavailable default key, an unknown
///         identifier, or a revoked identifier all mean the message cannot be verified and
///         must be quarantined.
///     </para>
/// </remarks>
public interface ISentinelKeyRegistry : ISentinelKeyProvider
{

    /// <summary>
    ///     Gets the key identifier new messages are signed with, or <c>null</c> when the
    ///     host signs legacy (unkeyed) stamps with the default key.
    /// </summary>
    string? ActiveSigningKeyId { get; }





    /// <summary>
    ///     Attempts to obtain the key material registered for a key identifier.
    /// </summary>
    /// <param name="keyId">The key identifier presented on the signature stamp.</param>
    /// <param name="key">The key material when found; an empty string otherwise.</param>
    /// <returns><c>true</c> when usable key material was found for the identifier.</returns>
    bool TryGetKeyById(string keyId, out string key);





    /// <summary>
    ///     Determines whether a key identifier has been revoked.
    /// </summary>
    /// <param name="keyId">The key identifier presented on the signature stamp.</param>
    /// <returns><c>true</c> when the identifier is revoked and its messages must be rejected.</returns>
    bool IsRevoked(string keyId);
}
