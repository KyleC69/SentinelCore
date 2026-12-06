// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SignalClassifierExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Classifies an investigation signal and produces the structured
///     <see cref="InvestigationObjective" /> that defines the investigative goal for a case.
/// </summary>
/// <remarks>
///     <para>
///         The executor is a thin adapter over <see cref="IObjectiveClassificationService" />, which owns
///         prompt assembly, the schema-bound agent call, the per-call budget, required-field validation,
///         and the single corrective retry. The executor translates the outcome into egress: a
///         <see cref="ClassificationOutcome.Succeeded" /> yields the objective to the operator and sends it
///         to the investigation team; a <see cref="ClassificationOutcome.Rejected" /> halts the branch with
///         an operator notice and sends nothing.
///     </para>
///     <para>
///         No turn token is sent: the objective has to arrive as the first message of the evidence-gathering
///         team's run, and a turn token that lands first starts the team on an empty task.
///     </para>
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(InvestigationAssignment))]
public sealed partial class SignalClassifierExecutor : SentinelExecutorBase
{

    private readonly IObjectiveClassificationService _classificationService;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SignalClassifierExecutor" /> class.
    /// </summary>
    /// <param name="classificationService">The classification service that turns a signal into an objective.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when any parameter is <see langword="null" />.</exception>
    public SignalClassifierExecutor(IObjectiveClassificationService classificationService, ISystemReporter reporter) : base("SignalClassifierExecutor", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        _classificationService = classificationService ?? throw new ArgumentNullException(nameof(classificationService));
    }








    /// <summary>
    ///     Classifies the signal carried by the request and emits the investigation objective.
    /// </summary>
    /// <param name="request">The typed classification handoff carrying the signal and its case id.</param>
    /// <param name="context">The workflow context for yielding and messaging.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The objective sent to the investigation team, or <see langword="null" /> when classification was
    ///     rejected and the branch halted.
    /// </returns>
    [MessageHandler]
    public async ValueTask GenerateInvestigationObjectiveAsync(ClassificationRequest? request, IWorkflowContext context, CancellationToken cancellationToken)
    {
        await this.RunAsync<ClassificationRequest?, InvestigationAssignment>(request, context, async (ctx, ct) =>
        {
            // The envelope validated non-null input before invoking this body.
            ClassificationRequest handoff = request!;

            await ExecutorProgress.EmitAsync(ctx, Reporter, $"[{Id}] Entry: classifying signal for case {handoff.CaseId}.", ct).ConfigureAwait(false);

            ClassificationOutcome outcome = await _classificationService.ClassifyAsync(handoff.Signal, ct).ConfigureAwait(false);

            switch (outcome)
            {
                case ClassificationOutcome.Succeeded succeeded:
                    {
                        await ExecutorProgress.EmitAsync(ctx, Reporter, $"[{Id}] Classifier produced the investigation objective.", ct).ConfigureAwait(false);

                        // Yield the objective summary for operator visibility; the send is the envelope's job.
                        // The assignment binds the objective to its case so attribution survives the seam.
                        string notice = $"Investigation objective: {succeeded.Objective.SignalSummary}";

                        return StepOutcome<InvestigationAssignment>.Continue(new InvestigationAssignment(handoff.CaseId, succeeded.Objective), notice);
                    }

                case ClassificationOutcome.Rejected rejected:
                    {
                        Reporter.ReportError($"[{Id}] Classification rejected for case {handoff.CaseId}: {rejected.Reason}");
                        return StepOutcome<InvestigationAssignment>.Halt($"⚠️ Signal classification failed: {rejected.Reason}");
                    }

                default:
                    {
                        // An outcome type added without an executor branch is a contract defect; halt loudly.
                        Reporter.ReportError($"[{Id}] Unhandled classification outcome '{outcome.GetType().Name}' for case {handoff.CaseId}.");
                        return StepOutcome<InvestigationAssignment>.Halt("⚠️ Signal classification produced an unrecognised outcome.");
                    }
            }
        }, "⚠️ Signal classification did not complete; the investigation team was not started.", cancellationToken).ConfigureAwait(false);
    }




}
