
- Stream Update CaseReportAuthor_AggregatorAgent: 

# FORENSIC CASE REPORT

## SQL Server Full-Text Population Failures - DESKTOP-NC01091

---

**Case Classification:** Insufficient Evidence
**Report Date:** November 8, 2026
**Investigating Platform:** Sentinel Core Forensics Investigation Platform
**Target System:** DESKTOP-NC01091
**Primary Subject:** SQL Server 2025 (MSSQLSERVER instance) - Full-Text Search Population Failures

---

## 1. Executive Summary

This report documents the forensic investigation of recurring SQL Server full-text population failures on the system DESKTOP-NC01091. The investigation identified repeated Event ID 30059 errors ("A fatal error occurred during a full-text
 population") and Event ID 30089 errors ("The fulltext filter daemon host (FDHost) process has stopped abnormally") across multiple days in November 2026. The failures consistently involve the KnowledgeBase database, specifically the Sec
tionCatalog full-text catalog and the doc_section table, with one additional failure on the RAG_FT catalog and rag_chunk table.

Despite the error message's diagnostic suggestion that a malfunctioning linguistic component may be responsible, the investigation **cannot confirm this as the root cause**. Critical evidence - specifically the SQL Server ERRORLOG (locke
d by the running process) and the full-text crawl logs (SQLFT*.LOG, binary/unreadable format) - was inaccessible. The investigation is classified as **Insufficient Evidence**.

---

## 2. Target System Identification

| Attribute | Value | Source |
|---|---|---|
| Machine Name | DESKTOP-NC01091 | System_Read_Info |
| OS Version | Microsoft Windows NT 10.0.19045.0 | System_Read_Info |
| OS Platform | Win32NT (64-bit) | System_Read_Info |
| OS Edition | Windows 10 Pro | Event Log (Event 17069) |
| Domain/Workgroup | WORKGROUP (non-domain, non-Entra joined) | Security Event Log (Account Domain: WORKGROUP) |
| Time Zone | Pacific Standard Time (UTC-08:00) | System_Read_TimeZone |
| Processor Count | 8 logical processors | System_Read_Info |
| System Manufacturer | ASUSTeK COMPUTER INC. | Event Log (Event 18496) |
| System Model | G751JM | Event Log (Event 18496) |
| RAM | 32,202 MB detected | Event Log (Event 49903) |
| Hypervisor | Yes (Hypervisor present) | Event Log (Event 17069) |
| Investigating User | TommyCat (local administrator, SID S-1-5-21-500978544-717392039-3524826769-1001) | Security Event Log |

---

## 3. SQL Server Instance Configuration

| Attribute | Value | Source |
|---|---|---|
| Instance Name | MSSQLSERVER (default instance) | Service_List, Registry |
| SQL Server Version | Microsoft SQL Server 2025 (RTM-GDR) (KB5128492) | Event Log (Event 17069) |
| Build Number | 17.0.1145.4 | Event Log (Event 17069), Registry (PatchLevel) |
| Base Version | 17.0.1000.7 | Registry (Version) |
| Edition | Enterprise Developer Edition (64-bit) | Event Log (Event 17069), Registry (Edition) |
| Service Account | NT Service\MSSQLSERVER | Event Log (Event 49904), Service_Read_Acl |
| Authentication Mode | WINDOWS-ONLY (LoginMode=1) | Event Log (Event 15268), Registry (LoginMode) |
| Default Login | guest | Registry (DefaultLogin) |
| Audit Level | 2 (Failed logins only) | Registry (AuditLevel) |
| Collation | SQL_Latin1_General_CP1_CI_AS | Registry (Collation) |
| Service Status | Running, Automatic start (delayed) | Service_List, Service_Read |
| Service Dependencies | KEYISO | Service_Read |
| Dependent Services | SQLSERVERAGENT, MSSQLLaunchpad | Service_Read |
| Binary Path | C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Binn\sqlservr.exe -sMSSQLSERVER | Service_Read_Acl |
| Data Root | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL | Registry (SQLDataRoot) |
| Binary Root | C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Binn | Registry (SQLBinRoot) |
| Backup Directory | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup | Registry (BackupDirectory) |
| Error Log Path | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Log\ERRORLOG | Registry (SQLArg1) |
| Master DB Path | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA\master.mdf | Registry (SQLArg0) |
| Master Log Path | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA\mastlog.ldf | Registry (SQLArg2) |
| Current Process ID | 1668 (started 11/7/2026 6:47:28 PM local) | Process_List, Registry (uptime_pid) |
| Previous Process ID | 3320 (terminated 11/7/2026 6:44:53 PM local) | Event Log (Event 17176) |
| SPN Registration | Failed (Windows return code 0xffffffff, state 63) | Event Log (Event 26067) |
| CLR Version | v4.0.30319 | Event Log (Event 6253) |
| NUMA Configuration | 1 node, 8 logical processors | Event Log (Event 17152) |
| TempDB Files | 8 data files | Event Log (Event 17117) |
| HADR/Always On | Disabled (HADR_Enabled=0) | Registry (HADR_Enabled) |
| Filestream | Disabled (EnableLevel=0) | Registry (EnableLevel) |
| Force Encryption | Disabled (ForceEncryption=0) | Registry (ForceEncryption) |
| Hide Instance | No (HideInstance=0) | Registry (HideInstance) |

