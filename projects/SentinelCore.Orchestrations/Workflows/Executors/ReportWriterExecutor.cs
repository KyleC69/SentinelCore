// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ReportWriterExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.Extensions.Options;

using Newtonsoft.Json;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Contracts;

using JsonSerializer = System.Text.Json.JsonSerializer;





namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Parent-graph report author. Consumes the investigation objective carrying the evidence team's assembled
///     findings and runs the case report writer agent over them to compose the final case report.
/// </summary>
/// <remarks>
///     The report writer owns no case surfaces: it composes the report from the team's output only, carries no
///     case tools, and never binds a case — the case identity remains the run's shared state, read by
///     <see cref="PersistReport" />. The authored report is placed on the objective's
///     <see cref="InvestigationObjective.CaseReport" /> and travels to <see cref="PersistReport" /> on the dispatched
///     message: the typed base sends the returned value, so a report written only to a deserialized copy would be
///     discarded before persistence could see it. When authoring cannot proceed, the inbound message is returned
///     unchanged - the team's findings - so a case still reaches persistence and, except where its step yields the
///     explanation itself, never ends without either a stored report or an explanation.
/// </remarks>
/// <param name="caseReportWriter">The case report writer agent that composes the final case report from the team's findings.</param>
/// <param name="reporter">The system reporter for logging and status updates.</param>
/// <param name="orchestration">The orchestration options carrying the agent call budget.</param>
/// <exception cref="ArgumentNullException">
///     Thrown when <paramref name="caseReportWriter" />, <paramref name="reporter" />, or
///     <paramref name="orchestration" /> is <see langword="null" />.
/// </exception>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class ReportWriterExecutor(AIAgent caseReportWriter, ISystemReporter reporter, IOptionsMonitor<OrchestrationOptions> orchestration) : Executor<ChatMessage, ChatMessage>("ReportWriterExec")
{
    private readonly AIAgent _caseReportWriter = caseReportWriter ?? throw new ArgumentNullException(nameof(caseReportWriter));
    private readonly IOptionsMonitor<OrchestrationOptions> _orchestration = orchestration ?? throw new ArgumentNullException(nameof(orchestration));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Authors the final case report from the investigation team's findings carried by the objective.
    /// </summary>
    /// <param name="message">The chat message carrying the serialized <see cref="InvestigationObjective" />.</param>
    /// <param name="context">The workflow context used to yield the operator notice on a failed authoring.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The message carrying the serialized objective with the authored report on
    ///     <see cref="InvestigationObjective.CaseReport" />, or the inbound message unchanged when nothing was authored.
    /// </returns>
    /// <remarks>
    ///     Anything that prevents authoring - a missing payload, unreadable JSON, an empty objective, or no gathered
    ///     findings - is reported and the message passes on unchanged, so persistence sees exactly what arrived and
    ///     yields its own explanation; no notice is echoed here. An agent call that returns no text yields an
    ///     operator notice naming the fallback, because the team's findings then become the stored report. Only
    ///     cancellation and the agent-timeout budget leave this handler as failures.
    /// </remarks>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken" /> is cancelled or the agent call exceeds its budget.
    /// </exception>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        _reporter.StatusUpdate("Case report author composing the final report...");

        if (string.IsNullOrWhiteSpace(message.Text))
        {
            _reporter.ReportError($"[{Id}] The investigation objective carries no payload, so the case report writer was not invoked.");
            return message;
        }

        InvestigationObjective? objective;
        try
        {
            objective = JsonConvert.DeserializeObject<InvestigationObjective>(message.Text);
        }
        catch (JsonException ex)
        {
            _reporter.ReportError($"[{Id}] The investigation objective could not be read, so the case report writer was not invoked.", ex);
            return message;
        }

        if (objective is null)
        {
            _reporter.ReportError($"[{Id}] The investigation objective was empty, so the case report writer was not invoked.");
            return message;
        }

        if (string.IsNullOrWhiteSpace(objective.CaseReport))
        {
            _reporter.ReportWarning($"[{Id}] The investigation gathered no findings, so the case report writer was not invoked.");
            return message;
        }

        AgentResponse response = await _caseReportWriter.RunAsync(ComposeReportRequest(objective), null, null, cancellationToken).WaitAsync(_orchestration.CurrentValue.AgentCallTimeout, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(response.Text))
        {
            string notice = $"The case report writer produced no report for case {objective.CaseID}; the investigation team's findings are carried on as the case report.";

            _reporter.ReportWarning($"[{Id}] {notice}");

            await context.YieldOutputAsync(new ChatMessage(ChatRole.System, notice), cancellationToken).ConfigureAwait(false);

            return message;
        }

        objective.CaseReport = response.Text;

        // The typed base dispatches the returned message, so the authored report has to be written onto it. Text
        // is read-only, so the content list is replaced; every other member (role, author, id, metadata) stays
        // intact for the downstream executors that read it.
        message.Contents = [new TextContent(JsonSerializer.Serialize(objective))];

        _reporter.ReportInfo($"[{Id}] Authored the case report for case {objective.CaseID} ({response.Text.Length:N0} characters).");

        return message;
    }








    /// <summary>
    ///     Composes the report-writing request that the case report writer runs on.
    /// </summary>
    /// <param name="objective">The objective carrying the case identity and the team's findings to compose the report from.</param>
    /// <returns>The chat message handed to the case report writer.</returns>
    /// <remarks>
    ///     The agent's role instructions come from its preset; the request carries the runtime facts only - the
    ///     case identity, the signal summary, and the team's findings. The response is stored verbatim, so the
    ///     request names that expectation explicitly.
    /// </remarks>
    private static ChatMessage ComposeReportRequest(InvestigationObjective objective)
    {
        string request = $"""
                          Case ID: {objective.CaseID}
                          Signal summary: {objective.SignalSummary}

                          The investigation team's findings follow. Author the final case report for the case
                          identified above from these findings. Your response is stored as the case report
                          verbatim, so return only the finished report text and nothing else.

                          {objective.CaseReport}
                          """;

        return new ChatMessage(ChatRole.User, request);
    }
}
