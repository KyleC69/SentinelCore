# MCP Server Registry Protocol

**Class:** Protocol (Invariant Authority)
**Status:** Current

This document states behaviour that must remain true regardless of implementation.

## Separation invariants

1. **Registration grants nothing.** A registered server confers no tool access on any agent.
2. **Authorization is external to the registry.** Tool access is expressed through agent presets and call-site selection, never through server registration.
3. **The registry is not a policy point.** Per-tool policy belongs to the Safety Gate.

## Lifecycle invariants

1. **Every server is in exactly one state**: stopped, starting, connected, or error.
2. **A server contributes tools only while connected.**
3. **Starting performs a handshake and a tool listing within a bounded time**; exceeding the bound is an error, not an indefinite wait.
4. **Caller cancellation returns the server to stopped**, not error.
5. **Starting or stopping refreshes the tool set** and notifies consumers.
6. **Disposal stops connected clients.**

## Failure invariants

1. **One failed server never prevents other servers from loading.**
2. **One failed tool listing never discards tools from other connected servers.**
3. **A corrupt or unreadable definition store yields an empty definition set**, after logging, and does not prevent startup.
4. **A persistence failure does not leave a phantom in-memory registration.**
5. **Duplicate server identities are rejected.**
6. **Tool-name collisions between servers resolve deterministically to the first encountered entry, with a warning.**
7. **A collision with a local tool is a defect and stops agent construction.**

## Persistence invariants

1. **Definitions are data**, persisted and reloaded; adding a provider requires no build.
2. **Definition writes are atomic.** A reader never observes a partial document.
3. **Authentication material is never written to the definition file.**

## Agent-binding invariants

1. **Tools are bound at agent construction.** The registry never mutates an agent that has already been built.
2. **An agent receives only connected providers' tools**, filtered by its authorization.
3. **An empty tool group is valid.** Startup succeeds even when no provider is reachable.
