// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ContextProbeProvider.cs
// Author: Kyle L. Crowder
// Build Num:  121010



using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;




namespace SentinelCore.Orchestrations.Providers;





/// <summary>
///     Diagnostic-only context provider that records every AI model invocation of the agent it is attached to, so
///     conversation-context bloat inside the Magentic sub-workflow can be identified in the debugger at runtime.
/// </summary>
/// <remarks>
///     <para>
///         Attach one instance per agent (presets declare it via <c>AgentPresetDefinition.ChatProvider</c>, or create
///         it directly with <c>new ContextProbeProvider()</c>). From any breakpoint the registry is reachable through
///         <see cref="All" /> (Watch window: <c>ContextProbeProvider.All</c>). Each recorded call snapshots the exact
///         request payload assembled for the model, per-message and per-content serialized sizes, and the live agent
///         session so <c>Session.StateBag</c> (the chat history provider state) can be expanded in place.
///     </para>
///     <para>
///         The probe is inert by design: it returns no messages, instructions, or tools (base implementations only),
///         stores nothing in the session state bag, and replaces no chat history provider. The default
///         <c>InMemoryChatHistoryProvider</c> continues to own session history exactly as before, so any bloat
///         observed here is the bloat the model already sees. Call <see cref="Reset" /> to clear between runs and
///         <see cref="BuildReport" /> (Immediate window) for a compact per-agent, per-call size summary.
///     </para>
/// </remarks>
public sealed class ContextProbeProvider : MessageAIContextProvider
{

    private readonly Lock _lock = new();
    private static readonly ConcurrentDictionary<string, ContextProbeProvider> Registry = new(StringComparer.Ordinal);

    private static int _instanceCounter;

    private static int _sequence;








    /// <summary>
    ///     Creates and registers a probe. The agent name is resolved from the first recorded invocation, so presets
    ///     can declare <c>ChatProvider = new ContextProbeProvider()</c> without knowing the concrete agent name.
    /// </summary>
    public ContextProbeProvider()
    {
        AgentName = "unresolved";
        Registry[$"probe#{Interlocked.Increment(ref _instanceCounter)}"] = this;
    }








    private ContextProbeProvider(string agentName)
    {
        AgentName = agentName;
    }








    /// <summary>
    ///     Gets the agent name the probe records for; "unresolved" until the first invocation supplies the
    ///     concrete agent name.
    /// </summary>
    public string AgentName { get; private set; }



    /// <summary>Gets all probes currently attached to agents, keyed by registration id.</summary>
    public static IReadOnlyDictionary<string, ContextProbeProvider> All
    {
        get => Registry;
    }



    /// <summary>Gets the recorded invocation snapshots, in invocation order.</summary>
    /// <remarks>
    ///     The <c>Invoked</c> phase record carries the exact accumulated request payload (user input + chat history +
    ///     any provider context) that was sent to the model for that invocation.
    /// </remarks>
    public List<ContextProbeCall> Calls { get; } = [];








    /// <inheritdoc />
    protected override ValueTask<IEnumerable<ChatMessage>> ProvideMessagesAsync(InvokingContext context, CancellationToken cancellationToken = default)
    {
        // MAF 1.28 metadata annotates Agent and Session as nullable on the context types; the
        // record pipeline already tolerates unresolved names and a null session.
        Record("Invoking", context.Agent.Name ?? AgentName, context.Session, context.RequestMessages, null, null);

        return base.ProvideMessagesAsync(context, cancellationToken);
    }








    /// <inheritdoc />
    protected override ValueTask StoreAIContextAsync(InvokedContext context, CancellationToken cancellationToken = default)
    {
        Record("Invoked", context.Agent?.Name ?? AgentName, context.Session, context.RequestMessages, context.ResponseMessages, context.InvokeException?.GetType().Name);

        return base.StoreAIContextAsync(context, cancellationToken);
    }








