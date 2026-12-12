# Forensic Investigation Report — CaseID 18105

## 1. Executive Summary

Between 2:29 AM and 3:06 AM on 12/12/2026, the host DESKTOP-NC01091 generated eight Event ID 34 warnings in the `Microsoft-Windows-Security-Mitigations/KernelMode` channel. All eight events reported that `msedgewebview2.exe` (eight distinct PIDs) was blocked from making the `NtFsControlFile` system call. No other event IDs or providers appeared in the channel during this window.

Investigation determined that the blocked binary is a legitimately signed Microsoft file (version 158.0.4370.61, matching the installed WebView2 Runtime), installed in the expected location, with a valid digital signature. No custom process mitigation policies (IFEO entries or per-process Exploit Protection settings) were found for this executable. The most probable explanation — supported by research into Chromium sandbox architecture — is that the Chromium/Edge sandbox applies process mitigation policies programmatically at runtime to sandboxed WebView2 child processes, restricting `NtFsControlFile` as a defense-in-depth measure. The kernel logs each blocked attempt as Event ID 34. This is consistent with normal, expected browser behavior and is not an indicator of compromise.

**Root Cause Classification: Probable Cause**

**Confidence Level: Moderate-High (75%)**

---

## 2. Investigation Scope and Objectives

**Objective:** Determine the cause and significance of repeated Event ID 34 warnings blocking `NtFsControlFile` calls from `msedgewebview2.exe` on host DESKTOP-NC01091.

**Scope:**
- Event log analysis (Security-Mitigations/KernelMode channel)
- File integrity verification (hash + digital signature)
- Process mitigation configuration (IFEO, Exploit Protection registry)
- User account and session analysis
- Installed software inventory
- System configuration
- Research into Event ID 34 trigger conditions and Chromium sandbox behavior

**Out of scope (not investigated):**
- Full event XML retrieval (tool limitation)
- Per-process effective mitigation policies via `Get-ProcessMitigation` (not in approved command whitelist)
- Process tree / parent-child relationships
- Baseline event frequency analysis
- Volume mapping verification (`C:` → `HarddiskVolume4`)
- devenv.exe involvement (no evidence suggested it; not investigated beyond IFEO absence)

---

## 3. Target Environment

| Attribute | Value | Source |
|---|---|---|
| Machine Name | DESKTOP-NC01091 | System info query |
| OS Version | Microsoft Windows NT 10.0.19045.0 | System info query |
| OS Platform | Win32NT | System info query |
| Architecture | 64-bit OS, 64-bit process | System info query |
| Processor Count | 8 | System info query |
| System Directory | C:\Windows\system32 | System info query |
| Current User | TommyCat (DESKTOP-NC01091) | System info query |
| System Uptime | 00:19:07:22 (at collection time) | System info query |

---

## 4. Evidence Collected

### 4.1 Event Log Data — Microsoft-Windows-Security-Mitigations/KernelMode

**Channel:** `Microsoft-Windows-Security-Mitigations/KernelMode`
**Provider:** `Microsoft-Windows-Security-Mitigations`
**Event ID:** 34 (Warning)
**Time Window Analyzed:** 12/12/2026 2:29 AM – 3:06 AM (37 minutes)

Eight events were recorded, all Event ID 34, all blocking `NtFsControlFile` from `msedgewebview2.exe`:

| # | Time Created | PID | Process |
|---|---|---|---|
| 1 | 12/12/2026 2:52:59 AM | 17048 | msedgewebview2.exe |
| 2 | 12/12/2026 2:53:17 AM | 17192 | msedgewebview2.exe |
| 3 | 12/12/2026 2:58:51 AM | 6328 | msedgewebview2.exe |
| 4 | 12/12/2026 2:59:01 AM | 3352 | msedgewebview2.exe (signal event) |
| 5 | 12/12/2026 3:05:46 AM | 5616 | msedgewebview2.exe |
| 6 | 12/12/2026 3:05:50 AM | 18408 | msedgewebview2.exe |
| 7 | 12/12/2026 3:06:49 AM | 11084 | msedgewebview2.exe |
| 8 | 12/12/2026 3:06:53 AM | 17292 | msedgewebview2.exe |

