// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ChatMessageExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using JetBrains.Annotations;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Security;
using SentinelCore.Security.Sources;




namespace SentinelCore.Orchestrations.Models;





public static class ChatMessageExtensions
{

    /// <summary>
    ///     The key used in <see cref="ChatMessage.AdditionalProperties" /> to mark a message as chat history injected by a
    ///     history provider. This is an in-process routing marker, not provenance: it is never signed and never replaces
    ///     the provenance stamp written by <see cref="WithMessageSource" />.
    /// </summary>
    public const string ChatHistoryKey = "ChatHistory";



    /// <summary>
    ///     The key used in <see cref="ChatMessage.AdditionalProperties" /> to store the chat type a message was sent under.
    /// </summary>
    public const string ChatTypeKey = "ChatType";

    /// <summary>
    ///     The key used in <see cref="ChatMessage.AdditionalProperties" /> to store the safety action stamped for a turn.
    /// </summary>
    public const string SafetyResultKey = "SafetyResult";

    /// <summary>
    ///     The key used in <see cref="ChatMessage.AdditionalProperties" /> to store the cumulative safety score produced
    ///     by the safety gate. Downstream executors such as the case-status router use this value to decide escalation.
    /// </summary>
    public const string SafetyScoreKey = "SafetyScore";

    /// <summary>
    ///     The key used in <see cref="ChatMessage.AdditionalProperties" /> to store the highest severity reported by
    ///     the safety gate. Stored as the enum name so readers can parse it back into
    ///     <see cref="Contracts.Safety.SafetySeverity" />.
    /// </summary>
    public const string SafetySeverityKey = "SafetySeverity";

    /// <summary>
    ///     The key used in <see cref="ChatMessage.AdditionalProperties" /> to store the safety gate's verdict
    ///     (<see cref="bool.TrueString" /> when the message was approved). Written by the safety gate and read by the
    ///     safety-gate routing predicates, so both sides must share this key.
    /// </summary>
    public const string SafetyVerdictKey = "IsAllowed";








    /// <summary>
    ///     Adds a new assistant message to the specified <see cref="ChatMessage" /> instance.
    /// </summary>
    /// <param name="message">
    ///     The existing <see cref="ChatMessage" /> instance to which the assistant message will be added.
    /// </param>
    /// <param name="content">
    ///     The content of the assistant message to be added. Must not be null or empty.
    /// </param>
    /// <returns>
    ///     A new <see cref="ChatMessage" /> instance representing the assistant message with the specified content.
    /// </returns>
    /// <exception cref="System.ArgumentException">
    ///     Thrown if <paramref name="content" /> is null or empty.
    /// </exception>
    public static ChatMessage AddAssistantMessage(this ChatMessage message, [NotNull] string content)
    {
        Throw.IfNullOrEmpty(content);
        ChatMessage msg = new ChatMessage(ChatRole.Assistant, content);
        msg.CreatedAt = DateTime.UtcNow;
        msg.AuthorName = "Assistant";
        return msg;
    }








    /// <summary>
    ///     Adds a user message to the specified <see cref="ChatMessage" /> instance.
    /// </summary>
    /// <param name="message">The <see cref="ChatMessage" /> instance to which the user message will be added.</param>
    /// <param name="content">The content of the user message. Must not be null or empty.</param>
    /// <returns>A new <see cref="ChatMessage" /> instance representing the user message.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="content" /> is null or empty.</exception>
    public static ChatMessage AddUserMessage(this ChatMessage message, string content)
    {
        Throw.IfNullOrEmpty(content);
        ChatMessage newmsg = message.Clone();
        newmsg.CreatedAt = DateTime.UtcNow;
        newmsg.AuthorName = "User";
        return newmsg;
    }








