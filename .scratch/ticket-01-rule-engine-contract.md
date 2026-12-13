## Question

What is the public contract and internal shape of the rewritten `SafetyRuleEngine`?

Decide: synchronous vs. async entry points, short-circuit semantics for `StopOnFirstBlock`, how rule errors are handled, whether the engine stays in `SentinelCore.Orchestrations` or moves to a dedicated safety project, and what the constructor/dependency surface looks like so it can be driven by `SentinelCoreSettings`.
