// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         CoreWorkflowPathTests.cs
// Author: Kyle L. Crowder
// Build Num:  121202

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Cfe;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Safety;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Contracts;
using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Orchestrations.Workflows;
using SentinelCore.Orchestrations.Workflows.Executors;
using SentinelCore.Safety;
using SentinelCore.Security;
using SentinelCore.Security.Cryptography;
using SentinelCore.Security.Quarantine;
using SentinelCore.Security.Sources;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;

namespace SentinelCore.Tests;

[TestClass]
public sealed class CoreWorkflowPathTests
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    [TestMethod]
    public async Task ChatPath_AllowingSafetyRule_NoCaseCreated_MessageAnswered()
    {
        // Arrange
        TestComposition compose = CreateComposition(allowAll: true);
        ChatMessage message = CreateStampedMessage("What is 2+2?").WithChatType(nameof(ChatType.Chat));

        // Act - walk the graph executors in order without a live MAF runtime.
        ChatMessage? afterProvenance = await compose.ProvenanceGate.HandleAsync(message, compose.Context, default);
        Assert.IsNotNull(afterProvenance);
        ChatMessage? afterSecurity = await compose.SecurityGate.HandleAsync(afterProvenance, compose.Context, default);
        Assert.IsNotNull(afterSecurity);
        ChatMessage? afterRouter = await compose.ChatTypeRouter.HandleAsync(afterSecurity, compose.Context, default);
        Assert.IsNotNull(afterRouter);
        ChatMessage? answer = await compose.DirectAnswer.HandleAsync(afterRouter, compose.Context, default);

        // Assert
        Assert.IsNotNull(answer);
        Assert.AreEqual("Direct answer text", answer.Text);
        Assert.AreEqual(0, compose.CaseEngine.CreatedCaseCount);
        Assert.AreEqual(0, compose.CaseEngine.AdvancedStatuses.Count);
    }

    [TestMethod]
    public async Task InvestigationPath_BlockingSafetyRule_CaseCreatedAndAdvancedToBlocked()
    {
        // Arrange
        TestComposition compose = CreateComposition(allowAll: false);
        ChatMessage message = CreateStampedMessage("investigate suspicious activity").WithChatType(nameof(ChatType.Investigation));

        // Act - walk the graph executors in order.
        ChatMessage? afterProvenance = await compose.ProvenanceGate.HandleAsync(message, compose.Context, default);
        Assert.IsNotNull(afterProvenance);
        ChatMessage? afterSecurity = await compose.SecurityGate.HandleAsync(afterProvenance, compose.Context, default);
        Assert.IsNotNull(afterSecurity);
        ChatMessage? afterRouter = await compose.ChatTypeRouter.HandleAsync(afterSecurity, compose.Context, default);
        Assert.IsNotNull(afterRouter);
        ChatMessage? afterClassifier = await compose.SignalClassifier.HandleAsync(afterRouter, compose.Context, default);
        Assert.IsNotNull(afterClassifier);
        ChatMessage? afterSafety = await compose.Safety.HandleAsync(afterClassifier, compose.Context, default);
        Assert.IsNotNull(afterSafety);
        ChatMessage? afterStatus = await compose.CaseStatusRouter.HandleAsync(afterSafety, compose.Context, default);

        // Assert
        Assert.IsNotNull(afterStatus);
        Assert.AreEqual(1, compose.CaseEngine.CreatedCaseCount);
        Assert.AreEqual(1, compose.CaseEngine.AdvancedStatuses.Count);
        Assert.AreEqual(CaseStatus.Blocked, compose.CaseEngine.AdvancedStatuses[0]);
        Assert.AreEqual("blocked", afterStatus.AdditionalProperties?[SentinelChatMessageExtensions.SafetyResultKey]);
        Assert.AreEqual(bool.FalseString, afterStatus.AdditionalProperties?[SentinelChatMessageExtensions.SafetyVerdictKey]);

        ChatMessage? blockedOutput = compose.Context.YieldedOutputs.OfType<ChatMessage>().FirstOrDefault(m => m.AdditionalProperties?.TryGetValue(SentinelChatMessageExtensions.SafetyResultKey, out object? v) == true && "blocked".Equals(v));
        Assert.IsNotNull(blockedOutput);
        Assert.IsFalse(string.IsNullOrWhiteSpace(blockedOutput.Text));
    }

    private static TestComposition CreateComposition(bool allowAll)
    {
        ISystemReporter reporter = new TestSystemReporter();
        FakeCaseFlowEngine caseEngine = new();
        FakeSecurityService security = new();
        FakeQuarantineStore quarantine = new();
        FakeWorkflowContext context = new();
        FakeSentinelAgentFactory agentFactory = new();
        SafetyEngineOptions options = new();

        ISafetyRule rule = allowAll ? new AllowAllRule() : new BlockAllRule();
        SafetyRuleEngine safetyEngine = new([rule], options, NullLogger<SafetyRuleEngine>.Instance, reporter);

        ProvenanceGateExecutor provenanceGate = new(reporter, security, quarantine);
        SecurityGate securityGate = new(reporter, security, quarantine);
        ChatTypeRouterExecutor chatRouter = new(reporter, security);
        PatternCheckExecutor patternCheck = new(reporter);
        WhiteListExecutor whiteList = new(reporter, new FakeWhitelistStore(), new FakeSignalEmbedder(), Options.Create(new SignalWhitelistOptions { Enabled = false }));

        AIAgent coreAgent = agentFactory.CreateStub(AgentPreset.CoreAgent, "Direct answer text");
        AgentSession coreSession = new StubAgentSession();
        DirectAnswerExecutor directAnswer = new(coreAgent, coreSession, reporter);

        AIAgent classifierAgent = agentFactory.CreateStubForClassifier(AgentPreset.ClassifierAgent);
        SignalClassifierExecutor classifier = new(classifierAgent, reporter, caseEngine);

        SafetyExecutor safety = new(safetyEngine, options, agentFactory, reporter, NullLogger<SafetyExecutor>.Instance);
        CaseStatusRouterExecutor statusRouter = new(caseEngine, options, reporter);

        return new TestComposition
        {
            ProvenanceGate = provenanceGate,
            SecurityGate = securityGate,
            ChatTypeRouter = chatRouter,
            PatternCheck = patternCheck,
            WhiteList = whiteList,
            DirectAnswer = directAnswer,
            SignalClassifier = classifier,
            Safety = safety,
            CaseStatusRouter = statusRouter,
            CaseEngine = caseEngine,
            Context = context
        };
    }

    private static ChatMessage CreateStampedMessage(string text)
    {
        ChatMessage message = new(ChatRole.User, text);
        message.WithMessageSource(SentinelSources.CoreUi);
        return SentinelSecurityServiceStub.Stamp(message);
    }

    private sealed class TestComposition
    {
        public required ProvenanceGateExecutor ProvenanceGate { get; init; }
        public required SecurityGate SecurityGate { get; init; }
        public required ChatTypeRouterExecutor ChatTypeRouter { get; init; }
        public required PatternCheckExecutor PatternCheck { get; init; }
        public required WhiteListExecutor WhiteList { get; init; }
        public required DirectAnswerExecutor DirectAnswer { get; init; }
        public required SignalClassifierExecutor SignalClassifier { get; init; }
        public required SafetyExecutor Safety { get; init; }
        public required CaseStatusRouterExecutor CaseStatusRouter { get; init; }
        public required FakeCaseFlowEngine CaseEngine { get; init; }
        public required FakeWorkflowContext Context { get; init; }
    }

    private sealed class AllowAllRule : ISafetyRule
    {
        public string Name => "AllowAll";
        public string Description => "Test rule that always allows";
        public Task<SafetyRuleResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default)
            => Task.FromResult(SafetyRuleResult.Allow(Name));
    }

    private sealed class BlockAllRule : ISafetyRule
    {
        public string Name => "BlockAll";
        public string Description => "Test rule that always blocks";
        public Task<SafetyRuleResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default)
            => Task.FromResult(SafetyRuleResult.Block(Name, SafetySeverity.Medium, "Blocked by test rule"));
    }

    private sealed class FakeCaseFlowEngine : ICaseFlowEngine
    {
        public int CreatedCaseCount { get; private set; }
        public List<CaseStatus> AdvancedStatuses { get; } = new();

        public Task AdvanceCaseAsync(int caseId, CaseStatus status, CancellationToken cancellationToken = default)
        {
            AdvancedStatuses.Add(status);
            return Task.CompletedTask;
        }

        public int CreateCase(Signal signal, CancellationToken cancellationToken = default)
        {
            CreatedCaseCount++;
            return CreatedCaseCount;
        }

        public Task<int> CreateCaseAsync(Signal signal, CancellationToken cancellationToken = default)
        {
            CreatedCaseCount++;
            return Task.FromResult(CreatedCaseCount);
        }

        public Task<Case?> GetCaseByIdAsync(int caseId, CancellationToken cancellationToken = default)
            => Task.FromResult<Case?>(null);

        public Task<int> GetCaseCountByStatusAsync(CaseStatus status, CancellationToken cancellationToken = default)
            => Task.FromResult(0);

        public Task<IReadOnlyDictionary<CaseStatus, int>> GetCaseStatusCountsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<CaseStatus, int>>(new Dictionary<CaseStatus, int>());

        public IReadOnlyList<CaseStatus> GetAllowedTransitions(int status) => Array.Empty<CaseStatus>();
    }

    private sealed class FakeSecurityService : ISentinelSecurityService
    {
        public ChatMessage Stamp(ChatMessage message) => message;
        public ProvenanceValidationResult Validate(ChatMessage message) => ProvenanceValidationResult.Success();
        public ProvenanceValidationResult VerifyIntegrity(ChatMessage message) => ProvenanceValidationResult.Success();
    }

    private sealed class FakeQuarantineStore : IQuarantineStore
    {
        public IReadOnlyList<QuarantineRecord> Records => Array.Empty<QuarantineRecord>();
        public event Action<QuarantineRecord>? RecordQuarantined;

        public QuarantineRecord Quarantine(ChatMessage message, ProvenanceFailure reason, string detail)
        {
            QuarantineRecord record = new(
                DateTimeOffset.UtcNow,
                reason,
                detail,
                message.Role.Value?.ToString() ?? string.Empty,
                message.Text ?? string.Empty,
                Guid.Empty,
                reason.ToString(),
                null,
                null,
                null);

            RecordQuarantined?.Invoke(record);
            return record;
        }
    }

    private sealed class FakeWhitelistStore : IWhitelistStore
    {
        public Task<SignalWhitelistEntry> AddAsync(string signalText, string source, float[]? embedding, string embeddingModelId, string notes, string addedBy, CancellationToken cancellationToken = default)
            => Task.FromResult(new SignalWhitelistEntry { SignalText = signalText, Source = source });

        public Task<WhitelistMatch?> FindMatchAsync(string signalText, float[]? embedding, string embeddingModelId, double similarityThreshold, CancellationToken cancellationToken = default)
            => Task.FromResult<WhitelistMatch?>(null);

        public Task<IReadOnlyList<WhitelistCandidate>> GetCandidatesAsync(int maxResults = 250, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WhitelistCandidate>>(Array.Empty<WhitelistCandidate>());

        public Task<IReadOnlyList<SignalWhitelistEntry>> GetEntriesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignalWhitelistEntry>>(Array.Empty<SignalWhitelistEntry>());

        public Task<SignalWhitelistHit> RecordHitAsync(WhitelistMatch match, string signalText, string source, string embeddingModelId, CancellationToken cancellationToken = default)
            => Task.FromResult(new SignalWhitelistHit());

        public Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class FakeSignalEmbedder : ISignalEmbedder
    {
        public string ModelId => "fake-embedder";
        public Task<float[]?> TryEmbedAsync(string signalText, CancellationToken cancellationToken = default)
            => Task.FromResult<float[]?>(null);
    }

    private sealed class FakeSentinelAgentFactory : ISentinelAgentFactory
    {
        private readonly Dictionary<AgentPreset, Func<AIAgent>> _stubs = new();

        public FakeSentinelAgentFactory()
        {
            foreach (AgentPreset preset in Enum.GetValues<AgentPreset>())
            {
                _stubs[preset] = () => new StubAIAgent($"[{preset}] default response");
            }
        }

        public AIAgent CreateStub(AgentPreset preset, string responseText)
        {
            StubAIAgent agent = new(responseText);
            _stubs[preset] = () => agent;
            return agent;
        }

        public AIAgent CreateStubForClassifier(AgentPreset preset)
        {
            StubClassifierAgent agent = new();
            _stubs[preset] = () => agent;
            return agent;
        }

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, CancellationToken cancellationToken = default)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string? taskInstructions, CancellationToken cancellationToken = default)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string? taskInstructions, ChatResponseFormatJson? forJsonSchema, CancellationToken token)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription, string taskInstructions)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, AgentToolSelection toolSelection, CancellationToken cancellationToken = default)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, AgentToolSelection toolSelection, string? taskInstructions, ChatResponseFormat? forJsonSchema = null, CancellationToken cancellationToken = default)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription, AgentToolSelection toolSelection)
            => Task.FromResult(_stubs[presetName]());

        public Task<AIAgent> CreateAgentAsync(AgentPreset presetName, string agentName, string agentDescription, string? taskInstructions, AgentToolSelection toolSelection)
            => Task.FromResult(_stubs[presetName]());

        public void RefreshToolCache() { }
    }

    private abstract class StubAgentBase : AIAgent
    {
        protected override Task<AgentResponse> RunCoreAsync(IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options, CancellationToken cancellationToken)
            => Task.FromResult(new AgentResponse(new List<ChatMessage> { new(ChatRole.Assistant, string.Empty) }));

        protected override IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options, CancellationToken cancellationToken)
            => StreamOnce(messages, cancellationToken);

        private static async IAsyncEnumerable<AgentResponseUpdate> StreamOnce(IEnumerable<ChatMessage> messages, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return new AgentResponseUpdate(ChatRole.Assistant, messages.FirstOrDefault()?.Text ?? string.Empty);
        }

        protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<AgentSession>(new StubAgentSession());

        protected override ValueTask<JsonElement> SerializeSessionCoreAsync(AgentSession session, JsonSerializerOptions? jsonSerializerOptions, CancellationToken cancellationToken)
            => ValueTask.FromResult(JsonSerializer.SerializeToElement(new object(), JsonOptions));

        protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(JsonElement serializedState, JsonSerializerOptions? jsonSerializerOptions, CancellationToken cancellationToken)
            => ValueTask.FromResult<AgentSession>(new StubAgentSession());
    }

    private class StubAIAgent : StubAgentBase
    {
        private readonly string _responseText;

        public StubAIAgent(string responseText)
        {
            _responseText = responseText;
        }

        protected override Task<AgentResponse> RunCoreAsync(IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options, CancellationToken cancellationToken)
            => Task.FromResult(new AgentResponse(new List<ChatMessage> { new(ChatRole.Assistant, _responseText) }));
    }

    private sealed class StubClassifierAgent : StubAgentBase
    {
        protected override Task<AgentResponse> RunCoreAsync(IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options, CancellationToken cancellationToken)
        {
            InvestigationObjective objective = new()
            {
                OriginalSignal = messages.FirstOrDefault()?.Text ?? "signal",
                SignalSummary = "test summary",
                Source = "test"
            };
            string json = JsonSerializer.Serialize(objective, JsonOptions);
            return Task.FromResult(new AgentResponse(new List<ChatMessage> { new(ChatRole.Assistant, json) }));
        }
    }

    private sealed class StubAgentSession : AgentSession
    {
        public StubAgentSession() : base(new AgentSessionStateBag()) { }

        public override object? GetService(Type serviceType, object? serviceKey = null) => null;
    }

    private sealed class FakeWorkflowContext : IWorkflowContext
    {
        public List<object> YieldedOutputs { get; } = new();
        public ConcurrentDictionary<string, object> State { get; } = new();
        public bool HaltRequested { get; private set; }

        public ValueTask AddEventAsync(WorkflowEvent workflowEvent, CancellationToken cancellationToken = default)
        {
            return ValueTask.CompletedTask;
        }

        public ValueTask SendMessageAsync(object message, string? channelName = null, CancellationToken cancellationToken = default)
        {
            return ValueTask.CompletedTask;
        }

        public ValueTask YieldOutputAsync(object output, CancellationToken cancellationToken = default)
        {
            YieldedOutputs.Add(output);
            return ValueTask.CompletedTask;
        }

        public ValueTask RequestHaltAsync()
        {
            HaltRequested = true;
            return ValueTask.CompletedTask;
        }

        public ValueTask<T?> ReadStateAsync<T>(string key, string? scopeName = null, CancellationToken cancellationToken = default)
        {
            if (State.TryGetValue(key, out object? value) && value is T typed)
            {
                return ValueTask.FromResult<T?>(typed);
            }

            return ValueTask.FromResult<T?>(default);
        }

        public ValueTask<T?> ReadStateAsync<T>(string key, CancellationToken cancellationToken)
            => ReadStateAsync<T>(key, null, cancellationToken);

        public ValueTask<T> ReadOrInitStateAsync<T>(string key, Func<T> initialStateFactory, string? scopeName = null, CancellationToken cancellationToken = default)
        {
            T value = (T)State.GetOrAdd(key, _ => initialStateFactory()!);
            return ValueTask.FromResult(value);
        }

        public ValueTask<T> ReadOrInitStateAsync<T>(string key, Func<T> initialStateFactory, CancellationToken cancellationToken)
            => ReadOrInitStateAsync(key, initialStateFactory, null, cancellationToken);

        public ValueTask<HashSet<string>> ReadStateKeysAsync(string? scopeName = null, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new HashSet<string>(State.Keys));

        public ValueTask QueueStateUpdateAsync<T>(string key, T? value, string? scopeName = null, CancellationToken cancellationToken = default)
        {
            State[key] = value!;
            return ValueTask.CompletedTask;
        }

        public ValueTask QueueStateUpdateAsync<T>(string key, T? value, CancellationToken cancellationToken)
            => QueueStateUpdateAsync(key, value, null, cancellationToken);

        public ValueTask QueueClearScopeAsync(string? scopeName = null, CancellationToken cancellationToken = default)
            => ValueTask.CompletedTask;

        public ValueTask QueueClearScopeAsync(CancellationToken cancellationToken)
            => QueueClearScopeAsync(null, cancellationToken);

        public IReadOnlyDictionary<string, string> TraceContext { get; } = new Dictionary<string, string>();
        public bool ConcurrentRunsEnabled => false;
    }

    private static class SentinelSecurityServiceStub
    {
        private static readonly SentinelSecurityService _service = new(new FixedKeyProvider(), new SentinelSecurityOptions(), TimeProvider.System);

        public static ChatMessage Stamp(ChatMessage message) => _service.Stamp(message);

        private sealed class FixedKeyProvider : ISentinelKeyProvider
        {
            public bool TryGetKey(out string key)
            {
                key = "test-key-thirty-two-bytes-long!!";
                return true;
            }
        }
    }

    private sealed class TestSystemReporter : ISystemReporter
    {
        public void ReportDebug(string message, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportError(string message, Exception? ex = null, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportInfo(string message, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportWarning(string message, Exception? ex = null, string memberName = "", string filePath = "", int lineNumber = 0) { }
    }
}
