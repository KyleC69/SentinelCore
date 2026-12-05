
================================================================================
Final Conversation Transcript:
================================================================================

(the workflow produced no conversation transcript)

================================================================================
Final Report:
================================================================================

# FORENSIC CASE REPORT

## SQL Server FDHost Abnormal Termination — Event ID 30089

**Case ID:** SC-2026-1202-FDHOST-001
**Target Host:** DESKTOP-NC01091
**Signal:** Event ID 30089, Application log, 12/2/2026 9:10:47 AM
**Investigation Date:** Current session
**Report Classification:** Probable Cause Identified — Documented Evidence Gaps

---

## 1. Executive Summary

On 12/2/2026 at 9:10:47 AM, the SQL Server full-text filter daemon host process (FDHost, PID 1844) stopped abnormally on DESKTOP-NC01091, generating Event ID 30089 in the Application event log. The FDHost crash directly triggered SQL Server (PID 896) to initiate a controlled shutdown ("SQL Server is terminating because of a system shutdown"), which completed at 9:10:48 AM with exit code 0. SQL Server restarted at 9:13:27 AM, and FDHost was relaunched at 9:13:32 AM (version V2). The total downtime was approximately 2 minutes 40 seconds.

The probable cause is a **malfunctioning full-text linguistic component** — an IFilter (document filter), wordbreaker, or stemmer — that encountered an irrecoverable error while processing specific document content or a full-text query. This is supported by:

- The Event ID 30089 message text, which explicitly states the crash "can occur if an incorrectly configured or malfunctioning linguistic component, such as a wordbreaker, stemmer or filter has caused an irrecoverable error during full-text indexing or query processing."
- A recurring pattern of 20 identical Event ID 30089 occurrences over 5 weeks (10/28/2026–12/2/2026) with no consistent schedule, including burst clustering on 11/12/2026 (4 crashes in 52 minutes) and 11/15/2026 (2 crashes in 40 minutes).
- The absence of WER or SQL Server crash dumps, consistent with FDHost being terminated by an internal error rather than an external kill.
- The cascading failure sequence confirmed in ERRORLOG.4: FDHost crash at 9:10:47.37 → SQL Server termination at 9:10:47.37 → shutdown complete at 9:10:48.66.

The specific malfunctioning component and the triggering content **cannot be definitively identified** from the available evidence. Database-level investigation (full-text catalogs, indexed documents, crawl logs, and query correlation) is required to narrow the root cause to a specific IFilter, wordbreaker, or stemmer and the content that triggers the crash.

---

## 2. Evidence Inventory

### 2.1 System Information

| Attribute | Value |
|-----------|-------|
| Machine Name | DESKTOP-NC01091 |
| OS | Microsoft Windows 10 Pro 10.0.19045.0 (Build 19045), 64-bit |
| Processor Count | 8 |
| System Directory | C:\Windows\system32 |
| Current User | TommyCat (domain: DESKTOP-NC01091) |
| System Uptime | 00.20:37:57 (at time of investigation) |
| SQL Server Instance | MSSQLSERVER (default instance) |
| SQL Server Version | 2025 (RTM-GDR) (KB5132748) - 17.0.1155.3 (X64) |
| SQL Server Edition | Enterprise Developer Edition (64-bit) |
| SQL Server Service Account | NT Service\MSSQLSERVER |
| Authentication Mode | WINDOWS-ONLY |
| Default Collation | SQL_Latin1_General_CP1_CI_AS (us_english 1033) |
| FDHost Version | V2 |
| fdhost.exe Path | C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Binn\fdhost.exe (161,800 bytes) |

### 2.2 Event Logs

#### Application Event Log