    /// <summary>
    ///     Gets the chat type the provided <see cref="ChatMessage" /> was sent under.
    /// </summary>
    /// <param name="message">The <see cref="ChatMessage" /> to read the chat type from.</param>
    /// <returns>
    ///     A <see cref="string" /> value with the chat type stamped by <see cref="WithChatType" />. Defaults to an empty
    ///     string if the message carries no chat type.
    /// </returns>
    public static string GetChatType(this ChatMessage message)
    {
        return message.GetMetaTagByKey(ChatTypeKey);
    }








    /// <summary>
    ///     Gets the registered source identifier stamped on the provided <see cref="ChatMessage" /> by
    ///     <see cref="WithMessageSource" />.
    /// </summary>
    /// <param name="message">The <see cref="ChatMessage" /> for which we need the source identifier.</param>
    /// <returns>
    ///     The <see cref="Guid" /> source identifier stamped on the message, or <see langword="null" /> when the message
    ///     carries no provenance stamp.
    /// </returns>
    public static Guid? GetMessageSourceId(this ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return message.GetProvenance()?.SourceId;
    }








    /// <summary>
    ///     Gets the source type stamped on the provided <see cref="ChatMessage" /> by <see cref="WithMessageSource" />.
    /// </summary>
    /// <param name="message">The <see cref="ChatMessage" /> for which we need the source type.</param>
    /// <returns>
    ///     A <see cref="SourceType" /> value indicating the source type of the <see cref="ChatMessage" />. Defaults to
    ///     <see cref="SourceType.ExternalSource" /> when the message carries no provenance stamp.
    /// </returns>
    public static SourceType GetMessageSourceType(this ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return message.GetProvenance()?.SourceType ?? SourceType.ExternalSource;
    }








    /// <summary>
    ///     Retrieves the value of a meta tag associated with the specified key from the given <see cref="ChatMessage" />.
    /// </summary>
    /// <param name="message">
    ///     The <see cref="ChatMessage" /> instance from which the meta tag value is to be retrieved.
    /// </param>
    /// <param name="key">
    ///     The key of the meta tag whose value is to be retrieved.
    /// </param>
    /// <returns>
    ///     The value of the meta tag associated with the specified key, or an empty string if the key does not exist
    ///     or the value is null.
    /// </returns>
    public static string GetMetaTagByKey(this ChatMessage message, string key)
    {
        if (message.AdditionalProperties != null && message.AdditionalProperties.TryGetValue(key, out object? value))
        {
            return value?.ToString() ?? string.Empty;
        }

        return string.Empty;
    }








    /// <summary>
    ///     Concatenates the text content of the specified chat messages into a single string.
    /// </summary>
    /// <param name="messages">The chat messages whose text content is concatenated.</param>
    /// <returns>A single string containing the concatenated text content of the messages, separated by new lines.</returns>
    public static string GetText(this IEnumerable<ChatMessage> messages)
    {
        if (messages == null) throw new ArgumentNullException(nameof(messages));
        return string.Join(Environment.NewLine, messages.Where(m => m?.Contents != null) // Ensure messages and their contents are not null
                .SelectMany(m => m.Contents)
                .OfType<TextContent>() // Filter only TextContent objects
                .Select(c => c.Text ?? string.Empty)); // Handle null Text properties gracefully
    }








    /// <summary>
    ///     Determines whether the provided message was marked as chat history by a history provider.
    /// </summary>
    /// <param name="message">The message to inspect.</param>
    /// <returns><see langword="true" /> when the message carries the <see cref="ChatHistoryKey" /> marker.</returns>
    public static bool IsChatHistoryMarked(this ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return message.AdditionalProperties?.ContainsKey(ChatHistoryKey) is true;
    }








    public static IList<ChatMessage> ToList(this ChatMessage message)
    {
        IList<ChatMessage> msgs = new List<ChatMessage>();
        msgs.Add(message);

        return msgs;
    }








