// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SignalTextFingerprint.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Security.Cryptography;
using System.Text;




namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     Produces a stable fingerprint for a signal's text so identical signals can be recognised without
///     storing the comparison form of the text itself.
/// </summary>
/// <remarks>
///     <para>
///         The fingerprint folds case and collapses whitespace before hashing. It never changes the stored
///         <see cref="Signal.SignalText" /> — the verbatim source text remains the record of truth and the
///         fingerprint is derived alongside it.
///     </para>
///     <para>
///         Two signals whose text differs only in casing or incidental whitespace have the same fingerprint;
///         this is intentional, because such differences are transport noise rather than a different signal.
///     </para>
/// </remarks>
public static class SignalTextFingerprint
{

    /// <summary>
    ///     Computes the fingerprint of a signal's text.
    /// </summary>
    /// <param name="signalText">The signal text to fingerprint. Null or whitespace yields an empty string.</param>
    /// <returns>
    ///     A lower-case hexadecimal SHA-256 digest of the folded text, or an empty string when there is nothing to
    ///     fingerprint.
    /// </returns>
    public static string Compute(string? signalText)
    {
        if (string.IsNullOrWhiteSpace(signalText))
        {
            return string.Empty;
        }

        string folded = Fold(signalText);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(folded));
        return Convert.ToHexString(digest).ToLowerInvariant();
    }








    /// <summary>
    ///     Normalises text for comparison: upper-case to lower-case, and all runs of whitespace collapsed to a
    ///     single space, trimmed at both ends.
    /// </summary>
    /// <param name="signalText">The text to fold.</param>
    /// <returns>The folded text.</returns>
    public static string Fold(string signalText)
    {
        ArgumentNullException.ThrowIfNull(signalText);

        StringBuilder builder = new(signalText.Length);
        bool previousWasWhiteSpace = false;

        foreach (char c in signalText)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!previousWasWhiteSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                previousWasWhiteSpace = true;
                continue;
            }

            builder.Append(char.ToLowerInvariant(c));
            previousWasWhiteSpace = false;
        }

        return builder.ToString().TrimEnd();
    }
}