    /// <summary>
    ///     Builds a compact report of all recorded calls; suitable for the Immediate window or a log write.
    /// </summary>
    /// <returns>A per-agent, per-call summary with the largest request messages of each agent's largest call.</returns>
    public static string BuildReport()
    {
        StringBuilder report = new();

        foreach (ContextProbeProvider probe in Registry.Values.OrderBy(static p => p.AgentName, StringComparer.Ordinal))
        {
            report.AppendLine($"=== {probe.AgentName}: {probe.Calls.Count} recorded call(s) ===");

            foreach (ContextProbeCall call in probe.Calls)
            {
                report.AppendLine(call.ToString());
            }

            ContextProbeCall? largest = probe.Calls.OrderByDescending(static c => c.RequestChars).FirstOrDefault();
            if (largest is not null)
            {
                report.AppendLine("Largest request messages in that agent's largest call:");
                foreach (ProbeMessage message in largest.RequestMessages.OrderByDescending(static m => m.Chars).Take(10))
                {
                    report.AppendLine($"  {message}");
                }
            }
        }

        return report.ToString();
    }








    /// <summary>Removes all recorded calls from this probe.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            Calls.Clear();
        }
    }








    private static string Describe(AIContent content) => content switch
    {
            TextContent text => text.Text ?? string.Empty,
            TextReasoningContent reasoning => reasoning.Text ?? string.Empty,
            FunctionCallContent call => $"{call.Name}({SafeJson(call.Arguments)})",
            FunctionResultContent result => SafeText(result),
            _ => SafeJson(content)
    };








    /// <summary>Gets or adds the probe registered for the named agent.</summary>
    /// <param name="agentName">The agent name the probe is keyed by.</param>
    /// <returns>The probe instance for <paramref name="agentName" />.</returns>
    public static ContextProbeProvider GetOrAdd(string agentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentName);

        return Registry.GetOrAdd(agentName, static name => new ContextProbeProvider(name));
    }








    /// <summary>Serializes the value with the AI-aware JSON options; its raw text length is a faithful wire-size proxy.</summary>
    private static long JsonChars(object value)
    {
        try
        {
            return JsonSerializer.SerializeToElement(value, AIJsonUtilities.DefaultOptions).GetRawText().Length;
        }
        catch (Exception)
        {
            // Measurement must never break the invocation it observes; -1 marks an unmeasurable value.
            return -1;
        }
    }








    private void Record(string phase, string agent, AgentSession? session, IEnumerable<ChatMessage> requestMessages, IEnumerable<ChatMessage>? responseMessages, string? failure)
    {
        if (AgentName == "unresolved" && !string.IsNullOrWhiteSpace(agent))
        {
            AgentName = agent;
        }

        List<ProbeMessage> request = [.. requestMessages.Select(SnapshotMessage)];
        List<ProbeMessage>? response = responseMessages is null ? null : [.. responseMessages.Select(SnapshotMessage)];

        ContextProbeCall call = new()
        {
                Sequence = Interlocked.Increment(ref _sequence),
                Agent = agent,
                Phase = phase,
                Failure = failure,
                RequestMessages = request,
                ResponseMessages = response,
                Session = session
        };

        lock (_lock)
        {
            Calls.Add(call);
        }
    }








    /// <summary>Clears every recorded call, keeping the registered probe instances.</summary>
    public static void Reset()
    {
        foreach (ContextProbeProvider probe in Registry.Values)
        {
            probe.Clear();
        }

        _sequence = 0;
    }








    private static string SafeJson(object? value)
    {
        try
        {
            return value is null ? string.Empty : JsonSerializer.Serialize(value, AIJsonUtilities.DefaultOptions);
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }








    private static string SafeText(FunctionResultContent result)
    {
        try
        {
            return result.Result is JsonElement json ? json.GetRawText() : result.Result?.ToString() ?? string.Empty;
        }
        catch (Exception)
        {
            return SafeJson(result);
        }
    }








    private static ProbeMessage SnapshotMessage(ChatMessage message, int index)
    {
        List<ProbeContent> contents = [];
        int contentIndex = 0;

        foreach (AIContent content in message.Contents)
        {
            contents.Add(new ProbeContent { Index = contentIndex++, TypeName = content.GetType().Name, Chars = JsonChars(content), Text = Describe(content) });
        }

        return new ProbeMessage
        {
                Index = index,
                Role = message.Role.ToString(),
                AuthorName = message.AuthorName,
                Chars = JsonChars(message),
                Text = message.Text ?? string.Empty,
                Contents = contents
        };
    }
}





