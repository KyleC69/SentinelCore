// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ObjectiveClassificationService.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Workflows;




namespace SentinelCore.Orchestrations.Services;





/// <summary>
///     Classifies a signal into an <see cref="InvestigationObjective" /> through the classifier agent.
/// </summary>
/// <remarks>
///     <para>
///         The service owns the whole classification concern: prompt assembly, the schema-bound agent call,
///         the per-call budget, required-field validation, and exactly one corrective retry when the model
///         omits required fields. Callers see only
///         <see cref="ClassificationOutcome.Succeeded" /> or <see cref="ClassificationOutcome.Rejected" />.
///     </para>
///     <para>
///         The response schema is built once per process. Nullability and <c>required</c> on the DTO are what
///         place a member in the schema's required set; validation here is the authority, so a model that
///         omits a field is <em>rejected</em> rather than throwing a deserialization exception into the
///         workflow.
///     </para>
/// </remarks>
public sealed class ObjectiveClassificationService : IObjectiveClassificationService
{

    /// <summary>
    ///     The JSON response format the classifier is constrained to. Built once per process: schema
    ///     generation reflects over the DTO and is not worth repeating per call.
    /// </summary>
    private static readonly ChatResponseFormatJson ObjectiveSchema = ChatResponseFormat.ForJsonSchema<InvestigationObjective>();

    private readonly ISentinelAgentFactory _agentFactory;
    private readonly ILogger<ObjectiveClassificationService> _logger;
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectiveClassificationService" /> class.
    /// </summary>
    /// <param name="agentFactory">The factory that builds the classifier agent.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <param name="logger">The logger for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">Thrown when any parameter is <see langword="null" />.</exception>
    public ObjectiveClassificationService(ISentinelAgentFactory agentFactory, ISystemReporter reporter, ILogger<ObjectiveClassificationService> logger)
    {
        _agentFactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }








    /// <inheritdoc />
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken" /> is cancelled.</exception>
    public async ValueTask<ClassificationOutcome> ClassifyAsync(ChatMessage signal, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(signal);

        if (string.IsNullOrWhiteSpace(signal.Text))
        {
            return new ClassificationOutcome.Rejected("The signal carried no text to classify.");
        }

        using CancellationTokenSource callCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        callCts.CancelAfter(WorkflowBase.AgentCallTimeout);

        try
        {
            AIAgent agent = await _agentFactory.CreateAgentAsync(AgentPreset.ClassifierAgent, AgentToolSelection.None, AgentInstructionConstants.SENTINELCORE_OBJECTIVE_GEN, ObjectiveSchema, callCts.Token).ConfigureAwait(false);
            AgentSession session = await agent.CreateSessionAsync(callCts.Token).ConfigureAwait(false);

            // First attempt.
            ClassificationOutcome first = await InvokeAsync(agent, session, [signal], callCts.Token).ConfigureAwait(false);

            if (first is ClassificationOutcome.Succeeded)
            {
                return first;
            }

            // One corrective retry: restate the missing contract explicitly instead of resending the same prompt.
            _reporter.ReportWarning($"[{nameof(ObjectiveClassificationService)}] Classifier response was unusable on the first attempt ({((ClassificationOutcome.Rejected)first).Reason}); retrying once with a corrective instruction.");

            ChatMessage correction = new(ChatRole.User, "Your previous response was rejected because one or more required fields were missing or empty. Respond again with a single JSON object that populates every required field: originalSignal, signalSummary, source, and sourceType.");
            ClassificationOutcome second = await InvokeAsync(agent, session, [signal, correction], callCts.Token).ConfigureAwait(false);

            return second;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller cancelled: propagate unchanged.
            throw;
        }
        catch (OperationCanceledException) when (callCts.IsCancellationRequested)
        {
            // The per-call budget expired; report it as a rejected classification, not a cancellation.
            _reporter.ReportError($"[{nameof(ObjectiveClassificationService)}] Classification did not complete within its {WorkflowBase.AgentCallTimeout.TotalMinutes:0}-minute budget.");
            return new ClassificationOutcome.Rejected("Classification did not complete within its time budget.");
        }
        catch (JsonException ex)
        {
            _reporter.ReportError($"[{nameof(ObjectiveClassificationService)}] The classifier returned JSON that does not match the objective schema: {ex.Message}", ex);
            return new ClassificationOutcome.Rejected("The classifier returned JSON that did not match the required objective schema.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Classification failed.");
            _reporter.ReportError($"[{nameof(ObjectiveClassificationService)}] Classification failed: {ex.Message}", ex);
            return new ClassificationOutcome.Rejected("Classification failed due to an internal error.");
        }
    }








    /// <summary>
    ///     Invokes the classifier agent once and validates the response.
    /// </summary>
    /// <param name="agent">The classifier agent.</param>
    /// <param name="session">The session the call runs in.</param>
    /// <param name="history">The conversation to send for this attempt.</param>
    /// <param name="cancellationToken">The call-scoped token, already bounded by the per-call budget.</param>
    /// <returns>A succeeded outcome with a validated objective, or a rejected outcome.</returns>
    private async ValueTask<ClassificationOutcome> InvokeAsync(AIAgent agent, AgentSession session, List<ChatMessage> history, CancellationToken cancellationToken)
    {
        AgentResponse<InvestigationObjective> response = await agent.RunAsync<InvestigationObjective>(history, session, null, null, cancellationToken).ConfigureAwait(false);

        InvestigationObjective objective = response.Result;

        return Validate(objective);
    }








    /// <summary>
    ///     Validates that every required field is populated.
    /// </summary>
    /// <param name="objective">The deserialized objective.</param>
    /// <returns>A succeeded outcome when valid; otherwise a rejected outcome naming the missing fields.</returns>
    private static ClassificationOutcome Validate(InvestigationObjective objective)
    {
        List<string> missing = [];

        if (string.IsNullOrWhiteSpace(objective.OriginalSignal))
        {
            missing.Add("originalSignal");
        }

        if (string.IsNullOrWhiteSpace(objective.SignalSummary))
        {
            missing.Add("signalSummary");
        }

        if (string.IsNullOrWhiteSpace(objective.Source))
        {
            missing.Add("source");
        }

        if (string.IsNullOrWhiteSpace(objective.SourceType))
        {
            missing.Add("sourceType");
        }

        return missing.Count == 0
                ? new ClassificationOutcome.Succeeded(objective)
                : new ClassificationOutcome.Rejected($"Required investigation-objective fields were missing: {string.Join(", ", missing)}.");
    }




}