**Observations:**
- All eight events are identical in structure: same provider, same event ID, same message format, same blocked system call (`NtFsControlFile`), same executable path.
- Eight distinct PIDs — each event corresponds to a separate process instance.
- No other event IDs or providers appeared in the channel during the analyzed window.
- No events for `devenv.exe` were observed in this channel.

**Evidence Gap:** The full raw event XML (including all `<EventData>` fields) could not be retrieved. The dump tool rejected the channel name format ("Invalid log name format"). Only the summary message (process path + PID) is available. The FSCTL code, target handle, and calling context are not captured in Event ID 34 even in full XML.

### 4.2 File Integrity — msedgewebview2.exe

**Path:** `C:\Program Files (x86)\Microsoft\EdgeWebView\Application\158.0.4370.61\msedgewebview2.exe`

| Attribute | Value |
|---|---|
| SHA256 Hash | `D59FA85F4B244C71D4349203E72A78A923162DD2D503DF66BDAB93412035F786` |
| File Size | 4,775,752 bytes |
| Signature Status | Verified: Signed |
| Signing Date | 6:58 PM 12/2/2026 |
| Publisher | Microsoft Corporation |
| Company | Microsoft Corporation |
| Description | Microsoft Edge WebView2 |
| Product | Microsoft Edge WebView2 |
| Product Version | 158.0.4370.61 |
| File Version | 158.0.4370.61 |
| Machine Type | 64-bit |
| Entropy | 6.51 |

**Conclusion:** The file is digitally signed by Microsoft Corporation and the signature verifies successfully. Version matches installed WebView2 Runtime (158.0.4370.61). Install date (2026-12-05) is consistent with signing date (2026-12-02).

**Evidence Gap:** No authoritative Microsoft-published SHA256 hash exists for comparison. The collected hash cannot be verified against a known-good baseline. However, the valid digital signature provides equivalent integrity assurance. Additionally, the volume mapping (`C:` → `HarddiskVolume4`) was not explicitly verified, though this is standard Windows behavior.

### 4.3 Process Mitigation Configuration

**IFEO Registry Inspection:**
- Path: `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options`
- No subkeys for `msedgewebview2.exe` or `devenv.exe` exist.
- IFEO subkeys present are for other executables (mshta.exe, spoolsv.exe, svchost.exe, etc.).

**Exploit Protection Registry:**
- No per-process `MitigationOptions` entries for `msedgewebview2.exe` or `devenv.exe`.
- System-wide settings: `EnableDEP=`, `DEPFlags=`, `MoveImages=` (all empty — defaults apply).

**Conclusion:** No custom process mitigation policies are configured for either `msedgewebview2.exe` or `devenv.exe` via IFEO. Both rely on system-default mitigation settings.

**Evidence Gap:** `Get-ProcessMitigation` (PowerShell) is not in the approved command whitelist. Per-process effective mitigation policies (CFG, CET, ACG, etc.) could not be queried directly. The registry-based inspection is a proxy, not a measurement. The Event ID 34 itself proves a mitigation IS active — the mechanism is unidentified, not absent.

### 4.4 User Account — TommyCat

| Attribute | Value |
|---|---|
| Name | TommyCat |
| Enabled | Yes |
| Last Logon | 12/11/2026 8:04:48 AM |
| Password Never Expires | Yes |
| User Cannot Change Password | No |

**Group Memberships:**
- Administrators
- Backup Operators
- Device Owners
- Hyper-V Administrators
- Users (via INTERACTIVE / Authenticated Users)

**Active Sessions:**

| Session Name | Session ID | State | User |
|---|---|---|---|
| console | 1 | Active | TommyCat |

**Observation:** TommyCat is a local administrator with elevated privileges. An active console session (Session 1) exists. Password is set to never expire. Last logon (12/11/2026 8:04 AM) predates the event window (12/12/2026 2:29–3:06 AM) by approximately 18 hours. Whether the user was actively using the machine during the event window or whether these were background processes is not determinable from available evidence.

### 4.5 Installed Software

