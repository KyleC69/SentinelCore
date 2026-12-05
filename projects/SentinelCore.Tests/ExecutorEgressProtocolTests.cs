// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ExecutorEgressProtocolTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Reflection;

using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Events;
using SentinelCore.Orchestrations.Workflows.Executors;




namespace SentinelCore.Tests;





/// <summary>
///     Pins the executor egress protocol: the envelope performs all egress, a continue outcome crosses the
///     graph exactly once, and a halt never crosses it at all.
/// </summary>
/// <remarks>
///     These tests exist because a fallback value used to traverse the graph as if it were work. The
///     regression scenario was a classifier that ran twice — once on an operator status line, once on the
///     signal — and then handed the investigation team its own failure notice as the task.
/// </remarks>
[TestClass]
public sealed class ExecutorEgressProtocolTests
{
    private const string HaltNotice = "⚠️ the step halted";








    /// <summary>
    ///     A continue outcome must reach the next executor exactly once, even when it also yields a notice.
    /// </summary>
    /// <remarks>
    ///     The original defect was a handler that both sent and returned, so the downstream executor saw two
    ///     messages. One continue outcome is one send, by construction.
    /// </remarks>
    [TestMethod]
    [Timeout(60000)]
    public async Task ContinueOutcome_SendsExactlyOneMessage()
    {
        // Arrange
        EgressProbeExecutor probe = new(new EgressProbe(), StepOutcome<ChatMessage>.Continue(new ChatMessage(ChatRole.User, "payload"), "notice"));

        List<ChatMessage> received = [];

        FunctionExecutor<ChatMessage> sink = new("Sink", (message, _, _) =>
        {
            received.Add(message);
            return default;
        });

        Workflow parent = new WorkflowBuilder(probe)
                .AddEdge<ChatMessage>(probe, sink, null)
                .WithOutputFrom(probe)
                .Build();

        // Act
        await RunAsync(parent, new ChatMessage(ChatRole.User, "signal")).ConfigureAwait(false);

        // Assert
        Assert.HasCount(1, received, "A continue outcome must send exactly one message, never two.");
        Assert.AreEqual("payload", received[0].Text, "The payload that crossed the graph must be the handler's payload.");
    }








    /// <summary>
    ///     A halt outcome must not cross the graph at all, so failure prose can never become downstream work.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task HaltOutcome_SendsNothing()
    {
        // Arrange
        EgressProbeExecutor probe = new(new EgressProbe(), StepOutcome<ChatMessage>.Halt(HaltNotice));

        bool sinkInvoked = false;

        FunctionExecutor<ChatMessage> sink = new("Sink", (_, _, _) =>
        {
            sinkInvoked = true;
            return default;
        });

        Workflow parent = new WorkflowBuilder(probe)
                .AddEdge<ChatMessage>(probe, sink, null)
                .WithOutputFrom(probe)
                .Build();

        // Act
        await RunAsync(parent, new ChatMessage(ChatRole.User, "signal")).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(sinkInvoked, "A halt must never send: operator text must not be routed as work.");
    }








    /// <summary>
    ///     A handler fault must halt the step rather than route a fallback payload.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task HandlerFault_HaltsAndNeverSends()
    {
        // Arrange
        EgressProbeExecutor probe = new(new EgressProbe { Fault = new InvalidOperationException("synthetic handler failure") });

        bool sinkInvoked = false;

        FunctionExecutor<ChatMessage> sink = new("Sink", (_, _, _) =>
        {
            sinkInvoked = true;
            return default;
        });

        Workflow parent = new WorkflowBuilder(probe)
                .AddEdge<ChatMessage>(probe, sink, null)
                .WithOutputFrom(probe)
                .Build();

        // Act
        await RunAsync(parent, new ChatMessage(ChatRole.User, "signal")).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(sinkInvoked, "A fault must resolve to a halt, never to a routed fallback payload.");
    }








    /// <summary>
    ///     The canonical policy must disable both MAF auto-send and auto-yield, leaving every byte of egress
    ///     to the envelope.
    /// </summary>
    [TestMethod]
    public void CanonicalPolicy_DisablesAutoSendAndAutoYield()
    {
        // Act
        ExecutorOptions policy = ExecutorOutputPolicy.CreateExplicitEgress();

        // Assert
        Assert.IsFalse(policy.AutoSendMessageHandlerResultObject, "A handler return value must never cross the graph implicitly.");
        Assert.IsFalse(policy.AutoYieldOutputHandlerResultObject, "Only envelope-yielded notices may reach the operator.");
    }







    /// <summary>
    ///     Every executor must take its policy from the canonical factory, so a single divergent constructor
    ///     cannot silently re-enable implicit egress.
    /// </summary>
    [TestMethod]
    public void EveryExecutor_UsesCanonicalPolicy()
    {
        // Arrange
        Type[] executors = typeof(SentinelExecutorBase).Assembly
                .GetTypes()
                .Where(type => type is { IsAbstract: false } && typeof(SentinelExecutorBase).IsAssignableFrom(type))
                .ToArray();

        Assert.IsNotEmpty(executors, "The assembly must contain Sentinel executors for this audit to be meaningful.");

        // Act + Assert
        foreach (Type executor in executors)
        {
            string? source = TryReadSource(executor);

            if (source is null)
            {
                Assert.Inconclusive($"Source for '{executor.Name}' is unavailable; the source-level audit cannot run.");
                continue;
            }

            Assert.IsTrue(
                    source.Contains("ExecutorOutputPolicy.CreateExplicitEgress()", StringComparison.Ordinal),
                    $"'{executor.Name}' must take its executor options from ExecutorOutputPolicy.CreateExplicitEgress().");

            Assert.IsFalse(
                    source.Contains("AutoSendMessageHandlerResultObject", StringComparison.Ordinal)
                    || source.Contains("AutoYieldOutputHandlerResultObject", StringComparison.Ordinal),
                    $"'{executor.Name}' must not configure MAF auto-egress directly; the canonical policy owns it.");
        }
    }








