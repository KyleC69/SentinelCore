using System;
using System.Reflection.Metadata;

using JetBrains.Annotations;

using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Orchestrations.Contracts;
using SentinelCore.Orchestrations.Infrastructure;




namespace SentinelCore.Orchestrations.Workflows.Executors;

    

public sealed partial class QualityControl(AIAgent agent, ICaseFlowEngine caseFlow) : Executor<InvestigationObjective,InvestigationObjective > ("QualityControl")
{
    /// <summary>Handles the incoming message asynchronously.</summary>
    /// <param name="message">The message to handle.</param>
    /// <param name="context">The execution context.</param>
    /// <param name="cancellationToken">The <see cref="T:System.Threading.CancellationToken" /> to monitor for cancellation requests.
    /// The default is <see cref="P:System.Threading.CancellationToken.None" />.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public override ValueTask<InvestigationObjective> HandleAsync(InvestigationObjective message, IWorkflowContext context, CancellationToken cancellationToken = new CancellationToken())
    {
        throw new NotImplementedException();
    }






    
}









