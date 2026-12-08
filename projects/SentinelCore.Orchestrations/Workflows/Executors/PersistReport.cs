// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistEvidence.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Terminal evidence sink. Consumes the synthesized evidence report produced by the investigation team
///     and makes it visible to the operator; persistence is the pending implementation behind this seam.
/// </summary>
/// <remarks>
///     The executor accepts <see cref="ChatMessage" /> because that is what
///     <see cref="SubWorkflowExecutor" /> emits; MAF silently drops a message whose type no handler accepts.
///     Egress is the envelope's job, so the report is sent once by the continue outcome and is never also
///     yielded by the body — the double emission this executor previously produced.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class PersistReport : Executor
{

    /// <summary>
    ///     Initializes a new instance of the <see cref="PersistReport" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    /// <param name="caseData">The case data gateway for accessing case data.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> or <paramref name="caseData" /> is <see langword="null" />.</exception>
    public PersistReport(ISystemReporter reporter, ICaseDataGateway caseData) : base("PersistReport")
    {
        this.caseData = caseData ?? throw new ArgumentNullException(nameof(caseData));
    }

    private readonly ICaseDataGateway caseData;

    [MessageHandler]
    public async ValueTask HandleChatMessageAsync(InvestigationObjective? objective, IWorkflowContext context, CancellationToken cancellationToken)
    {
        if (objective is not null)
        {
            throw new ArgumentNullException(nameof(objective));
        }

        await caseData.UpsertCaseReportAsync(new UploadReport(int.Parse(objective.CaseID), objective.CaseReport)).ConfigureAwait(false);



        // Yield the message to the workflow context for egress
        // await context.YieldAsync(objective, cancellationToken).ConfigureAwait(false);


    }





}
