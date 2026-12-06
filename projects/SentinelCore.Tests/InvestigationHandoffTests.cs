// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:      InvestigationHandoffTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Events;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Workflows.Executors;




namespace SentinelCore.Tests;




/// <summary>
///     Verifies the seam between classification and evidence gathering: the classifier's declared egress has
///     to be the type the evidence adapter declares as its input, or the objective never reaches the team.
/// </summary>
/// <remarks>
///     MAF routes a message only to executors that declare its type, so a producer/consumer type disagreement
///     leaves the team unstarted while the parent run still completes. These tests wire the real executors
///     together rather than checking the attributes in isolation, because each side is individually correct
///     and only the join is wrong.
/// </remarks>
[TestClass]
public sealed class InvestigationHandoffTests
{
    private const int CaseId = 4711;

    private const string OriginalSignal = "Log Name: Microsoft-Windows-AppModel-Runtime/Admin";

    private const string SignalSummary = "The app-model runtime reported a repeated activation failure.";




    /// <summary>
    ///     The classifier's case-attributed assignment must become the evidence team's task, which requires
    ///     the edge type, the classifier's declared send type, and the adapter's declared input type to agree.
    /// </summary>
    [TestMethod]
    [Timeout(60000)]
    public async Task ClassifierAssignment_ReachesTheEvidenceTeamAsItsTask()
    {
        // Arrange
        InvestigationObjective objective = new()
        {
            OriginalSignal = OriginalSignal,
            SignalSummary = SignalSummary,
            Source = "Microsoft-Windows-AppModel-Runtime",
            SourceType = "event log",
            Severity = "high"
        };

        SystemReporter reporter = new(NullLoggerFactory.Instance, new SentinelCoreEvents());

        StubClassificationService service = new(new ClassificationOutcome.Succeeded(objective));

        SignalClassifierExecutor classifier = new(service, reporter);

        string? teamTask = null;

        FunctionExecutor<ChatMessage> evidenceLeaf = new("EvidenceLeaf", (message, _, _) =>
        {
            teamTask = message.Text;
            return default;
        });

        Workflow evidence = new WorkflowBuilder(evidenceLeaf).WithOutputFrom(evidenceLeaf).Build();

        SubWorkflowExecutor adapter = new(evidence, reporter);

        Workflow parent = new WorkflowBuilder(classifier)
                .AddEdge<InvestigationAssignment>(classifier, adapter, null)
                .WithOutputFrom(adapter)
                .Build();

        // Act
        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(
                parent,
                new ClassificationRequest(new ChatMessage(ChatRole.User, OriginalSignal), CaseId)).ConfigureAwait(false);

        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, CancellationToken.None).ConfigureAwait(false))
        {
            _ = workflowEvent;
        }

        // Assert
        Assert.IsNotNull(
                teamTask,
                "The classifier's case-attributed assignment must reach the evidence team; a producer/consumer type disagreement leaves the team unstarted.");

        StringAssert.Contains(teamTask, SignalSummary, StringComparison.Ordinal, "The team's task must state the objective's summary.");
        StringAssert.Contains(teamTask, OriginalSignal, StringComparison.Ordinal, "The team's task must carry the original signal the objective was derived from.");
    }




    /// <summary>
    ///     The adapter's handler must accept exactly what the classifier sends, so the graph join is checked
    ///     without running a workflow. Under ADR-0003 the classifier sends the case-attributed assignment;
    ///     the bare objective is no longer a routable payload on this seam.
    /// </summary>
    /// <remarks>
    ///     <see cref="ProtocolDescriptor" /> is the surface the runner itself routes on, so the assertion covers
    ///     the delivery decision rather than the attributes the route generator consumed.
    /// </remarks>
    [TestMethod]
    public void Adapter_AcceptsTheAssignmentTheClassifierSends()
    {
        // Arrange
        SystemReporter reporter = new(NullLoggerFactory.Instance, new SentinelCoreEvents());

        FunctionExecutor<ChatMessage> evidenceLeaf = new("EvidenceLeaf", static (_, _, _) => default);
        Workflow evidence = new WorkflowBuilder(evidenceLeaf).WithOutputFrom(evidenceLeaf).Build();

        SubWorkflowExecutor adapter = new(evidence, reporter);

        Type[] acceptedTypes = [.. adapter.DescribeProtocol().Accepts];

        // Act + Assert
        CollectionAssert.Contains(
                acceptedTypes,
                typeof(InvestigationAssignment),
                "The adapter must accept the case-attributed assignment the classifier sends; an unaccepted type leaves the evidence team unstarted.");

        CollectionAssert.DoesNotContain(
                acceptedTypes,
                typeof(InvestigationObjective),
                "The bare objective is no longer a routable payload on this seam (ADR-0003); accepting it would invite unattributed dispatch.");
    }




    /// <summary>
    ///     Returns a fixed classification outcome so the handoff can be exercised without a model.
    /// </summary>
    private sealed class StubClassificationService(ClassificationOutcome outcome) : IObjectiveClassificationService
    {
        public ValueTask<ClassificationOutcome> ClassifyAsync(ChatMessage signal, CancellationToken cancellationToken = default) => ValueTask.FromResult(outcome);
    }
}