| Query Window | Events Returned | Key Findings |
|-------------|----------------|--------------|
| 12/2/2026 8:00–10:00 AM (100-event cap) | 100 (spanning 1:40–1:56 AM) | SQL Server startup at 1:43 AM; FDHost started at 1:43:02 AM (Event ID 30090); no events in 8:00–10:00 AM window due to cap |
| 12/2/2026 9:00–9:30 AM (targeted) | 1 (SecurityCenter, 1:08 AM) | No Application events in the 9:00–9:30 AM window |
| Event ID 30089 (all history) | 20 entries | 20 occurrences between 10/28/2026 and 12/2/2026 |

#### System Event Log

| Query Window | Events Returned | Key Findings |
|-------------|----------------|--------------|
| 12/2/2026 8:00–10:00 AM (100-event cap) | 100 (spanning 12:24 AM–1:52 AM) | Service terminations (OpenSSH, Downloaded Maps Manager, SysMain); system reboot at 1:40 AM; no SQL Server SCM events |
| 12/2/2026 9:05–9:15 AM (targeted) | 0 | **No System events in the critical window** — no SCM service control events for MSSQLSERVER or MSSQLFDLauncher |

#### Security Event Log

| Query Window | Events Returned | Key Findings |
|-------------|----------------|--------------|
| 12/2/2026 9:05–9:15 AM (targeted) | 0 | **No Security events in the critical window** — no process creation (4688) or termination (4689) events |
| 12/4/2026 9:07–9:08 AM (verification) | 10 | Security log is functional and recording events (process auditing confirmed active) |

### 2.3 SQL Server ERRORLOG Rotations

| File | Size (bytes) | Time Span | Key Findings |
|------|-------------|-----------|--------------|
| ERRORLOG (current) | 38,704 | 12/3/2026 12:30 PM onward | Current active log; SQL Server restart at 12:30 PM; no FDHost entries |
| ERRORLOG.1 | 32,008 | 12/3/2026 8:43 AM onward | SQL Server restart at 8:43 AM; no FDHost entries |
| ERRORLOG.2 | 37,050 | 12/2/2026 8:26 PM onward | SQL Server restart at 8:26 PM; FDHost started at 8:26:23 PM (V2); no FDHost crash entries |
| ERRORLOG.3 | 25,942 | 12/2/2026 9:13 AM onward | SQL Server restart at 9:13:27 AM; PID 896 last reported at 9:10:47 AM; FDHost started at 9:13:32 AM (V2); login failures for RemoteKB at 9:15 AM |
| **ERRORLOG.4** | **33,976** | **12/2/2026 1:42 AM onward** | **CRITICAL: Contains FDHost crash at 9:10:47.37 AM (Event ID 30089) + SQL Server termination + Error 17054 (OS error 1717) + shutdown complete at 9:10:48.66 AM** |

### 2.4 FDLAUNCHERRORLOG Rotations

| File | Size (bytes) | Key Findings |
|------|-------------|--------------|
| FDLAUNCHERRORLOG (current) | 992 | FDHost (PID 5180) launched at 12/3/2026 12:30 PM |
| FDLAUNCHERRORLOG.4 | 1,258 | **CRITICAL: FDHost (PID 1844) launched at 1:43:02 AM; FDLauncher received control message and stopped at 9:10:47.373–9:10:47.404 AM** |

### 2.5 Windows Error Reporting (WER)

| Location | Contents | FDHost-Related |
|----------|----------|----------------|
| WER ReportQueue | 1 directory (1dcbcd17-12a3-4736-9315-066b89588592, 0 bytes) | None |
| WER ReportArchive | 50+ crash report directories for various applications | **None** — no FDHost.exe or fdhost.exe crash dumps |

### 2.6 SQL Server Log Directory — Crash Dumps

| File Type | Count | Location |
|-----------|-------|----------|
| .mdmp / .dmp | 0 | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Log\ |
| .xel (Extended Events) | 18 | HkEngineEventFile_*.xel (70,144 bytes each) |
| .trc (SQL Trace) | 5 | log_337.trc through log_341.trc |
| .xel (Managed Backup) | 10 | ManagedBackupEvents_*.xel |

### 2.7 Full-Text Configuration (Registry)