---

## 4. Full-Text Search Configuration

| Attribute | Value | Source |
|---|---|---|
| Full-Text Feature Installed | Yes (SQL_FullText_Adv=3, SQL_FullText_CNI=3) | Registry (FeatureList) |
| FDHost Service (MSSQLFDLauncher) | Running, Manual start | Service_List, Service_Read |
| FDHost Service Account | NT Service\MSSQLFDLauncher (virtual service account) | Service_Read_Acl |
| FDHost Group SID | S-1-5-80-3263513310-3392720605-1798839546-683002060-3227631582 | Registry (FDHostGroup) |
| SQL Service Group SID | S-1-5-80-3880718306-3832830129-1677859214-2598158968-1052248003 | Registry (SQLGroup) |
| Word Breaker CLSID (enu) | {9FAED859-0B30-4434-AE65-412E14A16FB8} | Registry (WBreakerClass) |
| Word Breaker DLL | MsWb7.dll | Registry (CLSID default value) |
| Stemmer CLSID (enu) | {E1E5EF84-C4A6-4E50-8188-99AEF3DE2659} | Registry (StemmerClass) |
| Stemmer DLL | MsWb7.dll | Registry (CLSID default value) |
| Thesaurus File | tsenu.xml | Registry (TsaurusFile) |
| Locale | 1033 (English US) | Registry (Locale) |
| Full-Text Filters Registered | .ascx, .asm, .asp, .aspx, .bat, .c, .cmd, .cpp, .cxx, .def, .dic, .doc, .dot, .h, .hhc, .hpp, .htm, .html, .htw, .htx, .hxx, .ibq, .idl, .inc, .inf, .ini, .inx, .js, .log, .m3u, .mht, .obd, .obt, .odc, .p
l, .pot, .ppt, .rc, .reg, .rtf, .stm, .txt, .url, .vbs, .wtx, .xlb, .xlc, .xls, .xlt, .xml | Registry (Filters) |
| Full-Text Languages Available | 54 languages (ara, ben, bgr, cat, chs, cht, cze, dan, deu, eng, enu, esn, fra, grk, guj, heb, hin, hrv, ind, isl, ita, jpn, kan, kor, lth, lvi, mal, mar, msl, Neutral, nld, nor, pan, plk, ptb, ptg, rom,
rus, sky, slv, srb, srl, sve, tam, tel, tha, trk, ukr, urd, vit, zh-hk, zh-mo, zh-sg) | Registry (Language) |
| Full-Text Log Files | 11 SQLFT*.LOG files present (2 bytes to 3,408 bytes) | File_System_List_Directory |
| Full-Text Data Directory | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\FTData | File_System_List_Directory |
| Filter Data Directory | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\FTData\FilterData (empty) | File_System_List_Directory |

---

## 5. Observed Evidence - Event Log Facts

### 5.1 Event ID 30059 - "A fatal error occurred during a full-text population"

**Source:** Application Event Log, Provider: MSSQLSERVER
**Level:** Error

