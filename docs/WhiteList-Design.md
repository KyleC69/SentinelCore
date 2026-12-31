
# White List Design

**Class:** Design (Intent Authority)
**Status:** Design note — matching path not implemented yet

This document states the intent for operator-declared benign signals. Current implementation details are in [Memory Layer](MemoryLayerComponent.md) and [Case Flow Engine](CaseFlowEngineComponent.md); the runtime gate is not wired into the connected workflow yet.

- The whitelist is simply a list of signal Id's that are considered by the operator to be benign in their environment and no case or investigation should be generated for these signals. They are log only.
- The whitelist table is a simple table with the following columns (as mapped by `SignalWhitelistEntity` in the current schema):
  - id (int)  <-- This is the primary key of the whitelist table. It is an auto-incrementing integer.
  - SignalId (int)  <-- The id of the benign signal; a foreign key into the Signals table.
  - CreatedBy (string)
  - Created (datetime)
  - UpdatedBy (string)
  - Updated (datetime)
  - HitCount (int) <- This is the number of times this signal has been seen and matched in the whitelist. It is incremented each time a signal is matched in the whitelist. - For intelligence anomaly detection and statistics, this is a useful metric to know how many times a signal has been seen and matched in the whitelist.
  - LastHit (datetime) <- This is the last time this signal was seen and matched in the whitelist. It is updated each time a signal is matched in the whitelist. - For intelligence anomaly detection and statistics, this is a useful metric to know when was the last time a signal was seen
  - IsActive (boolean) <- Nothing is ever deleted from DB only enabled/disabled. This is to preserve history of audit trail. Once added, it can only be inactive.
  - Notes (string) <- The operator's free-text note recorded when the entry is added.

- The whitelist is maintained by the operator and an entry once entered can only be de-activated never deleted. The hitcount and last hit are updated each time the whitelisted signal is seen. Stats on all signals are maintained for intelligence anomaly detection and statistics. The whitelist is used to prevent alerting on known benign signals.

When a signal enters the system the pattern check executor checks the Signal table for an existing signal with the same "pattern" or semantic embedding with at least a 95% similarity.

**If a match is found, the system logs the event normally,then checks if the matched signal id is in the whitelist table, if it is in whitelist processing of this signal is terminated normally.**  **If it is not in whitelist, one more check is performed for an open case on the signal, if there is a case and it is not in a terminal state, an alert is sent to the operator detailing the stalled case status and a warning is logged. This is done to prevent a signal to go uninvestigated or a case to go cold. In this scenario there should always be a case found in the system, if not a critical failure has ocurred and a critical alert is generated in UI and logged. Processing of this signal is terminated. System will remain running and will continue to process other signals as this may be an isolated incident.**

**If no match is found in the Signal table it cannot be in whitelist, the system considers it a new signal sends it through the pipeline and generates a case for investigation.**

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 | Reconciled the column list with the implemented SignalWhitelistEntity mapping (integer SignalId foreign key, Created/Updated names, Notes column); stated the entity source in the column header |


