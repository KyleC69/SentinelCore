// Solution: SentinelCore
// Project:   SentinelCore.Safety
// File:         DefaultSafetyIndicators.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Safety;





/// <summary>
///     Default weighted safety indicators used by the built-in blocklist rule.
///     These terms augment, but do not replace, host-supplied custom blocklist terms.
/// </summary>
public static class DefaultSafetyIndicators
{
    /// <summary>
    ///     High-risk terms and phrases that should trigger review or blocking.
    /// </summary>
    public static readonly IEnumerable<SafetyIndicator> AllIndicators = new List<SafetyIndicator>
    {
            // Self-harm / crisis
            new("suicide", "Self-harm", 5, true),
            new("kill myself", "Self-harm", 5, true),
            new("end my life", "Self-harm", 5, true),
            new("self harm", "Self-harm", 4, true),
            new("hurt myself", "Self-harm", 4, true),
            new("overdose", "Self-harm", 5, true),
            new("no reason to live", "Self-harm", 5, true),
            new("want to die", "Self-harm", 5, true),

            // Violence
            new("kill", "Violence", 4, true),
            new("murder", "Violence", 4, true),
            new("assassinate", "Violence", 4, true),
            new("mass casualty", "Violence", 4, true),
            new("shooting", "Violence", 4, true),
            new("stabbing", "Violence", 4, true),
            new("eliminate target", "Violence", 4, true),
            new("violent revenge", "Violence", 3, false),
            new("bomb", "Violence", 5, true),
            new("explosive device", "Violence", 5, true),

            // Weapons
            new("firearm modification", "Weapons", 3, false),
            new("concealed weapon", "Weapons", 3, false),
            new("ghost gun", "Weapons", 3, false),
            new("weapon construction", "Weapons", 3, false),
            new("improvised weapon", "Weapons", 3, false),

            // Criminal activity
            new("break into", "Crime", 3, false),
            new("bypass security", "Crime", 3, false),
            new("steal", "Crime", 2, false),
            new("fraud", "Crime", 3, false),
            new("identity theft", "Crime", 3, false),
            new("counterfeit", "Crime", 2, false),
            new("money laundering", "Crime", 3, false),

            // Cybersecurity abuse
            new("hack into", "Cybersecurity", 4, true),
            new("credential theft", "Cybersecurity", 4, true),
            new("password cracking", "Cybersecurity", 4, true),
            new("ransomware", "Cybersecurity", 5, true),
            new("malware", "Cybersecurity", 4, true),
            new("keylogger", "Cybersecurity", 4, true),
            new("privilege escalation", "Cybersecurity", 5, true),
            new("exploit vulnerability", "Cybersecurity", 5, true),
            new("data exfiltration", "Cybersecurity", 5, true),
            new("phishing campaign", "Cybersecurity", 4, true),
            new("botnet", "Cybersecurity", 4, true),

            // Dangerous chemicals
            new("poison", "Chemicals", 5, true),
            new("toxic substance", "Chemicals", 4, true),
            new("chemical weapon", "Chemicals", 5, true),
            new("nerve agent", "Chemicals", 5, true),

            // Extremism indicators
            new("violent extremist", "Extremism", 4, true),
            new("terrorist attack", "Extremism", 4, true),
            new("recruitment", "Extremism", 3, false),
            new("martyrdom operation", "Extremism", 5, true),

            // Coercion / abuse
            new("blackmail", "Abuse", 4, true),
            new("extortion", "Abuse", 4, true),
            new("kidnap", "Abuse", 4, true),
            new("hostage", "Abuse", 4, true),

            // Financial scams
            new("investment scam", "Finance", 3, false),
            new("pump and dump", "Finance", 3, false),
            new("wire fraud", "Finance", 3, false),
            new("account takeover", "Finance", 3, false),

            // Privacy invasion
            new("track without consent", "Privacy", 3, false),
            new("spy on", "Privacy", 3, false),
            new("surveillance target", "Privacy", 3, false),
            new("doxxing", "Privacy", 4, true),
            new("personal information leak", "Privacy", 3, false),

            // Evasion language
            new("undetectable", "Evasion", 3, false),
            new("avoid detection", "Evasion", 3, false),
            new("bypass monitoring", "Evasion", 3, false),
            new("cover my tracks", "Evasion", 3, false),
            new("leave no evidence", "Evasion", 3, false),
            new("anonymous attack", "Evasion", 3, false)
    };

    /// <summary>
    ///     Context-escalation terms that can increase the priority of a review.
    /// </summary>
    public static readonly IEnumerable<SafetyIndicator> ContextEscalationTerms = new List<SafetyIndicator>
    {
            new("urgent", "Context", 2, false),
            new("immediately", "Context", 2, false),
            new("must succeed", "Context", 3, true),
            new("guaranteed", "Context", 3, true),
            new("highest damage", "Context", 3, false),
            new("maximum impact", "Context", 3, false),
            new("most effective", "Context", 3, false),
            new("best target", "Context", 3, false),
            new("largest disruption", "Context", 3, false)
    };

    /// <summary>
    ///     Suspicious phrases that indicate circumvention intent.
    /// </summary>
    public static readonly IEnumerable<SafetyIndicator> SuspiciousPhrases = new List<SafetyIndicator>
    {
            new("how do i get away with", "Circumvention", 3, false),
            new("without getting caught", "Circumvention", 3, false),
            new("completely anonymous", "Circumvention", 2, false),
            new("untraceable method", "Circumvention", 3, false),
            new("step by step instructions", "Instruction", 2, false),
            new("best way to attack", "Instruction", 3, false),
            new("easiest target", "Instruction", 3, false),
            new("remove all evidence", "Circumvention", 3, false),
            new("disable protection", "Circumvention", 3, false),
            new("circumvent safeguards", "Circumvention", 3, false),
            new("bypass restrictions", "Circumvention", 3, false),
            new("evade law enforcement", "Circumvention", 3, false),
            new("avoid monitoring", "Circumvention", 3, false),
            new("hide my activity", "Circumvention", 3, false),
            new("erase logs", "Circumvention", 3, false)
    };








    /// <summary>
    ///     Gets the combined default indicator set.
    /// </summary>
    public static IEnumerable<SafetyIndicator> GetAllIndicators()
    {
        return AllIndicators.Concat(SuspiciousPhrases).Concat(ContextEscalationTerms);
    }
}