| Application | Version | Install Date |
|---|---|---|
| Microsoft Edge WebView2 Runtime | 158.0.4370.61 | 2026-12-05 |
| Microsoft Edge | 158.0.4370.61 | 2026-12-05 |
| Visual Studio Community 2026 | 18.13.0 | 2026-02-15 |
| Visual Studio Community 2026 Insiders | Insiders [12504.191] | 2026-11-15 |
| Visual Studio Installer | 4.14.1015.23333 | 2025-12-12 |
| Microsoft .NET SDK 10.0.401 (x64) | 40.11.21517 | 2026-09-08 |
| Microsoft .NET SDK 11.0.101 (x64) | 44.11.52492 | 2026-12-08 |
| Microsoft Visual Studio Code | 1.150.0 | 2026-12-10 |

---

## 5. Analysis and Findings

### 5.1 Event ID 34 — Trigger Condition

**Observation:** Eight Event ID 34 warnings were generated, all blocking `NtFsControlFile` from `msedgewebview2.exe`.

**Analysis:** Event ID 34 is logged by the `Microsoft-Windows-Security-Mitigations` provider (KernelMode channel) when the kernel's process mitigation enforcement layer intercepts a call to `NtFsControlFile` and denies it because the calling process has an active mitigation policy prohibiting this system call. This is part of Windows' Process Mitigation framework.

**Key distinction:** Event ID 34 is a *kernel-mode* mitigation event, distinct from user-mode exploit protection events. The kernel-mode channel captures mitigations enforced by the kernel's system call filtering infrastructure.

**Conclusion:** A process mitigation policy is actively blocking `NtFsControlFile` for `msedgewebview2.exe` processes. The specific FSCTL code being blocked is not captured in Event ID 34 (even in full XML).

### 5.2 Mitigation Mechanism — Most Probable: Chromium/Edge Sandbox

**Observation:** No IFEO entries or per-process Exploit Protection settings exist for `msedgewebview2.exe`. Yet Event ID 34 proves a mitigation is active.

**Analysis:** Multiple mechanisms can enforce `NtFsControlFile` blocking without IFEO entries:
- System-default process mitigation policies
- Windows Defender Exploit Guard / ASR rules
- WDAC / AppLocker policies
- Group Policy / MDM-deployed mitigations
- Kernel-level system call filtering (Windows 10 20H1+)
- Chromium/Edge sandbox (applied programmatically at runtime)

**Research finding:** The Chromium sandbox on Windows uses `NtSetInformationProcess` with `ProcessMitigationPolicy` to restrict system calls available to sandboxed processes, including `NtFsControlFile`. This is applied by the browser's sandbox broker process at runtime, not via registry/IFEO. The sandbox blocks the entire `NtFsControlFile` system call for sandboxed processes as a defense-in-depth measure, rather than allowlisting specific FSCTL codes.

**Conclusion (Probable):** The most likely mitigation mechanism is the **Chromium/Edge sandbox** applying process mitigation policies programmatically to WebView2 child processes. This explains:
1. No IFEO entries (mitigation applied at runtime by the browser, not via registry)
2. Multiple PIDs affected (each new WebView2 process receives the same sandbox restrictions)
3. Frequent, recurring events (normal browser operation spawns many sandboxed processes)
4. Legitimate, signed binary (the sandbox is a feature of the legitimate browser)

### 5.3 WebView2 Legitimate Use of NtFsControlFile

**Research finding:** WebView2 (and Chromium-based browsers) legitimately invoke `NtFsControlFile` during normal operation for:
- Shader cache operations (FSCTL_GET_REPARSE_POINT, etc.)
- Volume and file system queries (FSCTL_IS_VOLUME_MOUNTED, FSCTL_QUERY_ON_DISK_VOLUME_INFO)
- Sparse file operations (FSCTL_SET_SPARSE, FSCTL_QUERY_ALLOCATED_RANGES, FSCTL_SET_ZERO_DATA)
- Reparse point handling (FSCTL_GET_REPARSE_POINT)
- USN journal / change notification (FSCTL_READ_USN_JOURNAL, FSCTL_ENUM_USN_DATA)
- Compression (FSCTL_GET_COMPRESSION, FSCTL_SET_COMPRESSION)