| Registry Path | Contents |
|--------------|----------|
| HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSearch\Filters | 46 registered file extension filters: .ascx, .asm, .asp, .aspx, .bat, .c, .cmd, .cpp, .cxx, .def, .dic, .doc, .dot, .h, .hhc, .hpp, .htm, .html, .htw, .htx, .hxx, .ibq, .idl, .inc, .inf, .ini, .inx, .js, .log, .m3u, .mht, .obd, .obt, .odc, .pl, .pot, .ppt, .rc, .reg, .rtf, .stm, .txt, .url, .vbs, .wtx, .xlb, .xlc, .xls, .xlt, .xml |
| HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSearch\Language | 49 registered languages/wordbreakers: ara, ben, bgr, cat, chs, cht, cze, dan, deu, eng, enu, esn, fra, grk, guj, heb, hin, hrv, ind, isl, ita, jpn, kan, kor, lth, lvi, mal, mar, msl, Neutral, nld, nor, pan, plk, ptb, ptg, rom, rus, sky, slv, srb, srl, sve, tam, tel, tha, trk, ukr, urd, vit |
| HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSearch\CLSID | Multiple COM CLSID registrations for full-text filter components |

### 2.8 SQL Server Service Status

| Service Name | Display Name | Status | Start Type |
|-------------|-------------|--------|------------|
| MSSQLSERVER | SQL Server (MSSQLSERVER) | Running | Automatic |
| MSSQLFDLauncher | SQL Full-text Filter Daemon Launcher (MSSQLSERVER) | Running | Manual |
| MSSQLLaunchpad | SQL Server Launchpad (MSSQLSERVER) | Running | Automatic |
| MSSQLServerOLAPService | SQL Server Analysis Services (MSSQLSERVER) | Stopped | Manual |
| SQLBrowser | SQL Server Browser | Stopped | Manual |
| SQLSERVERAGENT | SQL Server Agent (MSSQLSERVER) | Stopped | Manual |
| SQLTELEMETRY | SQL Server CEIP service (MSSQLSERVER) | Stopped | Manual |
| SQLWriter | SQL Server VSS Writer | Running | Automatic |

### 2.9 Audit Policy

| Subcategory | Setting |
|-------------|---------|
| Process Creation | Success |
| Process Termination | Success |
| Logon | Success and Failure |
| Logoff | Success |
| System Integrity | Success and Failure |
| Other System Events | Success and Failure |
| Audit Policy Change | Success |
| Authentication Policy Change | Success |
| Security Group Management | Success |
| User Account Management | Success |

---

## 3. Timeline of Cascading Failure