/// <summary>Snapshot of a single model invocation recorded by <see cref="ContextProbeProvider" />.</summary>
public sealed class ContextProbeCall
{

    /// <summary>Gets the name of the agent that was invoked.</summary>
    public required string Agent { get; init; }

    /// <summary>Gets the exception type name when the invocation failed; otherwise <see langword="null" />.</summary>
    public string? Failure { get; init; }

    /// <summary>
    ///     Gets the lifecycle phase: <c>Invoking</c> is the filtered turn input before chat history is merged;
    ///     <c>Invoked</c> is the final request payload sent to the model.
    /// </summary>
    public required string Phase { get; init; }

    /// <summary>Gets the total serialized request size in characters (token proxy).</summary>
    public long RequestChars
    {
        get => RequestMessages.Sum(static m => m.Chars);
    }

    /// <summary>Gets the request message snapshots.</summary>
    public required IReadOnlyList<ProbeMessage> RequestMessages { get; init; }

    /// <summary>Gets the total serialized response size in characters (token proxy).</summary>
    public long ResponseChars
    {
        get => ResponseMessages?.Sum(static m => m.Chars) ?? 0;
    }

    /// <summary>Gets the response message snapshots when the invocation succeeded.</summary>
    public IReadOnlyList<ProbeMessage>? ResponseMessages { get; init; }

    /// <summary>Gets the global, cross-agent invocation sequence number.</summary>
    public required int Sequence { get; init; }

    /// <summary>
    ///     Gets the live agent session whose <c>StateBag</c> holds the chat history provider state. May be
    ///     <see langword="null" /> — MAF 1.28 metadata annotates context sessions as nullable.
    /// </summary>
    public AgentSession? Session { get; init; }








    /// <inheritdoc />
    public override string ToString() =>
            $"#{Sequence} {Phase} {Agent}: {RequestMessages.Count} request messages, {RequestChars:N0} chars" + (ResponseMessages is null ? string.Empty : $", {ResponseMessages.Count} response messages, {ResponseChars:N0} chars") + (Failure is null ? string.Empty : $", FAILED ({Failure})");
}





/// <summary>Snapshot of a single chat message, sized by its serialized form.</summary>
public sealed class ProbeMessage
{

    /// <summary>Gets the author name when the message carries one.</summary>
    public string? AuthorName { get; init; }

    /// <summary>Gets the serialized message size in characters (token proxy).</summary>
    public required long Chars { get; init; }

    /// <summary>Gets the per-content snapshots, including tool call and tool result payloads.</summary>
    public required IReadOnlyList<ProbeContent> Contents { get; init; }

    /// <summary>Gets the position of the message in the request or response list.</summary>
    public required int Index { get; init; }

    /// <summary>Gets the message role.</summary>
    public required string Role { get; init; }

    /// <summary>Gets the concatenated text of the message's text contents.</summary>
    public required string Text { get; init; }








    /// <inheritdoc />
    public override string ToString() =>
            $"[{Index}] {Role}{(string.IsNullOrEmpty(AuthorName) ? string.Empty : $" ({AuthorName})")} {Chars:N0} chars: {ProbeText.Preview(Text)}";
}





/// <summary>Snapshot of a single AI content item within a message.</summary>
public sealed class ProbeContent
{

    /// <summary>Gets the serialized content size in characters (token proxy).</summary>
    public required long Chars { get; init; }

    /// <summary>Gets the position of the content item within its message.</summary>
    public required int Index { get; init; }

    /// <summary>Gets the best-effort readable payload of the content item.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the concrete content type name, e.g. <c>FunctionResultContent</c>.</summary>
    public required string TypeName { get; init; }








    /// <inheritdoc />
    public override string ToString() => $"[{Index}] {TypeName} {Chars:N0} chars: {ProbeText.Preview(Text)}";
}





internal static class ProbeText
{
    internal static string Preview(string text, int max = 160) => text.Length <= max ? text : text[..max] + "…";
}