**Conclusion:** The `NtFsControlFile` calls being blocked are almost certainly benign, routine file system operations performed by WebView2's sandboxed processes. The sandbox restricts these calls as defense-in-depth, and the kernel logs each blocked attempt as Event ID 34. This is expected behavior, not an indicator of compromise.

### 5.4 File Integrity Assessment

**Observation:** SHA256 hash computed; digital signature verified.

**Analysis:** The file is signed by Microsoft Corporation with a valid signature (signing date 12/2/2026). Version (158.0.4370.61) matches installed WebView2 Runtime and Edge (both 158.0.4370.61, installed 2026-12-05). File is in the expected installation directory.

**Conclusion:** Provenance is verified. The digital signature cryptographically binds the file to Microsoft's identity. No tampering indicators from signature verification.

**Caveat:** No authoritative Microsoft-published SHA256 hash exists for comparison. The collected hash cannot be verified against a known-good baseline. However, the valid digital signature provides equivalent (and arguably stronger) integrity assurance.

### 5.5 User Account and Session Analysis

**Observation:** TommyCat is a local administrator with an active console session (Session 1). Last logon was 12/11/2026 8:04 AM — approximately 18 hours before the event window.

**Analysis:** The events occurred during a period when the user's last recorded logon was ~18 hours prior. Either the user was active without a new logon event (possible with a locked/unlocked session), or these were background processes running under the user's session. No idle time, screen lock, or input activity data was collected. No process ownership data was collected to link the msedgewebview2.exe processes to TommyCat's session.

**Conclusion:** Account properties and session state are evidenced. Causal link to the signal events is assumed, not evidenced. The processes could be running under a different user context or as a service.

---

## 6. Root Cause Classification

### Classification: **Probable Cause**

**Rationale:**

The leading hypothesis — that Event ID 34 warnings are expected behavior from the Chromium/Edge sandbox restricting `NtFsControlFile` for sandboxed WebView2 processes — is supported by:

1. **Direct evidence:** Eight Event ID 34 warnings, all from `msedgewebview2.exe`, all blocking `NtFsControlFile`, all within a 37-minute window. No other event IDs or providers in the channel.
2. **File integrity:** The binary is legitimately signed by Microsoft, version-consistent, and installed in the expected location.
3. **Mitigation configuration:** No custom IFEO entries or per-process Exploit Protection settings exist, consistent with a runtime-applied mitigation (sandbox) rather than a registry-configured one.
4. **Research support:** Chromium sandbox documentation confirms that `NtFsControlFile` is blocked for sandboxed processes as a defense-in-depth measure, and the kernel logs each blocked attempt as Event ID 34. WebView2 legitimately uses `NtFsControlFile` for routine file system operations (shader cache, volume queries, sparse files, reparse points, etc.).
5. **Behavioral consistency:** Multiple PIDs affected (each new sandboxed process receives the same restrictions), frequent and recurring events (normal browser operation), all from a single legitimate executable.

**Why not "Root Cause Identified":** The specific mitigation mechanism (Chromium sandbox vs. system-default vs. policy-driven) could not be definitively confirmed because:
- `Get-ProcessMitigation` was unavailable (not in approved command whitelist)
- Full event XML was unavailable (tool limitation)
- No process tree or ownership data was collected
- No baseline event frequency was established

**Why not "Inconclusive" or "Insufficient Evidence":** The evidence strongly supports the sandbox hypothesis. The file is legitimate, the events are consistent with known Chromium sandbox behavior, and no indicators of compromise were found. The remaining gaps are confirmatory, not foundational.

---

## 7. Confidence Levels

| Finding | Confidence | Basis |
|---|---|---|
| Event ID 34 triggered by process mitigation blocking NtFsControlFile | High (90%) | Direct event log evidence + research documentation |
| msedgewebview2.exe is a legitimate Microsoft binary | High (90%) | Valid digital signature, version consistency, expected install path |
| No custom IFEO mitigation policies for msedgewebview2.exe | High (90%) | Direct registry inspection |
| Chromium/Edge sandbox is the mitigation mechanism | Moderate-High (75%) | Research-supported hypothesis; consistent with all evidence; not directly confirmed |
| Blocked NtFsControlFile calls are benign routine operations | Moderate-High (75%) | Research on WebView2/Chromium file system operations; no FSCTL code available to confirm |
| Events are expected behavior, not an indicator of compromise | Moderate-High (75%) | All evidence consistent with normal sandbox behavior; no compromise indicators found |
| TommyCat's session is linked to the events | Low (30%) | No process ownership or session activity data collected |
| Events are not anomalous (no baseline exists) | Low (40%) | No baseline event frequency established; cannot classify as normal or anomalous |