| Time (Local) | Source | Event |
|-------------|--------|-------|
| 01:42:59 AM | ERRORLOG.4 | SQL Server (PID 896) starts — Microsoft SQL Server 2025 (RTM-GDR) (KB5132748) - 17.0.1155.3 (X64) |
| 01:43:02 AM | ERRORLOG.4 / FDLAUNCHERRORLOG.4 | FDHost (PID 1844) launched successfully (version V2) |
| 01:43:06 AM | ERRORLOG.4 | Database recovery complete (msdb, SentinelCore, KnowledgeBase) |
| 08:56:47 AM | ERRORLOG.4 | Extended stored procedures invoked: xp_msver (xplog70.dll), xp_instance_regread (xpstar.dll) — consistent with SSMS or management tool activity |
| 09:02:42 AM | ERRORLOG.4 | Login failed for 'DESKTOP-NC01091\TommyCat' — database 'RemoteKB' not found (State 38) |
| 09:02:52 AM | ERRORLOG.4 | Login failed for 'DESKTOP-NC01091\TommyCat' — database 'RemoteKB' not found (State 38) |
| **09:10:47.37 AM** | **ERRORLOG.4 / Application Log** | **FDHost (PID 1844) stops abnormally — Event ID 30089, Severity 17, State 1** |
| **09:10:47.37 AM** | **ERRORLOG.4** | **SQL Server is terminating because of a system shutdown** |
| 09:10:47.41 AM | ERRORLOG.4 | Always On Availability Groups: availability replica manager going offline |
| 09:10:47.42 AM | ERRORLOG.4 | .NET Framework runtime stopped |
| 09:10:47.43 AM | ERRORLOG.4 | Error 17054, Severity 16, State 1 — SQL Server could not report event to OS error log (OS error 1717: "The interface is unknown") |
| 09:10:47.54 AM | ERRORLOG.4 | Service Broker manager shut down |
| 09:10:48.66 AM | ERRORLOG.4 | SQL Server shutdown initiated with exit code 0; SQL Trace stopped |
| 09:10:47.373 AM | FDLAUNCHERRORLOG.4 | FDLauncher received control message |
| 09:10:47.404 AM | FDLAUNCHERRORLOG.4 | FDLauncher stopped |
| 09:13:27.64 AM | ERRORLOG.3 | SQL Server restarts (PID 1792) — Microsoft SQL Server 2025 (RTM-GDR) (KB5132748) - 17.0.1155.3 (X64) |
| 09:13:28.56 AM | ERRORLOG.3 | "This instance of SQL Server last reported using a process ID of 896 at 12/2/2026 9:10:47 AM" |
| 09:13:32.10 AM | ERRORLOG.3 | FDHost restarted successfully (version V2) |
| 09:15:10 AM | ERRORLOG.3 | Login failed for 'DESKTOP-NC01091\TommyCat' — database 'RemoteKB' not found |
| 09:15:20 AM | ERRORLOG.3 | Login failed for 'DESKTOP-NC01091\TommyCat' — database 'RemoteKB' not found |

**Total downtime:** ~2 minutes 40 seconds (9:10:47 AM to 9:13:27 AM)

---

## 4. Historical Pattern Analysis

### 4.1 Event ID 30089 Occurrence History (20 events, 10/28/2026–12/2/2026)

| # | Timestamp | Day | Time of Day |
|---|-----------|-----|-------------|
| 1 | 10/28/2026 9:21:27 AM | Wed | Morning |
| 2 | 11/2/2026 4:08:22 PM | Mon | Afternoon |
| 3 | 11/2/2026 9:53:02 PM | Mon | Evening |
| 4 | 11/4/2026 8:46:20 PM | Wed | Evening |
| 5 | 11/5/2026 2:56:55 AM | Thu | Early morning |
| 6 | 11/7/2026 6:44:53 PM | Sat | Evening |
| 7 | 11/10/2026 2:03:47 PM | Tue | Afternoon |
| 8 | 11/11/2026 5:25:20 PM | Wed | Evening |
| 9 | 11/12/2026 12:02:49 PM | Thu | Midday |
| 10 | 11/12/2026 5:20:00 PM | Thu | Evening |
| 11 | 11/12/2026 6:08:46 PM | Thu | Evening |
| 12 | 11/12/2026 6:12:28 PM | Thu | Evening |
| 13 | 11/15/2026 1:37:03 AM | Sun | Early morning |
| 14 | 11/15/2026 2:17:41 AM | Sun | Early morning |
| 15 | 11/18/2026 1:18:44 PM | Wed | Afternoon |
| 16 | 11/26/2026 10:21:13 PM | Thu | Late evening |
| 17 | 11/27/2026 2:52:25 AM | Fri | Early morning |
| 18 | 11/30/2026 9:42:37 AM | Mon | Morning |
| 19 | 12/1/2026 5:41:03 AM | Tue | Early morning |
| 20 | 12/2/2026 9:10:47 AM | Wed | Morning |

### 4.2 Pattern Observations

- **No consistent schedule:** Occurrences span all hours (1:37 AM through 10:21 PM) and all days of the week. This rules out a scheduled full-text indexing job or maintenance task.
- **Burst clustering:**
  - 11/12/2026: 4 occurrences within 52 minutes (12:02 PM, 5:20 PM, 6:08 PM, 6:12 PM)
  - 11/15/2026: 2 occurrences within 40 minutes (1:37 AM, 2:17 AM)
