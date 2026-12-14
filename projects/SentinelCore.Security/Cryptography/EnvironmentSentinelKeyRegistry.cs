// Solution: SentinelCore
// Project:   SentinelCore.Security
// File:         EnvironmentSentinelKeyRegistry.cs
// Author: Kyle L. Crowder
// Build Num:  121326



using System.Text.Json;




namespace SentinelCore.Security.Cryptography;





/// <summary>
///     Reads key configuration from fixed environment variables and produces a key-identified
///     registry. Values are read exactly once, at construction, so a configuration fault
///     fails at startup instead of degrading validation at runtime.
/// </summary>
/// <remarks>
///     <list type="bullet">
///         <item>
///             <description>
///                 <see cref="DefaultVariableName" /> holds the default host key used by legacy
///                 (unkeyed) stamps. It is the only existing variable, and it keeps working
///                 unchanged.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <see cref="KeysVariableName" /> holds a JSON object mapping key identifiers
///                 to secrets. An empty or whitespace secret, or an empty identifier, is a
///                 configuration fault.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <see cref="SigningKeyIdVariableName" /> names the identifier new messages are
///                 signed with. When absent, the host signs legacy unkeyed stamps with the
///                 default key. Rotation is this variable moving to the new identifier while the
///                 previous identifier stays in the map for verification.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <see cref="RevokedKeyIdsVariableName" /> holds a comma-separated list of
///                 identifiers that must be rejected. Removing an identifier from the map
///                 already rejects it; revocation keeps that decision explicit and auditable.
///             </description>
///         </item>
///     </list>
///     Callers must never log key material.
/// </remarks>
public sealed class EnvironmentSentinelKeyRegistry : ISentinelKeyRegistry
{

    /// <summary>The environment variable that holds the default host HMAC signing key.</summary>
    public const string DefaultVariableName = "SENTINEL_KEY";

    /// <summary>The environment variable that holds the key identifier to secret map as JSON.</summary>
    public const string KeysVariableName = "SENTINEL_KEYS";

    /// <summary>The environment variable that names the identifier used for signing.</summary>
    public const string SigningKeyIdVariableName = "SENTINEL_SIGNING_KEY_ID";

    /// <summary>The environment variable that holds a comma-separated revoked identifier list.</summary>
    public const string RevokedKeyIdsVariableName = "SENTINEL_REVOKED_KEY_IDS";

    private readonly string? _activeSigningKeyId;
    private readonly string? _defaultKey;
    private readonly IReadOnlyDictionary<string, string> _keys;
    private readonly IReadOnlySet<string> _revokedKeyIds;








    /// <summary>
    ///     Initializes the registry from the process environment.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the key configuration is malformed.</exception>
    public EnvironmentSentinelKeyRegistry() : this(Environment.GetEnvironmentVariable)
    {
    }








    /// <summary>
    ///     Initializes the registry from a supplied variable reader. The reader is the process
    ///     boundary abstraction, not a test hook: the environment is an external dependency.
    /// </summary>
    /// <param name="readVariable">Reads an environment variable value, or <c>null</c> when unset.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="readVariable" /> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the key configuration is malformed.</exception>
    public EnvironmentSentinelKeyRegistry(Func<string, string?> readVariable)
    {
        ArgumentNullException.ThrowIfNull(readVariable);

        string? defaultKey = readVariable(DefaultVariableName);
        _defaultKey = string.IsNullOrWhiteSpace(defaultKey) ? null : defaultKey;

        _keys = ReadKeyMap(readVariable(KeysVariableName));
        _activeSigningKeyId = ReadActiveSigningKeyId(readVariable(SigningKeyIdVariableName));
        _revokedKeyIds = ReadRevokedKeyIds(readVariable(RevokedKeyIdsVariableName));

        ValidateConfiguration();
    }








    /// <summary>
    ///     Gets the key identifier new messages are signed with, or <c>null</c> when the host
    ///     signs legacy (unkeyed) stamps with the default key.
    /// </summary>
    public string? ActiveSigningKeyId => _activeSigningKeyId;








