# Fan-In Inlet Design

**Class:** Design (Intent Authority)
**Status:** Design only — not implemented

## Purpose

SentinelCore accepts Signals from the operator console and nothing else. Authorized automated systems — sensors, collectors, platform services — produce Signals of their own, and today they have no approved way in.

The Inlet is the admission boundary that lets those systems submit Signals to a host, without becoming a second pipeline and without weakening the trust model that already governs operator input.

## Objectives

- Let authorized automated systems submit Signals to a specific host.
- Prove three things together at admission: who claims to be sending, whether that sender is registered for this host, and whether the sender holds the host's key.
- Keep every Signal subject to the same Provenance, integrity, and Safety treatment as a first submission.
- Keep the platform's guarantees intact when no operator is present.

## Design philosophy

- **Admission is a trust boundary, so it fails closed.** An unverified caller is rejected, never guessed at.
- **Identity comes from authentication, never from a claim.** A sender never declares who it is; the host decides.
- **Many entry points, one pipeline.** Fan-in is not many pipelines. An Inlet that grows its own processing path has stopped being an Inlet.
- **Duplicates describe one incident.** Several systems reporting the same event must not multiply into several investigations.
- **Automated systems raise urgency; only a human disposes of it.** A machine may say "this needs attention". It may never say "this is handled".

## Architectural constraints

- No path from any entry point to a model may bypass Provenance or the Safety Gate.
- The Case Flow Engine remains the only owner of Case Status.
- The Signal Source Registry is the only registry in the platform. There is no registry abstraction for the signing key: that key is created at install time and never lives in source.
- The security project keeps no dependency on other platform projects; admission consumes its contracts rather than reaching inside it.
- Anything that must keep working without an operator session cannot live in the operator UI.

## Success criteria

- An authorized automated system can submit a Signal end to end without any operator action.
- An unauthenticated, unregistered, or policy-violating caller is rejected with a recorded reason.
- One incident reported by several systems produces one investigation.
- Disabling the operator UI mid-flight changes nothing about the platform's ability to keep its guarantees.

## Non-functional requirements

- Admission is bounded: an unauthenticated caller cannot consume parsing or model work.
- Per-source volume is bounded, and exhaustion is a recorded rejection rather than silent loss.
- Admission decisions are attributable after the fact: which system, which key, which correlation.
- The Inlet is horizontally safe: two instances admitting concurrently cannot double-dispatch.

## Long-term direction

Sources become operational data rather than a build-time list, with their own lifecycle. Delivery channels beyond in-app presence remain a separate, later concern; the Inlet admits signals, it does not notify humans.
