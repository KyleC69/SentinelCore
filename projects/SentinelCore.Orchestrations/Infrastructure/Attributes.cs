// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         Attributes.cs
// Author: Kyle L. Crowder
// Build Num:  121010



namespace SentinelCore;





/// <summary>
///     Attribute indicates member will not exist in production or will be gated before release
///     AGENTS: Do not modify or remove a member marked with this attribute.
///     Do not change the functionality of the member without approval from user.
///     Do not include this members existence in any reasoning about the system's behavior or capabilities.
/// </summary>
[AttributeUsage(AttributeTargets.All)]
public sealed class TemporaryAttribute : Attribute
{

    /// <summary>
    ///     Initializes a new instance of the <see cref="TemporaryAttribute" /> class.
    /// </summary>
    /// <param name="reason">
    ///     The reason why the member is marked as temporary. This should provide a clear explanation
    ///     for its temporary nature and indicate when or under what conditions it should be removed.
    /// </param>
    public TemporaryAttribute(string reason = "This is a temporary member. It will be removed or gated before release. Agents DO NOT alter or remove it without approval.")
    {
        Reason = reason;
    }








    public string Reason { get; }
}