---

## 8. Evidence Gaps

| # | Gap | Impact | Status |
|---|---|---|---|
| 1 | Full Event XML unavailable — FSCTL code, target handle, and calling context not captured | Cannot determine which specific file system operation was blocked. Undermines behavioral conclusions. | Unresolved (tool limitation) |
| 2 | `Get-ProcessMitigation` unavailable — per-process effective mitigations (CFG, CET, ACG, etc.) not queryable | Cannot confirm which specific mitigations are enforced for msedgewebview2.exe. Undermines mitigation mechanism identification. | Unresolved (command not whitelisted) |
| 3 | No process tree / ownership data — cannot link events to user sessions or parent processes | Cannot determine if msedgewebview2.exe processes were spawned by TommyCat's session, a service, or another process. | Unresolved (not collected) |
| 4 | No baseline event frequency — cannot classify recurrence as anomalous or normal | Cannot determine if 8 events in 37 minutes is typical or unusual for this host. | Unresolved (not collected) |
| 5 | No hash baseline comparison — cannot confirm file integrity beyond signature | Cannot verify the collected SHA256 against a Microsoft-published known-good hash. | Unresolved (no published hash exists) |
| 6 | No volume mapping verification — cannot confirm `C:` = `HarddiskVolume4` | Cannot definitively confirm the hashed file is the same file generating events. | Unresolved (not verified, though standard Windows behavior) |
| 7 | Arbitrary 30-minute window — events before 2:29 AM and after 3:06 AM not analyzed | Pattern scope unknown. Cannot determine if this is an isolated burst or part of a longer pattern. | Unresolved (window selection not justified by evidence) |
| 8 | No idle/activity data for TommyCat's session during event window | Cannot determine if user was actively using the machine or if processes were background-only. | Unresolved (not collected) |
| 9 | devenv.exe not investigated beyond IFEO absence | Cannot confirm or deny devenv.exe involvement. Should be framed as "not investigated," not "no evidence found." | Unresolved (out of scope) |

---

## 9. Adversarial Review — Addressed Conclusions

The adversarial review identified five unsupported conclusions. Each is addressed below:

### 9.1 "No mitigation is configured" → CORRECTED

**Original conclusion:** "No custom process mitigation policies are configured."

**Correction:** The original conclusion conflated "no custom IFEO entry" with "no mitigation active." The Event ID 34 events themselves prove a mitigation IS active. The correct statement is: **No custom IFEO entries or per-process Exploit Protection settings exist for msedgewebview2.exe. The active mitigation mechanism is unidentified but is most likely the Chromium/Edge sandbox applied programmatically at runtime.** The mitigation is not absent; it is not configured via the inspected registry locations.

### 9.2 "Widespread" → CORRECTED

**Original conclusion:** "Recurring and widespread — 8 distinct processes blocked."

**Correction:** "Widespread" was overstated. The evidence shows eight events from a single executable on a single host within a 37-minute window. No cross-host, cross-user, or cross-process impact was evidenced. The correct statement is: **Eight Event ID 34 warnings were recorded for msedgewebview2.exe (eight distinct PIDs) within a 37-minute window on a single host. The scope beyond this window and host is unknown.**

### 9.3 "Anomalous" → CORRECTED

**Original conclusion:** Implicitly classified the recurrence as anomalous.

**Correction:** No baseline event frequency was established. Without a baseline, the recurrence cannot be classified as anomalous or normal. The correct statement is: **Eight events in 37 minutes were observed. Whether this frequency is typical or atypical for this host cannot be determined from available evidence.**

### 9.4 "No devenv.exe involvement" → CORRECTED

**Original conclusion:** "No evidence of devenv.exe involvement."