| # | Timestamp (Local) | Database | Catalog | Table | Population Type |
|---|---|---|---|---|---|
| 1 | 11/4/2026 8:49:15 PM | KnowledgeBase | RAG_FT | rag_chunk | MANUAL |
| 2 | 11/4/2026 8:49:17 PM | KnowledgeBase | SectionCatalog | doc_section | MANUAL |
| 3 | 11/5/2026 2:59:42 AM | KnowledgeBase | SectionCatalog | doc_section | MANUAL |
| 4 | 11/7/2026 6:47:40 PM | KnowledgeBase | SectionCatalog | doc_section | MANUAL |

**Full Event Message (all occurrences):**
> "A fatal error occurred during a full-text population and caused the population to be cancelled. Population type is: MANUAL; database name is KnowledgeBase (id: 6); catalog name is [SectionCatalog/RAG_FT] (id: [7/6]); table name [doc_s
ection/rag_chunk] (id: [2037582297/1070626857]). Fix the errors that are logged in the full-text crawl log. Then, resume the population. The basic Transact-SQL syntax for this is: ALTER FULLTEXT INDEX ON table_name RESUME POPULATION."

**Key Observations:**
- All failures involve the **KnowledgeBase** database (database ID 6).
- Three of four failures involve the **SectionCatalog** catalog and **doc_section** table.
- One failure involves the **RAG_FT** catalog and **rag_chunk** table.
- All populations are **MANUAL** type.
- The error message explicitly references the **full-text crawl log** as containing the errors that need to be fixed.
- The error message suggests (conditionally) that "an incorrectly configured or malfunctioning linguistic component, such as a wordbreaker, stemmer or filter" may be a cause.

### 5.2 Event ID 30089 - "The fulltext filter daemon host (FDHost) process has stopped abnormally"

**Source:** Application Event Log, Provider: MSSQLSERVER
**Level:** Error

| # | Timestamp (Local) | Notes |
|---|---|---|
| 1 | 11/5/2026 2:56:55 AM | Immediately followed by SQL Server termination (system shutdown) |
| 2 | 11/7/2026 6:44:53 PM | Immediately followed by SQL Server termination (system shutdown) |

**Full Event Message (all occurrences):**
> "The fulltext filter daemon host (FDHost) process has stopped abnormally. This can occur if an incorrectly configured or malfunctioning linguistic component, such as a wordbreaker, stemmer or filter has caused an irrecoverable error du
ring full-text indexing or query processing. The process will be restarted automatically."

**Key Observations:**
- Both FDHost abnormal stops occurred **immediately before** SQL Server termination due to system shutdown.
- The FDHost process is stated to be restarted automatically.
- The error message uses conditional language ("can occur if") and lists only one of several possible causes.

### 5.3 Event ID 17890 - "A significant part of SQL Server process memory has been paged out"

**Source:** Application Event Log, Provider: MSSQLSERVER
**Level:** Information

Repeated occurrences on 11/5/2026 and 11/6/2026, with durations ranging from 0 to 115,260 seconds and memory utilization dropping to 27-50%.