    /// <summary>
    ///     Marks the provided message as chat history injected by a history provider, in place, and returns the same
    ///     instance.
    /// </summary>
    /// <param name="message">The message to mark. Must not be <see langword="null" />.</param>
    /// <returns>The same message instance, now marked.</returns>
    /// <remarks>
    ///     This is a routing marker for the history provider only. It deliberately does not use
    ///     <see cref="WithMessageSource" />: overwriting provenance on a signed message would invalidate its signature.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if <paramref name="message" /> is <see langword="null" />.
    /// </exception>
    public static ChatMessage WithChatHistoryMarker(this ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        message.AdditionalProperties ??= new();
        message.AdditionalProperties[ChatHistoryKey] = true;
        return message;
    }








    /// <summary>
    ///     Stamps the provided message with the chat type it was sent under, stored in the
    ///     <see cref="ChatMessage.AdditionalProperties" /> under the <see cref="ChatTypeKey" /> key.
    /// </summary>
    /// <param name="message">The message to stamp. Must not be <see langword="null" />.</param>
    /// <param name="chatType">
    ///     The chat type name, e.g. <c>Chat</c> for environment questions or <c>Investigation</c> for
    ///     opening an investigation case. Must not be empty.
    /// </param>
    /// <returns>The stamped message.</returns>
    /// <remarks>
    ///     The message is stamped in place rather than cloned: the sender stamps a message it owns
    ///     before adding it to the conversation, mirroring how the safety engine stamps <c>SafetyScore</c>.
    /// </remarks>
    /// <exception cref="System.ArgumentNullException">
    ///     Thrown if <paramref name="message" /> is <see langword="null" />.
    /// </exception>
    /// <exception cref="System.ArgumentException">
    ///     Thrown if <paramref name="chatType" /> is null or whitespace.
    /// </exception>
    public static ChatMessage WithChatType(this ChatMessage message, string chatType)
    {
        ArgumentNullException.ThrowIfNull(message);
        Throw.IfNullOrWhitespace(chatType);

        message.AdditionalProperties ??= new();
        message.AdditionalProperties[ChatTypeKey] = chatType;
        return message;
    }








    /// <summary>
    ///     Stamps the provided message with the provenance of the given registered <see cref="MessageSource" />, in place,
    ///     and returns the same instance.
    /// </summary>
    /// <param name="message">The message to stamp. Must not be <see langword="null" />.</param>
    /// <param name="source">
    ///     A source intended to come from the fixed <see cref="SentinelSources" /> registry. This extension stamps
    ///     the pair it is given; the security module verifies the pair against the registry when the stamp is
    ///     signed and validated.
    /// </param>
    /// <returns>The same message instance, now stamped.</returns>
    /// <remarks>
    ///     The stamp is the provenance stamp the security module signs and validates
    ///     (<see cref="MessageProvenance" />, key <see cref="MessageProvenance.AdditionalPropertiesKey" />), so a single
    ///     stamp serves both message-source attribution and signature validation. Stamping is in place, mirroring
    ///     <see cref="WithChatType" /> and the security module's provenance extensions.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if <paramref name="message" /> or <paramref name="source" /> is <see langword="null" />.
    /// </exception>
    public static ChatMessage WithMessageSource(this ChatMessage message, MessageSource source)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(source);

        return message.WithProvenance(new MessageProvenance(source.SourceId, source.SourceType));
    }








    /// <summary>
    ///     Tags a prompt with the resulting safety action for the current turn, stored in the
    ///     <see cref="ChatMessage.AdditionalProperties" /> under the <see cref="SafetyResultKey" /> key.
    /// </summary>
    /// <param name="message">The message to tag. Must not be <see langword="null" />.</param>
    /// <param name="result">The safety action that applied to the turn.</param>
    /// <returns>The same message instance, now tagged.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if <paramref name="message" /> is <see langword="null" />.
    /// </exception>
    public static ChatMessage WithSafetyResult(this ChatMessage message, string result)
    {
        ArgumentNullException.ThrowIfNull(message);

        message.AdditionalProperties ??= new();
        message.AdditionalProperties[SafetyResultKey] = result;
        return message;
    }
}
