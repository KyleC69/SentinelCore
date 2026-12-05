// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SubWorkflowExecutorTests.cs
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
///     Verifies the adapter that hosts the Magentic investigation team inside the core workflow.
/// </summary>
/// <remarks>
///     The adapter exists so the nested team is driven by a single objective message and answers with one report
///     message. These tests drive the real adapter against purpose-built sub-workflows and pin the message contract
///     that keeps the objective ahead of the team's first turn.
/// </remarks>
[TestClass]
public sealed class SubWorkflowExecutorTests
{
    private const string ReportText = "FINAL GROUP REPORT: the disk controller is failing.";




    /// <summary>
    ///     A team that publishes its whole transcript must be reduced to the last message of that transcript.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task HandleMessageAsync_SubWorkflowYieldsTranscript_ReportsLastTranscriptMessage()
    {
        // Arrange
        FunctionExecutor<ChatMessage> leaf = new(
                "TranscriptLeaf",
                static async (message, context, cancellationToken) =>
                {
                    List<ChatMessage> transcript =
                    [
                            new(ChatRole.User, message.Text),
                            new(ChatRole.Assistant, "collected the SMART counters"),
                            new(ChatRole.Assistant, ReportText)
                    ];

                    await context.YieldOutputAsync(transcript, cancellationToken).ConfigureAwait(false);
                },
                outputTypes: [typeof(List<ChatMessage>)]);

        Workflow evidence = new WorkflowBuilder(leaf).WithOutputFrom(leaf).Build();

        // Act
        ChatMessage report = await RunAdapterAsync(evidence, "Investigate the disk controller fault.").ConfigureAwait(false);

        // Assert
        Assert.AreEqual(ReportText, report.Text, "The adapter must surface the last transcript message as the group report.");
    }




    /// <summary>
    ///     A team that publishes a single line of text must have that text passed through unchanged.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task HandleMessageAsync_SubWorkflowYieldsText_ReportsThatText()
    {
        // Arrange
        FunctionExecutor<ChatMessage> leaf = new(
                "TextLeaf",
                static (_, context, cancellationToken) => context.YieldOutputAsync(ReportText, cancellationToken),
                outputTypes: [typeof(string)]);

        Workflow evidence = new WorkflowBuilder(leaf).WithOutputFrom(leaf).Build();

        // Act
        ChatMessage report = await RunAdapterAsync(evidence, "Investigate the disk controller fault.").ConfigureAwait(false);

        // Assert
        Assert.AreEqual(ReportText, report.Text, "A plain text result must reach the parent workflow without reinterpretation.");
    }




    /// <summary>
    ///     A team that produces nothing must still answer with a message, otherwise the downstream evidence
    ///     sink starves and the parent run silently loses a step.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task HandleMessageAsync_SubWorkflowYieldsNothing_StillProducesReportMessage()
    {
        // Arrange
        FunctionExecutor<ChatMessage> leaf = new(
                "SilentLeaf",
                static (_, _, _) => default,
                outputTypes: [typeof(string)]);

        Workflow evidence = new WorkflowBuilder(leaf).WithOutputFrom(leaf).Build();

        // Act
        ChatMessage report = await RunAdapterAsync(evidence, "Investigate the disk controller fault.").ConfigureAwait(false);

        // Assert
        Assert.IsTrue(string.IsNullOrWhiteSpace(report.Text), "An empty sub-workflow must degrade to an empty report rather than throwing.");
    }




    /// <summary>
    ///     A faulting team must be reported to the operator and converted into a non-routable halt instead
    ///     of tearing down the parent run or sending failure prose onward as work.
    /// </summary>
    /// <remarks>
    ///     The operator notice is the executor's declared halt text, not the exception message: internal
    ///     exception detail must never reach the UI, and the fault itself is still reported through
    ///     <see cref="ISystemReporter" />.
    /// </remarks>
    [TestMethod]
    [Timeout(60000)]
    public async Task HandleMessageAsync_SubWorkflowFaults_ReportsFaultAndDoesNotSend()
    {
        // Arrange
        FunctionExecutor<ChatMessage> leaf = new(
                "FaultingLeaf",
                static (_, _, _) => throw new InvalidOperationException("synthetic leaf failure"));

        Workflow evidence = new WorkflowBuilder(leaf).WithOutputFrom(leaf).Build();

        // Act
        (List<string> notices, ChatMessage? sent) = await RunAdapterCapturingEgressAsync(evidence, "Investigate the disk controller fault.").ConfigureAwait(false);

        // Assert
        Assert.IsNull(sent, "A faulting sub-workflow must halt: the report must never be routed as work.");
        Assert.IsFalse(
                notices.Any(notice => notice.Contains("synthetic leaf failure", StringComparison.Ordinal)),
                "Internal exception detail must never be surfaced to the operator.");
        Assert.IsTrue(
                notices.Any(notice => notice.Contains("could not produce a report", StringComparison.Ordinal)),
                "A faulting sub-workflow must surface the executor's operator-visible halt notice.");
    }




