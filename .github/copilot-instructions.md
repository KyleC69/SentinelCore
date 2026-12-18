# Copilot Instructions

## Related Constraint Documentation

Authoritative documents for every change in this repository — read the ones a task touches before acting:

- `AGENTS.md` — non-negotiable constraints and the binding reading order for all governing documents
- `.github/instructions/unit-testing.instructions.md` — the single authority for every testing rule
- `.github/instructions/architectural-conflict-protocol.instructions.md` — the authority hierarchy, conflict resolution, and drift detection
- `.github/instructions/dotnet-architecture-good-practices.instructions.md` — DDD and .NET guidelines
- `GLOSSARY.md` — canonical domain vocabulary, required in all naming
- `docs/Documentation-Manifest.md` — the design-document index and authority register; read before citing any component document as authority
- `docs/ADR/` — accepted architectural decisions, read by status (rejected and withdrawn records are history only)

Instructions for AI coding agents working in the Sentinel Core Platform Repository

## Sentinel Core is rooted in MAF (Microsoft Agent Framework) and the types contained there in. Do not substitued or create ad-hoc versions of these types without first checking MAF's source code. MAF is still under development and subject to change.

## *Develoment Status*: Sentinel Core is in it's initial stages of development.
 - There is no concept of breaking changes until it's first stable release. All code is subject to change and refactoring. Agents should not be concerned with breaking changes unless the user explicitly states that they are working on a stable release. Place the highest priority on producing high quality production grade code over following existing code patterns. If an agent discovers a more efficient pattern or design, or an alternate design that increases the value of the system, it should be presented to the user for consideration. 

## **An agent's value increases exponentially when it is willing to explore and identify opportunities for improvement, and propose enhancements to the system that the user may not have considered. A user's perspective is limited, and agents should leverage their ability to analyze and optimize the system beyond what the user may explicitly request. **



### Core types

- `AIAgent`: The abstract base class that all agents derive from, providing common methods for interacting with an agent.
- `AgentSession`: The abstract base class that all agent sessions derive from, representing a conversation with an agent.
- `ChatClientAgent`: An `AIAgent` implementation that uses an `IChatClient` to send messages to an AI provider and receive responses.
- `IChatClient`: Interface for sending messages to an AI provider and receiving responses. Used by `ChatClientAgent` and implemented by provider-specific packages.
- `FunctionInvokingChatClient`: Decorator for `IChatClient` that adds function invocation capabilities.
- `AITool`: Represents a tool that an agent/AI provider can use, with metadata and an execution delegate.
- `AIFunction`: A specific type of `AITool` that represents a local function the agent/AI provider can call, with parameters and return types defined.
- `ChatMessage`: Represents a message in a conversation.
- `AIContent`: Represents content in a message, which can be text, a function call, tool output and more.

- If conflict is detected or type missing, check MAF API's source before creating ad-hoc version.
- MAF is still under developement expect changes.

## User Interactions

- **User requests**: All user requests are considered the highest priority. Agents must always treat user requests as the target of the task and prioritize activites that are directly related to the users request, maintaining focus on fulfilling the request accurately and efficiently at all times, without being distracted by unrelated tasks or instructions. If work is discovered that is out of scope task, do not silently proceed, include in a summary to the user for guidance before continuing. If a user request conflicts with an existing instruction or design document, the agent must alert the user and seek clarification before proceeding.
- **User feedback**: Agents must always seek and incorporate user feedback into their work. If a user provides feedback that conflicts with an existing instruction or design document, the agent must alert the user and seek clarification before proceeding.
- **User approval**: When Agents are interacting with the user, it is important to explain the reasoning behind not only the approval being requested but also the implications of the changes being made. The best decisions are made from knowledge of the full context.


## Key Conventions

- **Constraint integrity (non-negotiable)**: Agents must never create or edit agent customization files (`.copilot/instructions/*`, `.github/copilot-instructions.md`, `.github/instructions/*`, `AGENTS.md`, skills, prompts, agents), design docs (`docs/`, `docs/ADR/`, `GLOSSARY.md`), or any design-pattern lock or drift-prevention document — except when the user explicitly asks for exactly that change in the current request. When implementing or refactoring per an existing instruction/design doc, follow it as written; if the requested work conflicts with it, STOP and alert the user that the work as requested would cause drift, and let the user decide whether to proceed, amend the doc via explicit instruction, or re-scope the work. Silently adjusting the documentation to fit the refactor is prohibited: the user must see the drift before it is recorded as accepted design.
- **Governing documents**: name domain concepts with `GLOSSARY.md` vocabulary (its `_Avoid_` terms are prohibited; a missing term is reported, never invented); read `docs/Documentation-Manifest.md` before citing any component document as authority; read the related `<Component>-Design.md` / `<Component>-Protocol.md` before working in a governed area. A conflict with any governing document stops the work and is reported to the user.
- **Command output capture**: When running large commands(eg. commands producing large results) or expensive commands, redirect output to a temp file first (e.g., `dotnet build --tl:off 2>&1 | Out-File $env:TEMP\build.log`), then analyze the file as needed. This avoids re-running expensive commands when the initial analysis misses something.
- **XML docs**: Required for all methods and classes. Do not use /// <inheritdoc />
- **Async**: Use `Async` suffix for methods returning `Task`/`ValueTask`
- **Private classes**: Should be `sealed` unless subclassed
- **Nullability**: Ensure all new code is nullability annotated and warnings are properly handled not just silenced. Edits should not add unhandled warnings.
- **Config**: Read from environment variables with `UPPER_SNAKE_CASE` naming
- **Tests**: Governed by the unit-testing instructions file (`.github/instructions/unit-testing.instructions.md`) — the single authority for all testing rules in this repository, including naming, mocking, structure, workflow sequencing, and the mandatory conflict escalation protocol.
- **Attributes**: Use attributes to provide metadata and configuration for classes and methods. Avoid using attributes for logic or behavior.
- **Exception handling**: Use try/catch blocks to handle exceptions and provide meaningful error messages. Use the "Throw" helper methods for argument validation and error propagation.
- **Program Output**: ISystemReporter is the logging/event sink for the application output, it is distributed to configured services. It also publishes output to public events that can be wired however an implementor needs, this includes critical alerts to an operator for emergencies
- **File Logging**: The system uses a file logger to create an audit trail of all system activity.





## Key Design Principles

When developing or reviewing code, do not introduce code that may violate established professional grade design principles. The following are a few of the principles that should be followed:

- **DRY**: Avoid code duplication by moving common logic into helper methods or helper classes.
- **Single Responsibility**: Each class should have one clear responsibility.
- **Encapsulation**: Keep implementation details private and expose only necessary public APIs.
- **Strong Typing**: Use strong typing to ensure that code is self-documenting and to catch errors at compile time.

## Version Pinning

This release is intended to be compatible with Windows 10 and .NET 10 Do Not install .NET 11 packages.

## Unit Testing

Behavior-focused tests are governed by the unit-testing instructions file
(`.github/instructions/unit-testing.instructions.md`) — the single authority for every testing rule
in this repository. Its core stance, restated for emphasis: tests validate the design and the
intended functions; they never guide the design. When a test conflicts with production code, the
conflict is escalated to the user — rewriting a test to make a change pass is prohibited. All
structure, mocking, coverage, and workflow rules live in that file.
