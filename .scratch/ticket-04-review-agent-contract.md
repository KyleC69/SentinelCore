## Question

What is the contract between `SafetyExecutor` and a real review-agent executor that uses the existing `SafetyAgent` preset?

Decide: the review executor's inputs (message + safety result + case id), its allowed outputs (allow with warning, escalate, block), how it reports its decision back into the workflow, and whether it is invoked synchronously or as an agent call. Keep the review agent implementation itself out of scope for this decision; focus on the seam.
