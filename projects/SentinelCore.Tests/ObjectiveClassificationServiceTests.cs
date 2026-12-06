// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ObjectiveClassificationServiceTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Events;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Services;




namespace SentinelCore.Tests;




/// <summary>
///     Verifies the classification service that turns an inbound signal into the investigation objective
///     that starts the evidence-gathering team.
/// </summary>
/// <remarks>
///     The service is exercised through a real <see cref="ChatClientAgent" />; only the model boundary
///     (<see cref="IChatClient" />) is scripted, so the production call path, the schema-bound agent call,
///     and the validation/retry contract are all live. A classifier whose provider ignores the requested
///     JSON schema is the scenario these tests exist for: the payload arrives wrapped in a Markdown fence
///     and the classification must still succeed.
/// </remarks>
[TestClass]
public sealed class ObjectiveClassificationServiceTests
{
    private const string SignalText = "Log Name: Microsoft-Windows-AppModel-Runtime/Admin\nEvent ID: 1000\nLevel: Error";

    private const string ValidObjectiveJson =
            """
            {
              "originalSignal": "Log Name: Microsoft-Windows-AppModel-Runtime/Admin",
              "signalSummary": "The app model runtime crashed while activating a packaged application.",
              "source": "Microsoft-Windows-AppModel-Runtime/Admin",
              "sourceType": "event log",
              "severity": "high",
              "escalate": false
            }
            """;




    /// <summary>
    ///     A provider that wraps the schema payload in a Markdown code fence is a formatting deviation, not a
    ///     contract violation: the classification must succeed so the investigation team is started.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_ResponseWrappedInJsonCodeFence_ReturnsSucceeded()
    {
        // Arrange
        (ObjectiveClassificationService service, _, _) = CreateService("```json\n" + ValidObjectiveJson + "\n```");

        // Act
        ClassificationOutcome outcome = await service.ClassifyAsync(Signal(), CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<ClassificationOutcome.Succeeded>(outcome, $"A fenced JSON payload must be accepted; the service returned {outcome}.");

        InvestigationObjective objective = ((ClassificationOutcome.Succeeded)outcome).Objective;
        Assert.AreEqual("The app model runtime crashed while activating a packaged application.", objective.SignalSummary, "The fenced payload must be deserialized without losing its content.");
        Assert.AreEqual("event log", objective.SourceType, "The fenced payload must be deserialized without losing its content.");
    }




    /// <summary>
    ///     A provider that prefixes the payload with prose and closes the fence after it must still classify.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_ResponseWrappedInProseAndCodeFence_ReturnsSucceeded()
    {
        // Arrange
        (ObjectiveClassificationService service, _, _) = CreateService("Here is the objective you asked for:\n\n```json\n" + ValidObjectiveJson + "\n```\n\nLet me know if you need anything else.");

        // Act
        ClassificationOutcome outcome = await service.ClassifyAsync(Signal(), CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<ClassificationOutcome.Succeeded>(outcome, $"A payload surrounded by prose must be accepted; the service returned {outcome}.");
    }




    /// <summary>
    ///     An unusable first response must be corrected exactly once: the corrective retry is the service's
    ///     whole recovery story, so an unparseable response has to reach it instead of short-circuiting to a
    ///     rejected classification.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_FirstResponseIsNotJson_RetriesOnceWithCorrectiveInstruction()
    {
        // Arrange
        (ObjectiveClassificationService service, _, ScriptedChatClient chatClient) = CreateService("I am unable to classify this signal.", ValidObjectiveJson);

        // Act
        ClassificationOutcome outcome = await service.ClassifyAsync(Signal(), CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<ClassificationOutcome.Succeeded>(outcome, $"The corrective retry must recover from an unusable first response; the service returned {outcome}.");
        Assert.AreEqual(2, chatClient.CallCount, "An unusable response must be followed by exactly one corrective retry.");

        IReadOnlyList<ChatMessage> retry = chatClient.Requests[1];
        Assert.AreEqual(ChatRole.User, retry[^1].Role, "The retry must restate the contract as a user instruction.");
        StringAssert.Contains(retry[^1].Text, "JSON object", "The retry must tell the model what shape to answer with.");
    }




    /// <summary>
    ///     When both attempts are unusable the service must reject with a reason that names the real problem,
    ///     because the halt notice shown to the operator is built from it.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_BothResponsesAreNotJson_ReturnsRejectedAfterOneRetry()
    {
        // Arrange
        (ObjectiveClassificationService service, _, ScriptedChatClient chatClient) = CreateService("no json here", "still not json");

        // Act
        ClassificationOutcome outcome = await service.ClassifyAsync(Signal(), CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<ClassificationOutcome.Rejected>(outcome, $"Two unusable responses must reject the classification; the service returned {outcome}.");
        Assert.AreEqual(2, chatClient.CallCount, "The service must make exactly two attempts and then stop.");

        string reason = ((ClassificationOutcome.Rejected)outcome).Reason;
        StringAssert.Contains(reason, "JSON", "The rejection reason must tell the operator that the model did not answer with JSON.");
    }




    /// <summary>
    ///     A payload that parses but leaves a required field empty must be corrected once, exactly like an
    ///     unparseable payload.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_FirstResponseOmitsRequiredField_RetriesOnce()
    {
        // Arrange
        string incomplete = """{ "originalSignal": "Log Name: Microsoft-Windows-AppModel-Runtime/Admin", "signalSummary": "  " }""";
        (ObjectiveClassificationService service, _, ScriptedChatClient chatClient) = CreateService(incomplete, ValidObjectiveJson);

        // Act
        ClassificationOutcome outcome = await service.ClassifyAsync(Signal(), CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<ClassificationOutcome.Succeeded>(outcome, $"An empty required field must be corrected by the retry; the service returned {outcome}.");
        Assert.AreEqual(2, chatClient.CallCount, "An empty required field must be followed by exactly one corrective retry.");
    }




    /// <summary>
    ///     A signal with no text can never produce an objective, so the model must not be called at all.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_SignalWithoutText_RejectsWithoutCallingTheModel()
    {
        // Arrange
        (ObjectiveClassificationService service, _, ScriptedChatClient chatClient) = CreateService(ValidObjectiveJson);

        // Act
        ClassificationOutcome outcome = await service.ClassifyAsync(new ChatMessage(ChatRole.User, "   "), CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<ClassificationOutcome.Rejected>(outcome, "A signal without text cannot be classified.");
        Assert.AreEqual(0, chatClient.CallCount, "The model must not be called when there is nothing to classify.");
    }




    /// <summary>
    ///     The service must ask the factory for a schema-bound agent, because that request is what makes a
    ///     compliant provider answer with a bare JSON object.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifyAsync_RequestsSchemaBoundClassifierAgent()
    {
        // Arrange
        (ObjectiveClassificationService service, ScriptedAgentFactory factory, _) = CreateService(ValidObjectiveJson);

        // Act
        await service.ClassifyAsync(Signal(), CancellationToken.None);

        // Assert
        Assert.IsNotNull(factory.RequestedFormat, "The classifier must be constrained to the objective schema.");
        Assert.IsNotNull(factory.RequestedFormat.Schema, "The requested format must carry the generated schema.");
        StringAssert.Contains(factory.RequestedFormat.Schema.Value.GetRawText(), "originalSignal", "The requested schema must describe the investigation objective.");
    }




    /// <summary>
    ///     Builds the service under test over a real agent backed by a scripted model boundary.
    /// </summary>
    /// <param name="responses">The classifier responses, in the order the attempts consume them.</param>
    /// <returns>The service, the factory that built the agent, and the scripted model boundary.</returns>
    private static (ObjectiveClassificationService Service, ScriptedAgentFactory Factory, ScriptedChatClient ChatClient) CreateService(params string[] responses)
    {
        ScriptedChatClient chatClient = new(responses);
        ScriptedAgentFactory factory = new(chatClient);
        SystemReporter reporter = new(NullLoggerFactory.Instance, new SentinelCoreEvents());
        ObjectiveClassificationService service = new(factory, reporter, NullLogger<ObjectiveClassificationService>.Instance);

        return (service, factory, chatClient);
    }




    /// <summary>
    ///     The signal the classifier receives in production: a Windows event-log entry.
    /// </summary>
    private static ChatMessage Signal()
    {
        return new ChatMessage(ChatRole.User, SignalText);
    }




    /// <summary>
    ///     The model boundary: answers each call from a script and records what it was asked.
    /// </summary>
    private sealed class ScriptedChatClient : IChatClient
    {
        private readonly Queue<string> _responses;




        public ScriptedChatClient(params string[] responses)
        {
            _responses = new Queue<string>(responses);
        }




        /// <summary>
        ///     Gets the requests the agent issued, in order.
        /// </summary>
        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];




        /// <summary>
        ///     Gets the number of model calls the service made.
        /// </summary>
        public int CallCount => Requests.Count;




        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add([.. messages]);

            string text = _responses.Count > 0
                    ? _responses.Dequeue()
                    : throw new InvalidOperationException("The classifier was called more times than the test scripted.");

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)) { ResponseId = Guid.NewGuid().ToString("N") });
        }




        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("Classification is a non-streaming call.");
        }




        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            return null;
        }




