// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         CaseIntakeExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Orchestrations.Workflows.Executors;





// takes a chat message with the caseId and the case details and runs some status checks to make sure the case is valid to proceed from the intake.
[YieldsOutput(typeof(ChatMessage))]
internal partial class CaseIntakeExecutor : Executor<ChatMessage, ChatMessage>
{
    public CaseIntakeExecutor() : base("CaseIntake")
    {
    }

    public override ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}