| Timestamp (Local) | Duration (seconds) | Working Set (KB) | Committed (KB) | Memory Utilization |
|---|---|---|---|---|
| 11/5/2026 4:59:18 AM | 0 | 134,484 | 492,640 | 27% |
| 11/5/2026 5:04:46 AM | 328 | 134,240 | 476,584 | 28% |
| 11/5/2026 5:10:15 AM | 656 | 134,960 | 476,936 | 28% |
| 11/5/2026 5:14:37 AM | 919 | 135,168 | 477,280 | 28% |
| 11/5/2026 5:20:06 AM | 1,247 | 134,876 | 476,784 | 28% |
| 11/5/2026 5:24:28 AM | 1,510 | 134,724 | 476,672 | 28% |
| 11/5/2026 5:29:57 AM | 1,838 | 135,204 | 476,832 | 28% |
| 11/5/2026 5:59:30 AM | 3,612 | 135,612 | 476,960 | 28% |
| 11/5/2026 6:59:42 AM | 7,224 | 136,356 | 477,488 | 28% |
| 11/5/2026 9:50:33 AM | 17,477 | 135,852 | 477,944 | 28% |
| 11/5/2026 12:59:53 PM | 28,837 | 134,116 | 477,856 | 28% |
| 11/5/2026 8:59:20 PM | 57,604 | 131,000 | 478,120 | 27% |
| 11/6/2026 2:20:00 AM | 0 | 266,632 | 542,912 | 49% |
| 11/6/2026 2:25:28 AM | 328 | 253,900 | 529,832 | 47% |
| 11/6/2026 2:30:57 AM | 656 | 252,672 | 528,896 | 47% |
| 11/6/2026 2:33:09 AM | 0 | 259,232 | 529,040 | 49% |
| 11/6/2026 2:34:16 AM | 0 | 270,448 | 540,496 | 50% |
| 11/6/2026 2:35:22 AM | 0 | 281,084 | 551,408 | 50% |
| 11/6/2026 2:40:51 AM | 328 | 258,984 | 530,064 | 48% |
| 11/6/2026 2:46:19 AM | 656 | 255,036 | 527,808 | 48% |
| 11/6/2026 2:50:42 AM | 919 | 254,536 | 527,320 | 48% |
| 11/6/2026 2:56:10 AM | 1,247 | 247,028 | 527,144 | 46% |
| 11/6/2026 3:00:32 AM | 1,509 | 222,612 | 528,552 | 42% |
| 11/6/2026 3:06:00 AM | 1,838 | 178,284 | 486,736 | 36% |
| 11/6/2026 3:35:34 AM | 3,611 | 169,080 | 485,728 | 34% |
| 11/6/2026 4:35:45 AM | 7,222 | 140,544 | 485,488 | 28% |
| 11/6/2026 6:36:11 AM | 14,448 | 140,676 | 485,784 | 28% |
| 11/6/2026 10:35:52 AM | 28,830 | 140,060 | 485,416 | 28% |
| 11/6/2026 6:35:21 PM | 57,600 | 139,592 | 485,696 | 28% |
| 11/7/2026 10:36:22 AM | 115,260 | 146,620 | 485,208 | 30% |

### 5.4 Event ID 17147 - "SQL Server is terminating because of a system shutdown"

| Timestamp (Local) | Notes |
|---|---|
| 11/5/2026 2:56:55 AM | Immediately following FDHost abnormal stop (Event 30089) |
| 11/7/2026 6:44:53 PM | Immediately following FDHost abnormal stop (Event 30089) |

### 5.5 Event ID 1074 - User-Initiated Restart

| Timestamp (Local) | Details |
|---|---|
| 11/7/2026 6:44:42 PM | "The process Explorer.EXE has initiated the restart of computer DESKTOP-NC01091 on behalf of user DESKTOP-NC01091\TommyCat for the following reason: Other (Unplanned) Reason Code: 0x5000000 Shutdown Type: restart
 Comment:" |

### 5.6 Event ID 17177 - SQL Server Process ID Tracking

| Timestamp (Local) | Process ID | Notes |
|---|---|---|
| 11/5/2026 12:00:19 AM | 11228 | Instance running since 11/4/2026 8:49:05 PM |
| 11/6/2026 12:00:53 AM | 3320 | Instance running since 11/5/2026 2:59:29 AM |
| 11/7/2026 12:00:09 AM | 3320 | Instance running since 11/5/2026 2:59:29 AM |
| 11/8/2026 12:00:02 AM | 1668 | Instance running since 11/7/2026 6:47:30 PM |

### 5.7 Event ID 17176 - Previous Process ID Reference

| Timestamp (Local) | Previous PID | Current PID | Notes |
|---|---|---|---|
| 11/5/2026 2:59:28 AM | 11228 | 3320 | SQL Server restarted |
| 11/7/2026 6:47:30 PM | 3320 | 1668 | SQL Server restarted |

---

## 6. Timeline of Key Events

### 6.1 November 4, 2026

| Time (Local) | Event |
|---|---|
| 8:49:05 PM | SQL Server instance started (PID 11228) |
| 8:49:13 PM | Databases starting (master, msdb, SentinelCore, KnowledgeBase, tempdb) |
| 8:49:15 PM | **Event 30059: Fatal error during full-text population** (KnowledgeBase, RAG_FT, rag_chunk) |
| 8:49:17 PM | **Event 30059: Fatal error during full-text population** (KnowledgeBase, SectionCatalog, doc_section) |
| 8:49:11 PM | Recovery complete |
| 9:06:41 PM | Extended stored procedures loaded (xp_msver, xp_instance_regread) |