    /// <summary>
    ///     No executor may send on the parent workflow's context: egress belongs to the envelope, and a
    ///     handler that sends can double-route or route a notice as work.
    /// </summary>
    /// <remarks>
    ///     A sub-workflow's own <c>StreamingRun</c> is a different context: driving that run (objective, then
    ///     turn token) is the adapter's purpose, so only <see cref="IWorkflowContext" /> sends are audited.
    /// </remarks>
    [TestMethod]
    public void NoExecutor_SendsOnTheWorkflowContext()
    {
        // Arrange
        Type[] executorTypes = typeof(SentinelExecutorBase).Assembly
                .GetTypes()
                .Where(type => type is { IsAbstract: false } && typeof(SentinelExecutorBase).IsAssignableFrom(type))
                .ToArray();

        // Act + Assert
        foreach (Type executor in executorTypes)
        {
            string? source = TryReadSource(executor);

            if (source is null)
            {
                Assert.Inconclusive($"Source for '{executor.Name}' is unavailable; the source-level audit cannot run.");
                continue;
            }

            Assert.IsFalse(
                    source.Contains(".SendMessageAsync(", StringComparison.Ordinal),
                    $"'{executor.Name}' must not send on the workflow context; a Continue outcome is the only egress.");
        }
    }








    /// <summary>
    ///     Every executor's identifier must match its type name, so run history and traces name the type a
    ///     reader can find.
    /// </summary>
    [TestMethod]
    public void EveryExecutor_IdentifierMatchesTypeName()
    {
        // Arrange
        Type[] executors = typeof(SentinelExecutorBase).Assembly
                .GetTypes()
                .Where(type => type is { IsAbstract: false } && typeof(SentinelExecutorBase).IsAssignableFrom(type))
                .ToArray();

        // Act + Assert
        foreach (Type executor in executors)
        {
            string? source = TryReadSource(executor);

            if (source is null)
            {
                Assert.Inconclusive($"Source for '{executor.Name}' is unavailable; the source-level audit cannot run.");
                continue;
            }

            Assert.IsTrue(
                    source.Contains($"\"{executor.Name}\"", StringComparison.Ordinal),
                    $"'{executor.Name}' must use its type name as its executor id.");
        }
    }








    /// <summary>
    ///     Reads the executor's source file from the repository, when it can be located.
    /// </summary>
    /// <param name="executorType">The executor type.</param>
    /// <returns>The source text, or <see langword="null" /> when the file cannot be found.</returns>
    private static string? TryReadSource(Type executorType)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "projects", "SentinelCore.Orchestrations", "Workflows", "Executors", $"{executorType.Name}.cs");

            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            directory = directory.Parent;
        }

        return null;
    }








    /// <summary>
    ///     Runs a workflow to completion, discarding events.
    /// </summary>
    /// <param name="workflow">The workflow to run.</param>
    /// <param name="input">The input message.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async Task RunAsync(Workflow workflow, ChatMessage input)
    {
        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, input).ConfigureAwait(false);

        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, CancellationToken.None))
        {
            _ = workflowEvent;
        }
    }








    /// <summary>
    ///     A handler outcome source for the probe executor.
    /// </summary>
    private sealed class EgressProbe
    {
        /// <summary>Gets or sets the exception the probe throws instead of producing an outcome.</summary>
        public Exception? Fault { get; init; }
    }








    /// <summary>
    ///     An executor that returns a caller-supplied outcome, used to observe the envelope's egress.
    /// </summary>
    /// <remarks>
    ///     This is a purpose-built test double at the workflow seam, not a mock of in-solution behaviour: it
    ///     exists only to feed a specific outcome into the real envelope. The MAF route generator runs only in
    ///     the Orchestrations project, so the protocol is declared by hand here.
    /// </remarks>
    private sealed class EgressProbeExecutor : SentinelExecutorBase
    {
        private readonly EgressProbe _probe;
        private readonly StepOutcome<ChatMessage>? _outcome;

        public EgressProbeExecutor(EgressProbe probe, StepOutcome<ChatMessage>? outcome = null) : base(nameof(EgressProbeExecutor), new SystemReporter(NullLoggerFactory.Instance, new SentinelCoreEvents()))
        {
            _probe = probe;
            _outcome = outcome;
        }

        /// <inheritdoc />
        protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder)
        {
            return protocolBuilder
                    .SendsMessage<ChatMessage>()
                    .YieldsOutput<ChatMessage>()
                    .ConfigureRoutes(routes => routes.AddHandler<ChatMessage>(HandleChatMessageAsync));
        }

        public async ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            await this.RunAsync<ChatMessage?, ChatMessage>(message, context, (_, _) =>
            {
                if (_probe.Fault is not null)
                {
                    throw _probe.Fault;
                }

                return new ValueTask<StepOutcome<ChatMessage>>(_outcome!);
            }, HaltNotice, cancellationToken).ConfigureAwait(false);
        }
    }
}