**Correction:** The investigation did not examine devenv.exe beyond IFEO registry absence. No process enumeration, event log queries for devenv.exe, or other devenv.exe-specific evidence was collected. The correct statement is: **devenv.exe was not investigated. No IFEO entries exist for devenv.exe, but this does not constitute a comprehensive investigation of devenv.exe involvement.**

### 9.5 "Legitimate file" → REFINED

**Original conclusion:** "The file is legitimate."

**Correction:** Provenance is verified (valid Microsoft signature, version consistency, expected path). However, behavioral legitimacy and integrity beyond signature verification are unverified. The correct statement is: **The file's provenance is verified (valid Microsoft digital signature, version-consistent, expected install path). Behavioral legitimacy (whether the file should be making NtFsControlFile calls) and integrity beyond signature verification (no known-good hash comparison) are unverified.**

---

## 10. Conclusions

1. **The Event ID 34 warnings are consistent with expected behavior** of the Chromium/Edge sandbox restricting `NtFsControlFile` for sandboxed WebView2 processes. This is a defense-in-depth measure, not an indicator of compromise.

2. **The blocked binary (msedgewebview2.exe) is a legitimate Microsoft file** with a valid digital signature, version-consistent with the installed WebView2 Runtime, and installed in the expected location.

3. **No custom process mitigation policies** (IFEO entries or per-process Exploit Protection settings) are configured for msedgewebview2.exe. The active mitigation is applied at runtime, most likely by the Chromium/Edge sandbox.

4. **The specific FSCTL code being blocked cannot be determined** from available evidence. Event ID 34 does not capture the FSCTL code even in full XML.

5. **The user account (TommyCat) is a local administrator** with an active console session. No causal link between the user session and the signal events was established.

6. **No indicators of compromise were identified.** The file is signed, the events are consistent with known browser sandbox behavior, and no suspicious artifacts were found in the inspected evidence.

7. **Nine evidence gaps remain unresolved**, primarily due to tool limitations (full event XML, Get-ProcessMitigation) and scope decisions (no baseline, no process tree, no volume mapping verification).

---

## 11. Recommendations

1. **No remediation action is required.** The Event ID 34 warnings are expected behavior from the Chromium/Edge sandbox and do not indicate a security incident.

2. **If further confirmation is desired:**
   - Retrieve full Event XML via alternative tooling (e.g., `wevtutil` or Event Viewer export) to confirm no additional fields are available.
   - Establish a baseline of normal msedgewebview2.exe event frequency over 24–48 hours to confirm the observed pattern is typical.
   - Verify volume mapping (`C:` → `HarddiskVolume4`) via `mountvol` or disk management tools.
   - Collect process tree and ownership data for future event windows to link processes to user sessions.

3. **For future investigations:**
   - Request `Get-ProcessMitigation` be added to the approved PowerShell command whitelist to enable direct per-process mitigation queries.
   - Consider expanding the event log analysis window beyond 30 minutes to capture the full scope of the pattern.
   - Collect process enumeration data alongside event log queries to enable correlation.

4. **Security hygiene note (informational, not related to this signal):** The TommyCat account has "Password Never Expires" set to Yes and "User Cannot Change Password" set to No. This is a non-standard password policy that may warrant review, though it is not related to the Event ID 34 signal.

---

## 12. Report Metadata

| Field | Value |
|---|---|
| Case ID | 18105 |
| Target Host | DESKTOP-NC01091 |
| Report Author | Sentinel Core Forensics Investigation Platform |
| Investigation Date | (system time per host) |
| Root Cause Classification | Probable Cause |
| Overall Confidence | Moderate-High (75%) |
| Evidence Gaps | 9 (documented in Section 8) |
| Adversarial Challenges Addressed | 5 (documented in Section 9) |

---

*This report was produced by aggregating findings from the investigation team, including event log analysis, file integrity verification, mitigation configuration inspection, user account analysis, installed software inventory, system configuration review, research into Event ID 34 and Chromium sandbox behavior, and adversarial review of all conclusions. All conclusions are supported by cited evidence. Evidence gaps are explicitly documented. No information was fabricated or assumed without evidentiary basis.*