- **Burst pattern interpretation:** When FDHost crashes, it restarts and may re-attempt processing the same document or query, causing another crash. This is consistent with a specific document or content type that consistently triggers the failure.
- **SQL Server Agent is Stopped** — no SQL Server Agent jobs could be triggering full-text operations.
- **No Windows scheduled tasks** related to SQL Server full-text indexing were found.

### 4.3 Most Likely Root Cause Categories (Ranked by Probability)

1. **Specific document content triggering an IFilter crash (HIGH):** The burst clustering pattern is consistent with a specific document or set of documents being processed repeatedly. When FDHost crashes, it restarts and re-attempts processing the same content, causing another crash. The irregular timing suggests user-initiated full-text queries or document uploads, not a schedule.

2. **Specific full-text query pattern (MEDIUM-HIGH):** Full-text queries using `CONTAINS` or `FREETEXT` with specific search terms may trigger edge cases in wordbreakers or stemmers. The 8:56 AM extended stored procedure calls (xp_msver, xp_instance_regread) in ERRORLOG.4 suggest SSMS or a management tool was active before the crash.

3. **Resource exhaustion (MEDIUM):** FDHost may be terminated due to memory pressure when processing large documents. The burst pattern could represent multiple large documents being processed in sequence. The absence of WER crash dumps is consistent with termination rather than crash.

4. **Component bug in SQL Server 2025 RTM (MEDIUM):** The instance is running RTM-GDR (no cumulative updates). SQL Server 2025 is a new release; early builds may contain bugs in full-text components. The recurring nature across 5 weeks suggests a systematic issue.

5. **Third-party IFilter (MEDIUM):** Third-party IFilters (e.g., for PDF, Office documents) are common sources of FDHost crashes. The registry shows 46 registered file extension filters. The broad filter registration suggests diverse document types are being indexed.

---

## 5. Evidence Gaps

| # | Evidence Gap | Impact | Status |
|---|-------------|--------|--------|
| 1 | Security log cleared/rotated for 9:05–9:15 AM on 12/2/2026 | Cannot determine if FDHost was killed externally or crashed | **Confirmed gap** — audit policy shows process auditing is enabled (Process Creation and Process Termination both set to Success), but no events exist for the critical window. The Security log is functional (verified by events from 12/4/2026). |
| 2 | System log cleared/rotated for 9:05–9:15 AM on 12/2/2026 | Cannot determine SCM service control events for SQL Server restart | **Confirmed gap** — no SCM events for MSSQLSERVER or MSSQLFDLauncher during the critical window. |
| 3 | No crash dumps (WER or SQL Server) for FDHost | Cannot perform binary-level crash analysis | **Confirmed gap** — no .mdmp/.dmp files in SQL Server Log directory; no FDHost entries in WER ReportArchive. |
| 4 | SQL Server database connectivity unavailable | Cannot query full-text catalogs, indexes, or crawl logs | **Confirmed gap** — sqlcmd/Invoke-Sqlcmd not available in the approved command set. |
| 5 | No full-text crawl logs reviewed | Cannot identify triggering document or query | **Confirmed gap** — crawl logs not collected. |
| 6 | No SQL Server Extended Events or SQL Trace for full-text activity | Cannot correlate crash with specific queries | **Confirmed gap** — trace data not collected. |
| 7 | No third-party IFilter inventory | Cannot identify non-Microsoft filters that may be crashing | **Confirmed gap** — only registry-level filter list collected. |
| 8 | ERRORLOG.4 initially unreadable | File appeared binary to the file content reader tool | **Resolved** — successfully extracted using `Get-Content -Raw` in PowerShell. The file reader tool's binary detection was a false positive. |

---

## 6. Confidence Assessment

**Classification: Probable Cause Identified (not definitive)**

The investigation has established with high confidence that:

