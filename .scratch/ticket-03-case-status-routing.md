## Question

Which safety outcomes route a case to which `CaseStatus`, and which component owns calling `ICaseFlowEngine.AdvanceCaseAsync`?

Decide: the mapping from safety verdict (`allowed`/`warn`/`block`/review) and severity to `Blocked`, `Escalated`, `Alerted`, or `AwaitingInput`; whether `SafetyExecutor` only attaches metadata or also advances the case; and whether a dedicated executor in `TheCoreWorkflow` reads the metadata and drives status changes.