### 6.2 November 5, 2026

| Time (Local) | Event |
|---|---|
| 2:56:55 AM | **Event 30089: FDHost process stopped abnormally** |
| 2:56:55 AM | **Event 17147: SQL Server terminating (system shutdown)** |
| 2:59:27 AM | SQL Server starting (PID 3320, previous PID 11228) |
| 2:59:29 AM | SQL Server ready for client connections |
| 2:59:33 AM | Databases starting (master, msdb, SentinelCore, KnowledgeBase, tempdb) |
| 2:59:36 AM | Parallel redo started for KnowledgeBase |
| 2:59:37 AM | Service Broker manager started |
| 2:59:39 AM | Recovery complete |
| 2:59:42 AM | **Event 30059: Fatal error during full-text population** (KnowledgeBase, SectionCatalog, doc_section) |
| 4:59:18 AM - 8:59:20 PM | Repeated Event 17890 (memory paging) throughout the day |

### 6.3 November 6, 2026

| Time (Local) | Event |
|---|---|
| 2:17:35 AM - 2:20:00 AM | Extended stored procedures loaded; memory paging events begin |
| 2:20:00 AM - 6:35:21 PM | Repeated Event 17890 (memory paging) throughout the day |

### 6.4 November 7, 2026

| Time (Local) | Event |
|---|---|
| 10:36:22 AM | Event 17890 (memory paging, 115,260 seconds duration) |
| 6:44:42 PM | **Event 1074: User-initiated restart** (TommyCat via Explorer.EXE) |
| 6:44:53 PM | **Event 30089: FDHost process stopped abnormally** |
| 6:44:53 PM | **Event 17147: SQL Server terminating (system shutdown)** |
| 6:44:53 PM | DHCP, WLAN, and other services stopping |
| 6:44:58 PM | Kernel power manager initiated shutdown |
| 6:45:05 PM | OS shutting down |
| 6:45:12 PM | OS booting |
| 6:45:25 PM | Event log service started; system uptime 13 seconds |
| 6:47:29 PM | SQL Server starting (PID 1668, previous PID 3320) |
| 6:47:30 PM | "This instance of SQL Server last reported using a process ID of 3320" |
| 6:47:31 PM | SQL Server ready for client connections |
| 6:47:32 PM | Databases starting (master, model, msdb, SentinelCore, KnowledgeBase, tempdb) |
| 6:47:34 PM | Parallel redo started for KnowledgeBase |
| 6:47:35 PM | Service Broker manager started |
| 6:47:37 PM | Recovery complete |
| 6:47:40 PM | **Event 30059: Fatal error during full-text population** (KnowledgeBase, SectionCatalog, doc_section) |
| 6:56:10 PM | Windows Update: Defender Security Intelligence Update KB2267602 installed |
| 6:59:29 PM | Various scheduled tasks and services running |

### 6.5 November 8, 2026

| Time (Local) | Event |
|---|---|
| 12:00:02 AM | Event 17177: SQL Server using PID 1668 since 11/7/2026 6:47:30 PM |

---

## 6. Recurring Failure Pattern Analysis

### 6.1 Pattern Summary

| Pattern Element | Observation |
|---|---|
| **Database** | KnowledgeBase (all 4 failures) |
| **Catalog** | SectionCatalog (3 failures), RAG_FT (1 failure) |
| **Table** | doc_section (3 failures), rag_chunk (1 failure) |
| **Population Type** | MANUAL (all 4 failures) |
| **Time Span** | 4 days (11/4 through 11/7) |
| **Frequency** | 4 failures across 4 days |
| **Consistency** | Same database, same catalog (SectionCatalog), same table (doc_section) in 3 of 4 failures |

### 6.2 Temporal Clustering