    /// <summary>
    ///     The classifier must hand the objective over as its only outgoing message. A turn token emitted before
    ///     the objective starts the Magentic team on an empty task, so the objective never becomes the task.
    /// </summary>
    [TestMethod]
    public void SignalClassifierExecutor_MessageContract_SendsObjectiveWithoutTurnToken()
    {
        // Arrange
        Type[] sentTypes = typeof(SignalClassifierExecutor)
                .GetCustomAttributes<SendsMessageAttribute>(inherit: true)
                .Select(attribute => attribute.Type)
                .ToArray();

        // Act + Assert
        CollectionAssert.Contains(sentTypes, typeof(InvestigationObjective), "The classifier must send the validated objective to the investigation team.");
        CollectionAssert.DoesNotContain(
                sentTypes,
                typeof(TurnToken),
                "A turn token that arrives before the objective leaves MagenticTaskContext.Task empty for the whole run.");
    }




    /// <summary>
    ///     The parent workflow registers the adapter as its output source, which only works when the adapter
    ///     declares the type it yields.
    /// </summary>
    [TestMethod]
    public void SubWorkflowExecutor_OutputContract_DeclaresChatMessageYield()
    {
        // Arrange
        Type[] yieldedTypes = typeof(SubWorkflowExecutor)
                .GetCustomAttributes<YieldsOutputAttribute>(inherit: true)
                .Select(attribute => attribute.Type)
                .ToArray();

        // Act + Assert
        CollectionAssert.Contains(
                yieldedTypes,
                typeof(ChatMessage),
                "The adapter yields the group report, so it must declare ChatMessage as an output type.");
    }




    /// <summary>
    ///     Hosts the adapter in a two-executor parent workflow and returns the report it sent onward.
    /// </summary>
    /// <param name="evidence">The sub-workflow the adapter is expected to drive.</param>
    /// <param name="objective">The objective message the classifier would normally send.</param>
    /// <returns>The report message the adapter sent to the next executor.</returns>
    /// <remarks>
    ///     Under the explicit-egress policy the adapter crosses the graph with exactly one payload and does
    ///     not auto-yield its handler result, so the observable seam is the sink's input.
    /// </remarks>
    private static async Task<ChatMessage> RunAdapterAsync(Workflow evidence, string objective)
    {
        SystemReporter reporter = new(NullLoggerFactory.Instance, new SentinelCoreEvents());
        SubWorkflowExecutor adapter = new(evidence, reporter);

        ChatMessage? received = null;

        FunctionExecutor<ChatMessage> sink = new("ReportSink", (message, _, _) =>
        {
            received = message;
            return default;
        });

        Workflow parent = new WorkflowBuilder(adapter)
                .AddEdge<ChatMessage>(adapter, sink, null)
                .WithOutputFrom(adapter)
                .Build();

        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(parent, new ChatMessage(ChatRole.User, objective)).ConfigureAwait(false);

        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, CancellationToken.None))
        {
            _ = workflowEvent;
        }

        Assert.IsNotNull(received, "The adapter must send exactly one report to the next executor.");

        return received!;
    }



    /// <summary>
    ///     Hosts the adapter in a parent workflow and captures both the notice it yielded and the payload
    ///     it sent, so a halted step can be told apart from a continuing one.
    /// </summary>
    /// <param name="evidence">The sub-workflow the adapter is expected to drive.</param>
    /// <param name="objective">The objective message the classifier would normally send.</param>
    /// <returns>The yielded notices and the payload that reached the sink, if any.</returns>
    private static async Task<(List<string> Notices, ChatMessage? Sent)> RunAdapterCapturingEgressAsync(Workflow evidence, string objective)
    {
        SystemReporter reporter = new(NullLoggerFactory.Instance, new SentinelCoreEvents());
        SubWorkflowExecutor adapter = new(evidence, reporter);

        ChatMessage? received = null;
        List<string> notices = [];

        FunctionExecutor<ChatMessage> sink = new("ReportSink", (message, _, _) =>
        {
            received = message;
            return default;
        });

        Workflow parent = new WorkflowBuilder(adapter)
                .AddEdge<ChatMessage>(adapter, sink, null)
                .WithOutputFrom(adapter)
                .Build();

        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(parent, new ChatMessage(ChatRole.User, objective)).ConfigureAwait(false);

        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, CancellationToken.None))
        {
            if (workflowEvent is WorkflowOutputEvent { Data: ChatMessage notice })
            {
                notices.Add(notice.Text);
            }
        }

        return (notices, received);
    }
}