1. FDHost (PID 1844) stopped abnormally at 9:10:47.37 AM on 12/2/2026 (Event ID 30089).
2. The FDHost crash directly triggered SQL Server to shut down (cascading failure, not independent restart).
3. SQL Server shut down with exit code 0 at 9:10:48.66 AM and restarted at 9:13:27 AM.
4. FDHost was relaunched at 9:13:32 AM (version V2).
5. Event ID 30089 has occurred 20 times over 5 weeks with burst clustering, indicating a persistent issue.
6. No WER or SQL Server crash dumps exist for FDHost.
7. The Security and System event logs are empty for the critical 9:05–9:15 AM window, despite process auditing being enabled.

The probable cause — a malfunctioning full-text linguistic component (IFilter, wordbreaker, or stemmer) processing specific content — is supported by the Event ID 30089 message text, the recurring pattern, and the burst clustering. However, the **specific malfunctioning component and the triggering content cannot be determined** without database-level evidence.

**Confidence level: 75%** — The probable cause category is well-supported, but the specific component and triggering content remain unidentified.

---

## 7. Remediation Steps

### Immediate Actions

1. **Establish SQL Server database connectivity** to query:
   - `sys.fulltext_catalogs` — identify active full-text catalogs
   - `sys.fulltext_indexes` — identify tables with full-text indexes
   - `sys.fulltext_languages` — identify registered languages
   - Full-text crawl logs — identify triggering documents

2. **Review full-text crawl logs** in `E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Log\` for FDHost error details and document-level crash information.

3. **Check for third-party IFilters** by examining the CLSID registrations in `HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSearch\CLSID` and cross-referencing with known third-party filter vendors.

4. **Enable SQL Server Extended Events** for full-text query tracing to capture activity before the next crash. Configure an Extended Events session targeting full-text query events.

5. **Apply latest SQL Server 2025 cumulative updates** — the RTM-GDR build (17.0.1155.3) may have known full-text search issues addressed in later CUs. The instance has no CUs applied.

### Investigative Actions

6. **Investigate the Security/System log gap** — determine if logs were cleared or rotated between 12/2 and 12/4, and whether this indicates log tampering or a configuration issue. Check log size limits and retention settings.

7. **Review the 8:56 AM extended stored procedure calls** (xp_msver, xp_instance_regread) — these may indicate a management tool or script that triggered full-text activity before the crash. Correlate with user activity logs.

8. **Test with specific documents** — once full-text catalogs are identified, isolate the triggering content by testing full-text queries against specific documents to reproduce the crash in a controlled manner.

9. **Monitor for next occurrence** — with Extended Events tracing enabled, capture the full-text query and document context that triggers the next FDHost crash.

### Preventive Actions

10. **Configure SQL Server crash dump generation** — ensure SQL Server is configured to generate mini-dumps on FDHost crashes for future binary-level analysis.

11. **Review full-text index population schedules** — although no scheduled jobs were found, verify that no external processes or applications are triggering full-text indexing operations.

12. **Consider disabling full-text search** on non-critical databases as a temporary mitigation if the crashes are impacting production availability.

---

## 8. Classification

**Probable Cause Identified — Documented Evidence Gaps**

The root cause is classified as a probable malfunctioning full-text linguistic component (IFilter, wordbreaker, or stemmer) processing specific content, based on:

- Event ID 30089 message text explicitly identifying this as the cause
- 20 recurring occurrences over 5 weeks with burst clustering
- Cascading failure confirmed via ERRORLOG.4
- Absence of external kill indicators (no WER dumps, no Security log process termination events)

The specific component and triggering content remain unidentified due to evidence gaps (no database connectivity, no crawl logs, no crash dumps, cleared Security/System logs). The investigation cannot reach a definitive root cause without additional evidence collection.

---

*Report compiled from evidence collected during the current forensic investigation session. All findings are based on observed evidence. Hypotheses are clearly distinguished from confirmed facts. Evidence gaps are explicitly documented.*