        public void Dispose()
        {
        }
    }




    /// <summary>
    ///     Stands in for the agent factory, which is a composition seam over model providers, tool catalogues,
    ///     and presets; the classifier is built from the real <see cref="ChatClientAgent" /> over the scripted
    ///     model boundary so the service exercises its production call path.
    /// </summary>
    private sealed class ScriptedAgentFactory : ISentinelAgentFactory
    {
        private readonly IChatClient _chatClient;




        public ScriptedAgentFactory(IChatClient chatClient)
        {
            _chatClient = chatClient;
        }




        /// <summary>
        ///     Gets the JSON schema format the service asked the factory to enforce.
        /// </summary>
        public ChatResponseFormatJson? RequestedFormat { get; private set; }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, AgentToolSelection toolSelection, string? taskInstructions, ChatResponseFormat? forJsonSchema = null, CancellationToken cancellationToken = default)
        {
            RequestedFormat = forJsonSchema as ChatResponseFormatJson;

            AIAgent agent = new ChatClientAgent(_chatClient, instructions: taskInstructions, name: "Classifier", description: "Test classifier");

            return Task.FromResult(agent);
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string? taskInstructions, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string? taskInstructions, ChatResponseFormatJson? forJsonSchema, CancellationToken token)
        {
            throw new NotSupportedException("The classification service uses the tool-selection overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription, string taskInstructions)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, AgentToolSelection toolSelection, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription, AgentToolSelection toolSelection)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription, string? taskInstructions, AgentToolSelection toolSelection)
        {
            throw new NotSupportedException("The classification service uses the schema-bound overload.");
        }




        public void RefreshToolCache()
        {
            throw new NotSupportedException("The classification service does not refresh the tool cache.");
        }
    }
}
