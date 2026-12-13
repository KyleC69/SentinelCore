## Question

How does `SentinelCoreSettings.SafetyEngine` map into the runtime safety engine options?

Decide: whether the engine consumes `SafetyEngineSettings` directly or a separate runtime options type, how custom blocklist terms/patterns are merged with defaults, whether the engine can be disabled via settings, and where the mapping code lives (options initializer, DI registration, or `SafetyExecutor`).