- **11/4/2026 8:49 PM:** Two failures within 2 seconds of each other (RAG_FT/rag_chunk at 8:49:15 PM, SectionCatalog/doc_section at 8:49:17 PM) - both during initial database recovery after SQL Server startup.
- **11/5/2026 2:59 AM:** One failure during database recovery after SQL Server restart.
- **11/7/2026 6:47 PM:** One failure during database recovery after SQL Server restart.

Three of four failures occurred **during or immediately after database recovery** following a SQL Server restart. The fourth (11/4 8:49 PM) also occurred during initial startup recovery.

### 6.3 FDHost Abnormal Stop Pattern

- Both FDHost abnormal stops (Event 30089) occurred **during system shutdown sequences**, not during normal operation.
- Both were immediately followed by SQL Server termination due to system shutdown.
- The FDHost stops are **consequences of shutdown**, not causes of restart.

---

## 7. Database Files Present

| Database | MDF Size | LDF Size | Location |
|---|---|---|---|
| KnowledgeBase | 75,497,472 bytes | 75,497,472 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| SentinelCore | 75,497,472 bytes | 75,497,472 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| AIChatHistory | 75,497,472 bytes | 75,497,472 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| RemoteKB | 75,497,472 bytes | 75,497,472 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| master | 4,849,664 bytes | 2,097,152 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| model | 8,388,608 bytes | 8,388,608 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| msdb | 19,791,872 bytes | 15,400,960 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |
| tempdb | 8,388,608 bytes (x8) | 8,388,608 bytes | E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\DATA |

---

## 8. Evidence Gaps

### 8.1 Critical Gaps (Prevent Definitive Root Cause Determination)

| # | Gap | Description | Impact |
|---|---|---|---|
| 1 | **ERRORLOG inaccessible** | The SQL Server ERRORLOG file (E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Log\ERRORLOG) is locked by the running SQL Server process (PID 1668). I/O error on read attempt. File metadat
a shows last write 11/8/2026 8:00:02 AM UTC. | Cannot access detailed SQL Server error messages, stack traces, or full-text population diagnostics. |
| 2 | **ERRORLOG.1-6 binary/unreadable** | Historical error logs (ERRORLOG.1 through ERRORLOG.6) appear as binary files. Cannot be read as text with any available encoding (ASCII, UTF-8, UTF-16, UTF-16LE, Windows-1252). | Cannot review h
istorical error patterns or prior full-text failure details. |
| 3 | **Full-text crawl logs (SQLFT*.LOG) binary/unreadable** | 11 SQLFT*.LOG files exist in the log directory (ranging from 2 bytes to 3,408 bytes) but appear binary. Cannot be read as text with any available encoding. | Cannot access t
he detailed full-text crawl error information that Event 30059 explicitly references ("Fix the errors that are logged in the full-text crawl log"). |
| 4 | **No database query access** | Cannot connect to SQL Server to query full-text catalog status, population history, or document content. | Cannot determine which specific documents cause failures, catalog health, or population progr
ess. |
| 5 | **No FDHost process details** | Cannot inspect the FDHost process, its loaded DLLs, memory usage, or crash dumps. | Cannot identify which linguistic component (wordbreaker, stemmer, filter) is failing. |
| 6 | **No full-text catalog metadata** | Cannot query sys.fulltext_catalogs, sys.fulltext_indexes, or population status. | Cannot determine catalog health, last successful population, or error counts. |

### 8.2 Secondary Gaps

| # | Gap | Description | Impact |
|---|---|---|---|
| 7 | **PowerShell execution failure** | All PowerShell queries fail with "Object reference not set to an instance of an object." | Cannot use PowerShell-based diagnostics (Get-WinEvent, Get-Process, etc.) to supplement evidence. |
| 8 | **No network/remote access evidence** | System is workgroup-joined with no domain controller. | Cannot correlate with domain-level events or remote access. |
| 9 | **No performance counter history** | Only current counter values available, no historical data. | Cannot correlate performance degradation with failure timing. |
| 10 | **No FDHost crash dumps** | No minidump or crash dump files found in the log directory. | Cannot perform post-mortem analysis of FDHost termination. |
| 11 | **No DBCC CHECKDB results** | No database integrity check results available. | Cannot rule out database or full-text catalog corruption. |

---

## 9. Alternative Explanations

The following explanations remain **plausible and unexcluded** by current evidence. They are listed in no particular order of likelihood.