    /// <summary>
    ///     Attempts to obtain the key material registered for a key identifier.
    /// </summary>
    /// <param name="keyId">The key identifier presented on the signature stamp.</param>
    /// <param name="key">The key material when found; an empty string otherwise.</param>
    /// <returns><c>true</c> when usable key material was found for the identifier.</returns>
    public bool TryGetKeyById(string keyId, out string key)
    {
        if (string.IsNullOrWhiteSpace(keyId) || !_keys.TryGetValue(keyId, out string? material) || string.IsNullOrWhiteSpace(material))
        {
            key = string.Empty;
            return false;
        }

        key = material;
        return true;
    }








    /// <summary>
    ///     Determines whether a key identifier has been revoked.
    /// </summary>
    /// <param name="keyId">The key identifier presented on the signature stamp.</param>
    /// <returns><c>true</c> when the identifier is revoked and its messages must be rejected.</returns>
    public bool IsRevoked(string keyId) =>
            !string.IsNullOrWhiteSpace(keyId) && _revokedKeyIds.Contains(keyId);








    /// <summary>
    ///     Attempts to obtain the default host key used by legacy (unkeyed) stamps.
    /// </summary>
    /// <param name="key">The key material when found; an empty string otherwise.</param>
    /// <returns><c>true</c> when a usable default key was found.</returns>
    public bool TryGetKey(out string key)
    {
        if (_defaultKey is null)
        {
            key = string.Empty;
            return false;
        }

        key = _defaultKey;
        return true;
    }








    /// <summary>
    ///     Parses the key map. A malformed document is a configuration fault, never a silent
    ///     fallback to the default key — silence here would quietly weaken provenance.
    /// </summary>
    private static IReadOnlyDictionary<string, string> ReadKeyMap(string? json)
    {
        Dictionary<string, string> keys = new(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(json))
        {
            return keys;
        }

        try
        {
            Dictionary<string, string>? parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

            if (parsed is null)
            {
                throw new InvalidOperationException($"The '{KeysVariableName}' variable deserialized to null; it must contain a JSON object mapping key identifiers to secrets.");
            }

            foreach (KeyValuePair<string, string> entry in parsed)
            {
                if (string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Value))
                {
                    throw new InvalidOperationException($"The '{KeysVariableName}' map contains an empty key identifier or secret.");
                }

                keys[entry.Key] = entry.Value;
            }
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The '{KeysVariableName}' variable is not a valid JSON object mapping key identifiers to secrets.", exception);
        }

        return keys;
    }








    /// <summary>
    ///     Reads the signing identifier, treating whitespace as "sign legacy stamps".
    /// </summary>
    private static string? ReadActiveSigningKeyId(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();








    /// <summary>
    ///     Reads the revoked identifier list, ignoring empty entries from trailing commas.
    /// </summary>
    private static IReadOnlySet<string> ReadRevokedKeyIds(string? value)
    {
        HashSet<string> revoked = new(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(value))
        {
            return revoked;
        }

        foreach (string candidate in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            revoked.Add(candidate);
        }

        return revoked;
    }








    /// <summary>
    ///     Rejects configurations that cannot work: a signing identifier with no key, or a
    ///     signing identifier that has been revoked.
    /// </summary>
    private void ValidateConfiguration()
    {
        if (_activeSigningKeyId is null)
        {
            return;
        }

        if (!_keys.ContainsKey(_activeSigningKeyId))
        {
            throw new InvalidOperationException($"The signing key identifier configured in '{SigningKeyIdVariableName}' has no entry in '{KeysVariableName}'.");
        }

        if (_revokedKeyIds.Contains(_activeSigningKeyId))
        {
            throw new InvalidOperationException($"The signing key identifier configured in '{SigningKeyIdVariableName}' is listed as revoked in '{RevokedKeyIdsVariableName}'.");
        }
    }
}
