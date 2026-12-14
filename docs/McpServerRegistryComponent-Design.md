# MCP Server Registry Design

**Class:** Design (Intent Authority)
**Status:** Current

## Purpose

The registry exists so that connecting to an external tool provider is a separate concern from which agent is allowed to use its tools.

A server definition says how to reach a server and how to identify it. It deliberately says nothing about who may use what. Keeping those apart means a server can be added, fixed, or retired without renegotiating every agent.

## Objectives

- Manage external tool providers independently of agent assignment.
- Make a server definition portable and inspectable: connection and identity only.
- Keep an unreachable or broken server from taking the rest of the platform down with it.
- Make the set of available tools reflect what is actually connected, not what is configured.

## Design philosophy

- **Registration is not authorization.** Being registered with the platform grants no agent access to anything.
- **A definition is data, not code.** Adding a provider is an operator action, not a build.
- **Partial failure is normal.** One broken provider is a logged failure, never a platform outage.
- **Live truth over declared truth.** Only a connected server contributes tools; a configured but unreachable server contributes nothing.
- **Failures are attributable.** A provider that fails is identified by name, with a reason.

## Architectural constraints

- The registry owns connection lifecycle for external providers; it does not own agent tool selection.
- Tool authorization is expressed through agent presets and call-site selection, never through the registry.
- A corrupt or unreadable definition store degrades to an empty set rather than preventing startup.
- The registry does not push tools into agents that are already built; a rebuilt agent picks up the current set.
- Tool naming collisions between servers are resolved deterministically and reported; a collision between local tools is a defect and stops construction.

## Success criteria

- An operator can add, start, stop, and remove a provider without touching code.
- The platform starts and runs usefully when every configured provider is unreachable.
- The tools an agent receives are exactly those of the connected providers, filtered by that agent's authorization.
- A provider failure can be traced to the provider and the reason.

## Non-functional requirements

- Connection, handshake, and tool listing are all bounded in time.
- Starting or stopping a provider refreshes the available tool set and notifies consumers.
- Token material for authenticated providers is stored protected at rest, never in the definition file.
- Definition writes are atomic; a reader never observes a partially written document.

## Long-term direction

The registry is expected to stay a connection-and-identity concern. Per-agent authorization belongs to presets and selection, and per-tool policy belongs to the Safety Gate. Neither should migrate here.