| # | Explanation | Supporting Evidence | Contradicting Evidence | Status |
|---|---|---|---|---|
| 1 | **Malfunctioning linguistic component** (wordbreaker, stemmer, or filter in MsWb7.dll) | Error message suggestion; failures on same tables | No crawl log or FDHost details to confirm; MsWb7.dll is a standard Microsoft component | U
nconfirmed |
| 2 | **Corrupt document content** in doc_section or rag_chunk tables causing filter crash | Failures consistently involve same tables | No access to document content or full-text catalog state | Unconfirmed |
| 3 | **Full-text catalog corruption** in SectionCatalog or RAG_FT catalogs | Repeated failures on same catalog | No DBCC or catalog integrity check results | Unconfirmed |
| 4 | **SQL Server 2025 RTM-GDR full-text engine bug** | Very recent build (Oct 2026) with limited production history | No comparative data from other instances | Unconfirmed |
| 5 | **Memory pressure** causing FDHost process termination by the OS | Event 17890 shows repeated severe memory paging (27-50% utilization, up to 115,260 seconds duration) | No direct temporal correlation between memory paging and FDHo
st termination; system has 32 GB RAM | Unconfirmed |
| 6 | **Resource contention during startup/recovery** | Failures cluster around database recovery periods (3 of 4 during/after recovery) | Failures also occur during normal operation (11/4 8:49 PM) | Unconfirmed |
| 7 | **FDHost service account permission issue** | FDHost runs under virtual service account (S-1-5-80-...) | Service is running and functional between failures | Unconfirmed |
| 8 | **Transient I/O or storage issue** | Full-text catalog files on E: drive | No I/O error events in System log; volumes reported healthy | Unconfirmed |

---

## 10. Confidence Levels

### 10.1 Supported Conclusions

| Conclusion | Evidence Basis | Confidence |
|---|---|---|
| Full-text population failures are recurring on KnowledgeBase/SectionCatalog/doc_section | 4 occurrences of Event 30059 across 4 days | **High** |
| FDHost process has stopped abnormally | 2 occurrences of Event 30089 | **High** |
| SQL Server was restarted by user action (not crash) on 11/7 | Event 1074 shows user-initiated restart at 6:44:42 PM, 11 seconds before FDHost stop | **High** |
| FDHost stops occurred during shutdown sequences | Timeline correlation (both FDHost stops immediately precede system shutdown) | **High** |
| System experiences memory paging of SQL Server process | Event 17890 repeated occurrences (30+ events) | **High** |
| Full-text feature is installed and configured | Registry evidence (SQL_FullText_Adv=3, filters, languages, CLSIDs) | **High** |
| Word breaker and stemmer use MsWb7.dll | Registry CLSID mapping (both CLSIDs → MsWb7.dll) | **High** |
| SQL Server 2025 RTM-GDR is installed | Event Log (Event 17069), Registry (PatchLevel=17.0.1145.4) | **High** |
| System is workgroup-joined, non-domain | Security Event Log (Account Domain: WORKGROUP) | **High** |
| FDHost service is running and configured | Service_List, Service_Read | **High** |

### 10.2 Unsupported Conclusions

| Conclusion | Reason | Confidence |
|---|---|---|
| A linguistic component is the probable cause | Error message suggestion only; no crawl log or FDHost details to confirm | **Not Supported** |
| FDHost crash caused SQL Server restart | Timeline shows user-initiated restart preceded FDHost stop | **Not Supported** |
| Memory pressure caused full-text failures | No temporal correlation established | **Not Supported** |
| Database corruption is present | No DBCC or integrity check results | **Not Supported** |
| The failures are unresolved | No evidence of successful or failed retry attempts | **Not Supported** |
| A specific document is causing the failure | No access to document content or crawl log | **Not Supported** |

---

## 11. Classification

### Investigation Classification: **INSUFFICIENT EVIDENCE**

The investigation **cannot** be classified as supporting a probable cause involving a full-text linguistic component. While the error message (Event 30059) suggests this as one possible cause, the following critical evidence is missing:

1. **The full-text crawl log** - explicitly referenced by Event 30059 as containing the errors that need to be fixed. This log is inaccessible (binary format, cannot be read as text).
2. **The SQL Server ERRORLOG** - locked by the running process, preventing access to detailed diagnostic information.
3. **Full-text catalog state** - no access to query catalog health, population status, or error details.
4. **FDHost process details** - no access to identify which specific component (wordbreaker, stemmer, filter, or document) is causing the failure.

The repeated Event ID 30059 failures and Event ID 30089 FDHost abnormal-stop messages, combined with the SQL Server restart sequence, do **not** support a probable cause determination. All alternative explanations listed in Section 9 rem
ain plausible.

---

## 12. Recommended Next Steps

To resolve the evidence gaps and determine the root cause:

1. **Stop SQL Server service** and read the ERRORLOG file (currently locked by PID 1668) to access detailed error messages, stack traces, and full-text population diagnostics.
2. **Convert or parse the binary SQLFT*.LOG files** using SQL Server's full-text log reader tools or hex editors to extract crawl error details. The files are located at E:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Log
\SQLFT*.LOG.
3. **Query the KnowledgeBase database** for full-text catalog status (sys.fulltext_catalogs, sys.fulltext_indexes, sys.dm_fts_population_ranges, sys.dm_fts_index_population).
4. **Run DBCC CHECKDB** on the KnowledgeBase database to rule out corruption.
5. **Capture an FDHost process dump** during the next failure for post-mortem analysis.
6. **Review the specific documents** in the doc_section and rag_chunk tables that were being indexed during failures.
7. **Check Windows Event Log for FDHost crash details** (Application Error events, Windows Error Reporting) that may identify the faulting module.
8. **Review the SQL Server ERRORLOG.1 through ERRORLOG.6** files using appropriate binary parsing tools to extract historical error information.
9. **Monitor FDHost process** during the next full-text population attempt to capture real-time diagnostics.
10. **Consider testing with a different word breaker** or disabling specific linguistic components to isolate the failure.

---

## 13. Evidence Inventory

| Evidence Source | Status | Accessibility |
|---|---|---|
| Application Event Log (MSSQLSERVER) | Available | Read successfully |
| System Event Log | Available | Read successfully |
| Security Event Log | Available | Read successfully |
| SQL Server ERRORLOG (current) | Locked by process | **Inaccessible** |
| SQL Server ERRORLOG.1-6 (historical) | Binary format | **Unreadable** |
| Full-text crawl logs (SQLFT*.LOG) | Binary format | **Unreadable** |
| SQL Server Registry configuration | Available | Read successfully |
| Service configuration | Available | Read successfully |
| Process list | Available | Read successfully |
| File system metadata | Available | Read successfully |
| Database files | Available (metadata only) | Content not accessible |
| FDHost process details | Not available | **Inaccessible** |
| Full-text catalog metadata | Not available | **Inaccessible** (no DB connection) |
| Performance counter history | Not available | **Inaccessible** |
| FDHost crash dumps | Not found | **Not present** |

---

## 14. Conclusion

The investigation of SQL Server full-text population failures on DESKTOP-NC01091 has established a **recurring failure pattern** involving the KnowledgeBase database, specifically the SectionCatalog full-text catalog and doc_section tabl
e, with 4 failures across 4 days (November 4-7, 2026). Two FDHost abnormal-stop events were also identified, both occurring during system shutdown sequences.

However, the investigation **cannot determine the root cause** due to critical evidence gaps:
- The SQL Server ERRORLOG is locked by the running process.
- The full-text crawl logs (SQLFT*.LOG) are in binary format and cannot be read as text.
- No database query access is available to inspect full-text catalog state.
- No FDHost process details or crash dumps are available.

The error message's suggestion that a malfunctioning linguistic component may be responsible remains **unconfirmed**. All alternative explanations - including corrupt document content, catalog corruption, SQL Server 2025 engine bugs, mem
ory pressure, resource contention, permission issues, and storage problems - remain **plausible and unexcluded**.

**Final Classification: INSUFFICIENT EVIDENCE**

---

*Report generated by Sentinel Core Forensics Investigation Platform*
*All findings based on collected evidence; no hypotheses presented as facts*
*Evidence gaps explicitly identified per forensic integrity requirements*








































































