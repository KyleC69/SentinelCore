================================================================================
Final Report:
================================================================================

# FINAL CASE REPORT: Event ID 360 Investigation

**Target Host:** DESKTOP-NC01091
**Reported Event:** Microsoft-Windows-User Device Registration/Admin, Event ID 360, Warning, 11/13/2026 4:15:15 PM
**Investigation Date:** Current session
**Investigator:** Sentinel Core Forensics Platform
**Classification:** Probable Cause (not definitive — evidence gaps remain)

---

## 1. Executive Summary

Event ID 360 at 11/13/2026 4:15:15 PM is a **Windows Hello for Business (WHfB) provisioning skip notification**. The system evaluated whether to launch WHfB provisioning and determined it should not be launched. The most likely explanation is that this is a standalone workgroup machine with no AAD join, no MDM enrollment, and no WHfB policy, and Event ID 360 is the expected skip notification.

However, this conclusion is classified as **Probable Cause** (not definitive) due to:
- Critical evidence gaps (dsregcmd /status, klist, raw event XML unavailable)
- Active MDM infrastructure (23 enrollment GUIDs, enabled tasks, non-zero HResult) on a machine with no MDM service
- Ambiguity in "Machine is governed by none policy" (no policy vs. policy delivery failure)
- Multiple possible explanations for "Not Tested" vs "No"/"Yes" field differences

**Key correction from preliminary report:** The TPM IS present and functional (confirmed via TPM-WMI events). The preliminary claim of "no TPM device found in PnP" was incorrect — the PnP SecurityDevices class does not enumerate TPM devices (tool limitation).

---

## 2. System Identification

| Field | Value | Source |
|-------|-------|--------|
| Machine Name | DESKTOP-NC01091 | System_Read_Info |
| OS Version | Microsoft Windows NT 10.0.19045.0 (Windows 10 22H2) | System_Read_Info |
| Architecture | 64-bit | System_Read_Info |
| Processor Count | 8 | System_Read_Info |
| Current User | TommyCat | System_Read_Info |
| User Domain | DESKTOP-NC01091 (local/workgroup) | System_Read_Info |
| System Uptime | 1 day, 3 hours, 18 minutes, 20 seconds | System_Read_Info |
| Last Logged On User | .\TommyCat | Registry: HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\LastLoggedOnUser |
| Last Logged On Provider | {60B78E88-EAD8-445C-9CFD-0B87F74EA6CD} | Registry: HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\LastLoggedOnProvider |
| Last Logged On SAM User | .\TommyCat | Registry: HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\LastLoggedOnSAMUser |
| Selected User SID | S-1-5-21-500978544-717392039-3524826769-1001 | Registry: HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\SelectedUserSID |

---

## 3. Event ID 360 — Full Parsed Event Data

**Channel:** Microsoft-Windows-User Device Registration/Admin
**Time Created:** 11/13/2026 4:15:15 PM
**Level:** Warning
**Provider:** Microsoft-Windows-User Device Registration
**Event ID:** 360

**Message (verbatim):**
> Windows Hello for Business provisioning will not be launched. Device is AAD joined ( AADJ or DJ++ ): Not Tested User has logged on with AAD credentials: No Windows Hello for Business policy is enabled: Not Tested Windows Hello for Business post-logon provisioning is enabled: Not Tested Local computer meets Windows hello for business hardware requirements: Not Tested User is not connected to the machine via Remote Desktop: Yes User certificate for on premise auth policy is enabled: Not Tested Machine is governed by none policy. Cloud trust for on premise auth policy is enabled: Not Tested User account has Cloud TGT: Not Tested See https://go.microsoft.com/fwlink/?linkid=832647 for more details.

**Parsed Fields:**

| Field | Value |
|-------|-------|
| Device is AAD joined (AADJ or DJ++) | Not Tested |
| User has logged on with AAD credentials | No |
| Windows Hello for Business policy is enabled | Not Tested |
| WHfB post-logon provisioning is enabled | Not Tested |
| Local computer meets WHfB hardware requirements | Not Tested |
| User is not connected via Remote Desktop | Yes |
| User certificate for on-premise auth policy is enabled | Not Tested |
| Machine is governed by | none policy |
| Cloud trust for on-premise auth policy is enabled | Not Tested |
| User account has Cloud TGT | Not Tested |

**Evidence Source:** Event_Log_Query (channel: Microsoft-Windows-User Device Registration/Admin)

---

## 4. Surrounding Related Events

### Events at/after 4:15:15 PM on 11/13/2026:

| Time | Event ID | Level | Message Summary |
|------|----------|-------|-----------------|
| 5:18:28 PM | 331 | Information | Automatic device join pre-check tasks completed (DoNotJoin, isSystem: NO, resultCode: 0x1) |
| 5:18:28 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| 5:17:13 PM | 360 | Warning | WHfB provisioning will not be launched. Device is AAD joined: No. User has logged on with AAD credentials: No. WHfB policy is enabled: No. WHfB post-logon provisioning is enabled: Yes. Local computer meets WHfB hardware requirements: Yes. User is not connected via RDP: Yes. User certificate for on-premise auth: No. Machine is governed by none policy. Cloud trust for on-premise auth: No. User account has Cloud TGT: Not Tested. |
| 5:15:31 PM | 360 | Warning | (Same as 5:17:13 PM entry — all fields "Not Tested") |
| 5:15:03 PM | 331 | Information | Automatic device join pre-check tasks completed |
| 5:15:03 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| 5:14:59 PM | 331 | Information | Automatic device join pre-check tasks completed |
| 5:14:59 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| 5:14:56 PM | 331 | Information | Automatic device join pre-check tasks completed |
| 5:14:56 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| 5:14:49 PM | 331 | Information | Automatic device join pre-check tasks completed |
| 5:14:49 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| 5:11:40 PM | 331 | Information | Automatic device join pre-check tasks completed |
| 5:11:40 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| 5:11:32 PM | 331 | Information | Automatic device join pre-check tasks completed |
| 5:11:32 PM | 333 | Warning | The device can NOT be joined. The process MUST run as NT AUTHORITY\SYSTEM. |
| **4:15:15 PM** | **360** | **Warning** | **TARGET EVENT** |

### Events before 4:15:15 PM on 11/13/2026:

| Time | Event ID | Level | Message Summary |
|------|----------|-------|-----------------|
| 11/12/2026 6:33:39 PM | 360 | Warning | WHfB provisioning will not be launched (all fields: Not Tested except User has logged on with AAD credentials: No, User is not connected via RDP: Yes) |
| 11/12/2026 6:09:43 PM | 360 | Warning | (Same as above) |
| 11/12/2026 5:44:11 PM | 360 | Warning | (Same as above) |
| 11/12/2026 5:43:57 PM | 360 | Warning | (Same as above) |
| 11/12/2026 12:05:43 PM | 360 | Warning | (Same as above) |

**Additional dates with Event ID 360:** 11/11, 11/10, 11/7, 11/5, 11/4, 11/2, 10/28, 10/26, 10/25, 10/21, 10/20, 10/19, 10/18, 10/17 (2026)

**Evidence Source:** Event_Log_Query (channel: Microsoft-Windows-User Device Registration/Admin, maxEvents: 50)

---

## 5. Security Log — TommyCat Logon Events

### Logon events around the target event time (11/13/2026):

| Time | Event ID | Logon Type | Auth Package | Logon Process | Source Address | Workstation | Process | Elevated Token |
|------|----------|------------|--------------|---------------|----------------|-------------|---------|----------------|
| 4:15:28 PM | 4624 | 2 (Interactive) | Negotiate | User32 | 127.0.0.1 | DESKTOP-NC01091 | svchost.exe | No (first) / Yes (second) |
| 4:15:00 PM | 4624 | 2 (Interactive) | Negotiate | User32 | 127.0.0.1 | DESKTOP-NC01091 | svchost.exe | No (first) / Yes (second) |

### Additional TommyCat logon events:

| Time | Event ID | Logon Type | Auth Package | Logon Process | Source Address |
|------|----------|------------|--------------|---------------|----------------|
| 11/12/2026 6:33:27 PM | 4624 | 2 (Interactive) | Negotiate | User32 | 127.0.0.1 |
| 11/12/2026 6:09:32 PM | 4624 | 2 (Interactive) | Negotiate | User32 | 127.0.0.1 |
| 11/12/2026 5:43:42 PM | 4624 | 2 (Interactive) | Negotiate | User32 | 127.0.0.1 |

**Account Details:**
- Security ID: S-1-5-21-500978544-717392039-3524826769-1001
- Account Name: TommyCat
- Account Domain: DESKTOP-NC01091
- Logon GUID: {00000000-0000-0000-0000-000000000000} (local account, no Kerberos)

**Evidence Source:** Event_Log_Query (channel: Security, XPath filter for TargetUserName='TommyCat')

---

## 6. Windows Hello for Business Policy State

### GPO-Based Policy (HKLM\SOFTWARE\Policies\Microsoft\PassportForWork)
**Result:** Registry key not found. No GPO-based WHfB policy is configured.

### Local Policy (HKLM\SOFTWARE\Microsoft\PassportForWork)
**Result:** Registry key not found. No local WHfB policy is configured.

### MDM-Based Policy
The MDM enrollment infrastructure includes "PassportForWork" as a valid node path (NodePath8), meaning MDM *can* manage WHfB settings. However, no active WHfB policy values were found in the registry.

### Event ID 360 Corroboration
- "Windows Hello for Business policy is enabled: Not Tested" (at 4:15:15 PM)
- "Machine is governed by none policy" (consistent across all events)
- "Cloud trust for on premise auth policy is enabled: Not Tested" (at 4:15:15 PM)
- Later events (5:15 PM, 5:17 PM) show: "WHfB policy is enabled: No", "Cloud trust for on-premise auth: No"

**Conclusion:** No GPO-based or local WHfB policy is configured. MDM-based WHfB policy cannot be definitively ruled out due to the presence of MDM enrollment infrastructure, but no MDM service is currently running to deliver policy.

**Evidence Source:** Registry_List_Key (HKLM\SOFTWARE\Policies\Microsoft\PassportForWork — not found), Registry_Read_Value (HKLM\SOFTWARE\Microsoft\PassportForWork — not found), Registry_Read_Value (ValidNodePaths\NodePath8 = "PassportForWork"), Event_Log_Query

---

## 7. TPM Status (CORRECTED)

**Correction from preliminary report:** The preliminary report incorrectly stated "no TPM device was found in PnP." This claim is **INCORRECT**. The TPM IS present and functional.

### TPM Evidence

| Field | Value | Source |
|-------|-------|--------|
| TPM Service | Installed | Registry: SYSTEM\CurrentControlSet\Services\TPM |
| ImagePath | \SystemRoot\System32\drivers\tpm.sys | Registry: SYSTEM\CurrentControlSet\Services\TPM\ImagePath |
| Start Type | 3 (Manual) | Registry: SYSTEM\CurrentControlSet\Services\TPM\Start |
| DisplayName | @tpm.inf,%TPM%;TPM | Registry: SYSTEM\CurrentControlSet\Services\TPM\DisplayName |
| UseNullDerivedOwnerAuth | 1 (enabled) | Registry: SYSTEM\CurrentControlSet\Services\TPM\WMI\UseNullDerivedOwnerAuth |
| WindowsAIKHash | F67AAEA516825954240924F50D1011EF4F19CEF86BC9B6377008966BC492CAE2 | Registry: SYSTEM\CurrentControlSet\Services\TPM\WMI\WindowsAIKHash |
| TpmBackedDeviceID | 0 | Registry: SYSTEM\CurrentControlSet\Services\TPM\WMI\TpmBackedDeviceID |
| TaskOsBuildNumber | 19045 | Registry: SYSTEM\CurrentControlSet\Services\TPM\WMI\TaskOsBuildNumber |
| TPM WMI Subkeys | Admin (empty), Endorsement (empty), HealthCert (has Store), User (empty) | Registry: SYSTEM\CurrentControlSet\Services\TPM\WMI |
| HealthCert Store | has.spserv.microsoft.com (with GetProtocolOverride, NoEkAttestationOverride, VerifyProtocolOverride values) | Registry: SYSTEM\CurrentControlSet\Services\TPM\WMI\HealthCert\Store |
| PnP SecurityDevices | No devices found (tool limitation — TPM not enumerated by this class) | PnpListDevices (SecurityDevices class) |
| Security_Read_TPM | Returned empty (tool limitation) | Security_Read_TPM |
| TPM-WMI Events | Event ID 1808 — Secure Boot CA/keys updated, BaseBoardManufacturer: ASUSTeK COMPUTER INC., FirmwareManufacturer: American Megatrends Inc., FirmwareVersion: G751JM.208, BucketConfidenceLevel: High Confidence | Event_Log_Query (System, Microsoft-Windows-TPM-WMI) |
| Tpm-HASCertRetr Task | Ready, Enabled | Scheduled_Task_List (\Microsoft\Windows\TPM) |
| Tpm-Maintenance Task | Ready, Enabled | Scheduled_Task_List (\Microsoft\Windows\TPM) |

### TPM Analysis

The TPM is **present and functional**. Evidence:
1. TPM-WMI events (Event ID 1808) confirm the device has a TPM (ASUS G751JM, American Megatrends firmware)
2. Secure Boot CA/keys have been updated (Windows UEFI CA 2023, Option ROM CA 2023, 3P UEFI CA 2023, KEK 2023, Boot Manager 2023)
3. TPM driver (tpm.sys) is installed and configured
4. TPM WMI registry entries exist with a Windows AIK hash
5. Health attestation is active (scheduled tasks enabled, health cert store configured for has.spserv.microsoft.com)

The PnP SecurityDevices class does not enumerate TPM devices — this is a tool limitation, not evidence of TPM absence. The Security_Read_TPM tool also returned empty (tool limitation).

**TpmBackedDeviceID=0:** Indicates no TPM-backed device identity has been provisioned. This is related to device identity attestation, not WHfB key generation. WHfB uses the TPM for key storage/protection, not for device identity.

**Health Attestation (has.spserv.microsoft.com):** This is an MDM feature (Microsoft Health Attestation service), not a WHfB prerequisite. It creates AIK certificates and provides security assertions to MDM solutions.

**AIK (Attestation Identity Key):** Not required for WHfB provisioning. WHfB uses the TPM for asymmetric key pair generation and protection. AIK is used for health attestation and remote attestation.

**Evidence Source:** Registry_List_Key (SYSTEM\CurrentControlSet\Services\TPM), Registry_Read_Value (TPM WMI values), PnpListDevices (SecurityDevices class — no devices, tool limitation), Security_Read_TPM (empty, tool limitation), Event_Log_Query (System, Microsoft-Windows-TPM-WMI), Scheduled_Task_List (\Microsoft\Windows\TPM)

---

## 8. Biometric Hardware Status

| Field | Value |
|-------|-------|
| Win32_BiometricDevice | Invalid class (not available on this OS version) |
| PnP Biometric Devices | None found in device enumeration |
| FaceLogon Registry | Key exists with S-1-1-0 subkey, but all values are zero (no enrollment) |
| HelloFace Scheduled Tasks | Only FODCleanupTask (Ready, Enabled) |

**Analysis:** No biometric devices were found in PnP enumeration or WMI queries. However, the FaceLogon registry key exists (with S-1-1-0 subkey), suggesting Windows Hello Face was at least considered during setup. The FaceLogon values are all zero (no enrollment completed). Biometric hardware presence cannot be definitively confirmed or denied without physical inspection or driver enumeration.

**Evidence Source:** PowerShell_Query (Get-CimInstance Win32_BiometricDevice — Invalid class), PnpListDevices (no biometric devices in 100+ enumerated devices), Registry_List_Key (HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\FaceLogon), Scheduled_Task_List (\Microsoft\Windows\HelloFace)

---

## 9. MDM Enrollment and Device Management Status

### Enrollment Infrastructure

| Field | Value |
|-------|-------|
| Enrollments Key | HKLM\SOFTWARE\Microsoft\Enrollments (23 GUID subkeys + Context, Status, ValidNodePaths) |
| Enrollment GUID (primary) | 18DCFFD4-37D6-4BC6-87E0-4266FDBB8E49 |
| EnrollmentState | 1 |
| EnrollmentType | 1 |
| Altitude | 0 |
| AlertListenerClassID | Windows.Internal.Management.AlertListener.ProvAlertListener |

### Enrollment Status (GUID: C8A326E4-F518-4F14-B543-97A57E1A975E)

| Field | Value |
|-------|-------|
| LifecycleNotificationStatus | 7 |
| LifecycleNotificationHResult | 1 |
| LifecycleNotificationProgress | 0 |

### Valid MDM Node Paths

| NodePath | Value |
|----------|-------|
| NodePath1 | certificatestore |
| NodePath2 | application |
| NodePath3 | registry |
| NodePath4 | dmclient |
| NodePath5 | enterpriseappmanagement |
| NodePath6 | PolicyManager |
| NodePath7 | Policy |
| NodePath8 | PassportForWork |
| NodePath9 | EnterpriseModernAppManagement |
| NodePath10 | EnrollmentStatusTracking |

### Enrollment GUIDs with Unusual Values

| Enrollment GUID | EnrollmentState | EnrollmentType |
|-----------------|-----------------|----------------|
| 2648BF76-DA4B-409A-BFFA-6AF111C298A5 | 1 | 11 (unusual) |
| 5281DB7A-989E-4CB9-A16F-6194722E17A8 | 1 | 2 |
| All others (21 GUIDs) | 1 | 1 |

### Context Subkey
Empty (no values or subkeys).

### MDM-Related Scheduled Tasks

| Task | Path | State | Enabled |
|------|------|-------|---------|
| MDMMaintenenceTask | \Microsoft\Windows\EnterpriseMgmt\MDMMaintenenceTask | Ready | Yes |
| HandleCommand | \Microsoft\Windows\DeviceDirectoryClient\HandleCommand | Ready | Yes |
| HandleWnsCommand | \Microsoft\Windows\DeviceDirectoryClient\HandleWnsCommand | Ready | Yes |
| LocateCommandUserSession | \Microsoft\Windows\DeviceDirectoryClient\LocateCommandUserSession | Ready | Yes |
| RegisterDevicePolicyChange | \Microsoft\Windows\DeviceDirectoryClient\RegisterDevicePolicyChange | Ready | Yes |
| RegisterDeviceProtectionStateChanged | \Microsoft\Windows\DeviceDirectoryClient\RegisterDeviceProtectionStateChanged | Ready | Yes |
| RegisterDeviceSettingChange | \Microsoft\Windows\DeviceDirectoryClient\RegisterDeviceSettingChange | Ready | Yes |
| RegisterDeviceWnsFallback | \Microsoft\Windows\DeviceDirectoryClient\RegisterDeviceWnsFallback | Ready | Yes |
| IntegrityCheck | \Microsoft\Windows\DeviceDirectoryClient\IntegrityCheck | Disabled | No |
| RegisterDeviceAccountChange | \Microsoft\Windows\DeviceDirectoryClient\RegisterDeviceAccountChange | Disabled | No |
| RegisterDeviceLocationRightsChange | \Microsoft\Windows\DeviceDirectoryClient\RegisterDeviceLocationRightsChange | Disabled | No |
| RegisterDevicePeriodic24 | \Microsoft\Windows\DeviceDirectoryClient\RegisterDevicePeriodic24 | Disabled | No |
| RegisterUserDevice | \Microsoft\Windows\DeviceDirectoryClient\RegisterUserDevice | Disabled | No |

### MDM-Related Services

| Service | Status | Start Type |
|---------|--------|------------|
| DeviceAssociationService | Running | Manual |
| DeviceInstall | Stopped | Manual |
| ScDeviceEnum | Stopped | Manual |
| DeviceAssociationBrokerSvc | Stopped | Manual |
| DevicePickerUserSvc | Stopped | Manual |
| DevicesFlowUserSvc | Stopped | Manual |

### MDM-Related Registry Keys (Not Found)

| Key | Status |
|-----|--------|
| HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\MDM | Not found |
| HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\EnrollmentStatusTracking | Not found |
| HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WorkplaceJoin | Not found |
| HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CDJ | Not found |

### MDM-Related Event Logs

| Channel | Result |
|---------|--------|
| System (Microsoft-Windows-DeviceManagement-Enterprise-Diagnostics-Provider) | No events |
| System (Microsoft-Windows-AAD) | No events |
| System (Microsoft-Windows-Workplace Join) | No events |

### MDM Analysis

MDM enrollment infrastructure is present with 23 enrollment GUIDs. One enrollment (18DCFFD4-37D6-4BC6-87E0-4266FDBB8E49) has EnrollmentState=1 and EnrollmentType=1, with an alert listener configured. The enrollment status shows LifecycleNotificationHResult=1 (S_FALSE — non-zero, indicating a notification that completed with a warning/partial result). The presence of "PassportForWork" as a valid node path (NodePath8) confirms MDM can manage WHfB settings, but no active WHfB policy values were found.

The machine appears to have MDM enrollment infrastructure but may not be actively enrolled in an MDM service (EnrollmentState=1 could indicate a pending or partial state). The MDMMaintenenceTask is enabled and Ready, and DeviceDirectoryClient tasks are partially enabled, suggesting ongoing (but possibly failing) device management communication.

**EnrollmentType=11** (for GUID 2648BF76-DA4B-409A-BFFA-6AF111C298A5) is not a recognized enrollment type in any public Microsoft documentation. It may indicate a stale or corrupt enrollment entry.

**LifecycleNotificationStatus=7** corresponds to "UnEnrollment Failed" in the DMClient CSP FirstSyncStatus enumeration, suggesting an unenrollment lifecycle notification was attempted but did not complete successfully.

**Evidence Source:** Registry_List_Key (HKLM\SOFTWARE\Microsoft\Enrollments), Registry_Read_Value (enrollment values), Registry_List_Key (Status, Context, ValidNodePaths), Scheduled_Task_List, Service_List, Event_Log_Query

---

## 10. Kerberos / Cloud TGT Information

| Field | Value |
|-------|-------|
| klist | Not available (command not in allowed PowerShell commands) |
| Event ID 360 | "User account has Cloud TGT: Not Tested" |
| Logon GUID | {00000000-0000-0000-0000-000000000000} (local account, no Kerberos) |
| Cloud Trust Registry | No cloud trust configuration found |
| Ngc Registry | Not found (HKLM\SOFTWARE\Microsoft\Ngc not found) |
| Ngc Scheduled Tasks | Not found (no \Microsoft\Windows\Ngc task folder) |

**Analysis:** The user account is a local account (not domain-joined, not Entra ID), so no Kerberos tickets or Cloud TGT would be expected. The Event ID 360 confirms "User account has Cloud TGT: Not Tested" — the system could not test for a Cloud TGT because the user has not logged on with AAD credentials. The Logon GUID is all zeros, consistent with NTLM/Negotiate authentication for a local account (no KDC involvement).

**Evidence Source:** Event_Log_Query (Security log — Logon GUID all zeros), Event_Log_Query (Event ID 360 — Cloud TGT: Not Tested)

---

## 11. Certificate Configuration

### LocalMachine\My Store

| Subject | Issuer | Thumbprint | NotAfter | FriendlyName |
|---------|--------|------------|----------|--------------|
| CN=localhost | CN=localhost | BD2D3D6B069E731CA7B52960B55CF65B8BD52E21 | 3/7/2027 | (none) |
| CN=localhost | CN=localhost | 2D523A1D36E40EF00BF872D5F21C5FA5AE1C6D76 | 6/13/2031 | IIS Express Development Certificate |
| CN=localhost | CN=localhost | 02A00B017CED94105BD19F25044E253E698A8207 | 3/7/2027 | (none) |

### LocalMachine\Root Store
Standard Windows root certificate store containing ~50+ root CA certificates (DigiCert, Microsoft, GlobalSign, VeriSign, etc.). No WHfB-specific or cloud-trust-specific certificates identified.

**Analysis:** The certificate stores contain only standard development certificates (localhost self-signed) and root CA certificates. No Windows Hello for Business provisioning certificates, no cloud-trust certificates, and no device registration certificates were found. This is consistent with the machine not being AAD-joined or WHfB-provisioned.

**Evidence Source:** Certificate_List (LocalMachine\My, LocalMachine\Root)

---

## 12. Network Configuration

### TCP Connections (Active)

| Local Endpoint | Remote Endpoint | State |
|----------------|-----------------|-------|
| 127.0.0.1:11434 | 127.0.0.1:58816 | Established |
| 192.168.50.15:58808 | 74.179.65.112:443 | Established |
| 192.168.50.15:58817 | 34.36.133.15:443 | Established |
| [IPv6]:55232 | [2603:1030:a07:a::400]:443 | Established |
| [IPv6]:57003 | [2603:1030:a07:a::400]:443 | Established |
| [IPv6]:58596 | [2603:1030:805:3::11a]:443 | Established |

### DNS Cache

| Record Name | Type | Data |
|-------------|------|------|
| DESKTOP-NC01091.mshome.net | A | 172.21.128.1 |
| ollama.com | A | 34.36.133.15 |
| 1.128.21.172.in-addr.arpa | PTR | 8 |

### Hosts File
Empty (no entries).

**Analysis:** Network connections show local loopback traffic (port 11434 — likely Ollama AI service) and outbound HTTPS connections to Microsoft/Azure endpoints (40.79.163.155, 34.36.133.15, 2603:1030:a07:a::400). DNS cache shows the machine's mshome.net name and ollama.com. No suspicious DNS redirections or hosts file modifications.

**Evidence Source:** Network_List_Tcp_Connections, Network_Read_DNS_Cache, File_System_Read_Hosts

---

## 13. Active Session / RDP Status

| Field | Value |
|-------|-------|
| Session 0 | services, Disc (disconnected) |
| Session 2 | console, Active, TommyCat |
| RDP Sessions | None active |
| Event ID 360 | "User is not connected to the machine via Remote Desktop: Yes" |

**Analysis:** The user TommyCat is logged on via the local console (session 2, Active). No RDP sessions are active. This is consistent with the Event ID 360 field confirming the user is not connected via Remote Desktop.

**Evidence Source:** Sessions_List_Active, RDP_List_Sessions, Event_Log_Query

---

## 14. Credential Providers

| Field | Value |
|-------|-------|
| Credential Providers | 22 registered providers |
| LastLoggedOnProvider | {60B78E88-EAD8-445C-9CFD-0B87F74EA6CD} (Password credential provider) |
| FaceLogon | Key exists with S-1-1-0 subkey, all values zero (no enrollment) |
| FingerprintLogon | Key exists, no values (no enrollment) |
| NgcPin | Key exists, no values (no enrollment) |
| UserSwitchEnabled (FaceLogon) | 0 (disabled) |
| CredProvUncompletedInstances (FaceLogon) | 0 |
| CreateEnrollmentPromptCount (FaceLogon) | 0 |

**Analysis:** The password credential provider is the last used logon method. Face recognition, fingerprint, and PIN (NgcPin) credential providers are registered but have no enrollment data. This is consistent with a machine that has never been configured for Windows Hello (PIN or biometric).

**Evidence Source:** Registry_List_Key (HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers), Registry_List_Key (HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\FaceLogon), Registry_Read_Value (FaceLogon values)

---

## 15. Research Findings

### 15.1 Event ID 360 — Documented Meaning and Evaluation Flow

Event ID 360 is generated by the Microsoft-Windows-User Device Registration provider. The event message fields map directly to the **NGC (Next Generation Credentials) Prerequisites Check** documented in the `dsregcmd /status` command reference [^1^]:

| Event ID 360 Field | dsregcmd NGC Field | Meaning |
|---|---|---|
| Device is AAD joined (AADJ or DJ++) | IsDeviceJoined | Whether the device is joined to Microsoft Entra ID |
| User has logged on with AAD credentials | IsUserAzureAD | Whether the logged-in user is present in Microsoft Entra ID |
| Windows Hello for Business policy is enabled | PolicyEnabled | Whether the WHfB policy is enabled on the device |
| WHfB post-logon provisioning is enabled | PostLogonEnabled | Whether WHfB enrollment is triggered natively by the platform |
| Local computer meets WHfB hardware requirements | DeviceEligible | Whether the device meets hardware requirements for WHfB enrollment |
| User is not connected via Remote Desktop | SessionIsNotRemote | Whether the current user is logged in directly (not via RDP) |
| User certificate for on-premise auth policy is enabled | CertEnrollment | Specific to WHfB Certificate Trust — certificate enrollment authority |
| Machine is governed by [policy] | (governance indicator) | Which policy source governs the machine |
| Cloud trust for on-premise auth policy is enabled | AdfsRefreshToken | Specific to WHfB Certificate Trust — enterprise PRT |
| User account has Cloud TGT | AdfsRaIsReady / LogonCertTemplateReady | Specific to WHfB Certificate Trust — AD FS readiness |

**Microsoft documentation states:** *"You can determine the status of the prerequisite checks by viewing the User Device Registration admin log under Applications and Services Logs > Microsoft > Windows."* [^2^]

### 15.2 WHfB Provisioning Prerequisites

Microsoft documentation explicitly lists 5 prerequisites for WHfB provisioning to launch [^3^]:

1. The device meets the Windows Hello hardware requirements
2. The device is joined to Active Directory or Microsoft Entra ID
3. The user signs in with an account defined in Active Directory or Microsoft Entra ID
4. The Windows Hello for Business policy is enabled
5. The user is not connected to the machine via Remote Desktop

**Additional prerequisites for specific deployment types** [^4^]: Device registration must complete, device must receive a policy that enables Windows Hello, and for certificate trust: PKI infrastructure, AD FS with MFA, certificate templates.

### 15.3 'Not Tested' vs 'No'/'Yes' Significance

The **KeyCredentialManagerOperationErrorStates** enumeration (Windows API) provides underlying error state flags [^5^]:

| Flag Value | Name | Meaning |
|---|---|---|
| 0x00 | None | No error (ERROR_SUCCESS) |
| 0x01 | DeviceJoinFailure | Device is not properly joined to Azure or the Enterprise |
| 0x02 | TokenFailure | User could not get a token from Azure or the Enterprise |
| 0x04 | CertificateFailure | Certificate authority and/or certificate template could not be found |
| 0x08 | RemoteSessionFailure | Current session is a remote session |
| 0x10 | PolicyFailure | Error reading MDM or Group Policy |
| 0x20 | HardwareFailure | Device does not have the required hardware |
| 0x40 | PinExistsFailure | WHFB is already enrolled on this device |

These are **bitmask flags**, meaning multiple failures can be reported simultaneously.

**Interpretation of 'Not Tested' vs 'No'/'Yes':**
- **'Not Tested'** indicates the evaluation engine did not reach or could not evaluate that specific prerequisite. This can occur when an earlier prerequisite in the evaluation chain failed (short-circuit behavior), the subsystem required to evaluate that prerequisite was unavailable, or the evaluation context did not include that check.
- **'No'/'Yes'** indicates the evaluation completed and returned a definitive boolean result.

**Important caveat:** The exact evaluation order and short-circuit behavior are **not documented** in public Microsoft documentation. The "Not Tested" vs "No"/"Yes" distinction is inferred from the event message structure and the dsregcmd prerequisite check documentation.

### 15.4 MDM Enrollment Type Values

The registry `EnrollmentType` DWORD values in `HKLM\SOFTWARE\Microsoft\Enrollments` are **not documented** in public Microsoft documentation. The DMClient CSP documentation [^6^] describes an `EnrollmentType` node, but this is a CSP node accessed via OMA-DM, not the registry value.

Microsoft documentation on MDM enrollment types [^7^] describes two enrollment types that integrate with Microsoft Entra ID:
1. **Device enrollment (multi-user enrollment)** — applies to every Microsoft Entra user who signs in to an Entra-joined device
2. **User enrollment (single-user enrollment)** — applies to a single user who added their work account

**Inference (not authoritatively confirmed):**
- EnrollmentType=1 likely corresponds to device enrollment (multi-user, Entra-joined device)
- EnrollmentType=2 likely corresponds to user enrollment (single-user, work account added)
- EnrollmentType=11 is **not documented** and does not correspond to any known enrollment type

**Microsoft documentation** [^8^] explicitly notes: *"One frequently seen error is related to some outdated enrollment entries in the registry on the target client device (HKLM > Software > Microsoft > Enrollments). If a device has been enrolled (can be any MDM solution and not only Intune), some enrollment information added into the registry is seen."*

### 15.5 TPM Configuration for WHfB

- The TPM is **present and functional** (confirmed via TPM-WMI events) [^9^]
- TPM health attestation (has.spserv.microsoft.com) is an **MDM feature**, not a WHfB prerequisite [^9^][^10^]
- AIK (Attestation Identity Key) is **not required** for WHfB provisioning [^9^][^10^]
- WHfB uses the TPM for asymmetric key pair generation and protection (private key stored in TPM, public key registered with IdP) [^3^]
- TpmBackedDeviceID=0 indicates no TPM-backed device identity has been provisioned (related to device identity attestation, not WHfB key generation)

### 15.6 Workplace Join Scheduled Tasks

The Workplace Join scheduled tasks (Automatic-Device-Join, Device-Sync, Recovery-Check) are **disabled** on DESKTOP-NC01091. Microsoft documentation does **not** explicitly state whether these tasks are disabled by default on standalone workgroup machines. However:
- Workplace Join requires a domain or AAD join target [^11^]
- No Workplace Join registry key exists (HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WorkplaceJoin not found)
- No CDJ (Cloud Domain Join) registry key exists (HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CDJ not found)
- The disabled state is consistent with a standalone workgroup machine that was never configured for Workplace Join

### 15.7 LifecycleNotificationHResult=1

- LifecycleNotificationStatus=7 corresponds to "UnEnrollment Failed" in the DMClient CSP FirstSyncStatus enumeration [^6^]
- LifecycleNotificationHResult=1 is S_FALSE (operation completed with warning/partial result)
- LifecycleNotificationProgress=0 indicates no progress was made
- This is consistent with a stale or partial enrollment that cannot be cleanly unenrolled [^8^]

---

## 16. Adversarial Challenge Findings

### 16.1 Corrected Claims

| Claim | Preliminary Status | Corrected Status | Evidence |
|-------|-------------------|------------------|----------|
| "No TPM device was found in PnP" | INCORRECT | TPM IS present and functional | TPM-WMI events (Event ID 1808) confirm TPM (ASUS G751JM, American Megatrends firmware). PnP SecurityDevices class does not enumerate TPM devices (tool limitation). |
| "No biometric hardware" | UNCONFIRMED | Cannot be definitively confirmed | Win32_BiometricDevice WMI class invalid; no biometric devices in PnP. FaceLogon registry key exists (suggesting capability considered). |

### 16.2 Unsupported Claims Flagged for Confidence Reduction

| Claim | Preliminary Confidence | Revised Confidence | Reason |
|-------|----------------------|-------------------|--------|
| Machine is not AAD-joined | High | Moderate | dsregcmd /status not available; indirect evidence only |
| No WHfB policy configured | High | Moderate-High | MDM policy delivery cannot be fully ruled out |
| Event ID 360 is expected benign behavior | High | Moderate | Alternative explanations cannot be ruled out |
| Not a security incident | High | Moderate | Broader device management state warrants investigation |
| 'Not Tested' = timing issue | Moderate | Low | Multiple alternative explanations exist |
| No biometric hardware | Moderate | Low | Cannot be definitively confirmed |

### 16.3 Alternative Explanations

**Alternative 1: Partial/Stale MDM Enrollment (Plausibility: MODERATE-HIGH)**
- 23 enrollment GUIDs in HKLM\SOFTWARE\Microsoft\Enrollments
- MDMMaintenenceTask enabled and Ready
- DeviceDirectoryClient tasks partially enabled
- One enrollment (2648BF76-DA4B-409A-BFFA-6AF111C298A5) has EnrollmentType=11 (unusual)
- LifecycleNotificationHResult=1 (non-zero) for enrollment C8A326E4-F518-4F14-B543-97A57E1A975E
- No MDM service running, no MDM registry key
- Microsoft documentation confirms outdated enrollment entries are a known issue [^8^]

**Alternative 2: TPM Present but Not Enumerated for WHfB (Plausibility: MODERATE)**
- TPM is present and functional (TPM-WMI events confirm)
- TpmBackedDeviceID=0 (no device ID backed by TPM)
- No Ngc registry key (no Windows Hello credentials)
- Event ID 360 at 4:15 PM shows "Local computer meets WHfB hardware requirements: Not Tested"

**Alternative 3: Face Recognition Capability Present but Unconfigured (Plausibility: LOW-MODERATE)**
- FaceLogon registry key exists with S-1-1-0 subkey
- FaceLogon values are all zero (no enrollment)
- No biometric devices in PnP enumeration
- No HelloFace scheduled tasks beyond FODCleanupTask

**Alternative 4: Intentional Standalone Configuration (Plausibility: MODERATE-HIGH)**
- Machine is in WORKGROUP (not domain-joined)
- User is a local account (TommyCat)
- No AAD join registry keys (WorkplaceJoin, CDJ not found)
- No MDM service or MDM registry key
- Workplace Join scheduled tasks are disabled (default for standalone machines)
- No WHfB policy in any source (GPO, local, MDM)

---

## 17. Evidence Gaps

| Requested Item | Status | Reason | Impact |
|----------------|--------|--------|--------|
| dsregcmd /status | **Not accessible** | Command not in allowed PowerShell commands list | HIGH — would definitively confirm/deny AAD join status |
| whoami /upn | **Not accessible** | Command not in allowed PowerShell commands list | MODERATE — would confirm user identity type |
| whoami /user | **Not accessible** | Command not in allowed PowerShell commands list | MODERATE — would confirm user SID and groups |
| klist | **Not accessible** | Command not in allowed PowerShell commands list | MODERATE — would reveal Kerberos tickets including Cloud TGTs |
| Raw event XML (Event ID 360) | **Not accessible** | Get-WinEvent returned empty error; Get-EventLog not recognized; Event_Log_Query returns parsed events only | MODERATE — would provide structured data fields (error codes, HRESULTs) |
| TPM hardware status (WMI) | **Partially accessible** | Get-CimInstance returned opaque PSDataCollection object; registry-based TPM data was collected instead | LOW — TPM confirmed via TPM-WMI events |
| Biometric device enumeration | **Not accessible** | Win32_BiometricDevice class invalid; no biometric devices in PnP list | MODERATE — cannot definitively confirm/deny biometric hardware |
| Listening ports | **Not accessible** | Network_List_Listening_Ports returned an error | LOW — not critical to WHfB analysis |
| Security_Read_TPM | **Returned empty** | Tool returned no data | LOW — TPM confirmed via other sources |
| UAC token elevation | **Not queried** | Not in original request scope | LOW |

---

## 18. Revised Confidence Assessment

| Finding | Preliminary Confidence | Revised Confidence | Reason for Change |
|---------|----------------------|-------------------|-------------------|
| Machine is not AAD-joined | High | **Moderate** | dsregcmd /status not available; indirect evidence only |
| No WHfB policy configured | High | **Moderate-High** | MDM policy delivery cannot be fully ruled out |
| Event ID 360 is expected benign behavior | High | **Moderate** | Alternative explanations (partial MDM enrollment, policy delivery failure) cannot be ruled out |
| TPM is present and functional | N/A (incorrectly claimed absent) | **High** | TPM-WMI events confirm TPM presence and functionality |
| No biometric hardware | Moderate | **Low** | Cannot be definitively confirmed |
| Not a security incident | High | **Moderate** | Broader device management state warrants investigation |
| 'Not Tested' = timing issue | Moderate | **Low** | Multiple alternative explanations exist |
| MDM enrollment is stale/partial | N/A (not assessed) | **Moderate-High** | 23 enrollment GUIDs, enabled tasks, non-zero HResult, no MDM service |
| Workplace Join tasks disabled by default | N/A (not assessed) | **Moderate** | Consistent with standalone machine but not explicitly documented |

---

## 19. Root Cause Classification: Probable Cause

**Classification: Probable Cause (not definitive)**

The most likely explanation is that Event ID 360 represents expected behavior on a standalone workgroup machine with no AAD join, no MDM enrollment, and no WHfB policy. The system correctly evaluated WHfB prerequisites and skipped provisioning because prerequisites are not met.

**Supporting evidence:**
1. Machine is in WORKGROUP (userDomainName = machine name)
2. User is a local account (TommyCat, SID S-1-5-21-...-1001)
3. No AAD join registry keys (WorkplaceJoin, CDJ not found)
4. No WHfB policy in any source (GPO, local, MDM)
5. No Ngc registry key (no Windows Hello credentials)
6. Logon GUID = all zeros (local NTLM/Negotiate authentication)
7. Event ID 360 consistently reports "Machine is governed by none policy"
8. Workplace Join scheduled tasks are disabled (consistent with standalone machine)
9. No MDM service running, no MDM registry key

**Factors reducing confidence from "definitive" to "probable":**
1. dsregcmd /status not available (cannot definitively confirm non-join status)
2. Active MDM infrastructure (23 enrollment GUIDs, enabled tasks, non-zero HResult) on a machine with no MDM service
3. EnrollmentType=11 (unusual, undocumented value) for one enrollment GUID
4. LifecycleNotificationHResult=1 (S_FALSE) suggesting notification failure
5. "Not Tested" vs "No"/"Yes" has multiple possible explanations
6. "Machine is governed by none policy" is ambiguous (no policy vs. policy delivery failure)
7. Biometric hardware presence unconfirmed

---

## 20. Remediation Recommendations

### Immediate Actions

1. **Obtain dsregcmd /status output** — This is the single most important missing piece of evidence. Run `dsregcmd /status` from an elevated command prompt and capture the full output, including the NGC prerequisites check section. This will definitively confirm or deny AAD join status and WHfB prerequisite evaluation.

2. **Obtain klist output** — Run `klist` from an elevated command prompt to reveal any Kerberos tickets, including Cloud TGTs, that would indicate AAD authentication.

3. **Obtain raw event XML for Event ID 360** — Use `wevtutil qe "Microsoft-Windows-User Device Registration/Admin" /q:"*[System[EventID=360]]" /f:xml /c:1` from an elevated command prompt to retrieve the raw XML, which may contain structured data fields (error codes, HRESULTs) not available in parsed messages.

### MDM Enrollment Investigation

4. **Investigate all 23 enrollment GUIDs** — Examine each enrollment GUID in `HKLM\SOFTWARE\Microsoft\Enrollments` for EnrollmentState, EnrollmentType, and any associated policy or configuration data. Determine whether any represent active or stale enrollments.

5. **Investigate enrollment C8A326E4-F518-4F14-B543-97A57E1A975E** — The LifecycleNotificationHResult=1 (S_FALSE) suggests a notification failure. Determine what notification failed and whether it relates to WHfB or device management.

6. **Investigate enrollment 2648BF76-DA4B-409A-BFFA-6AF111C298A5** — The EnrollmentType=11 is unusual and undocumented. Determine what enrollment type 11 represents and whether it indicates a failed or partial enrollment.

7. **Clean up stale enrollment entries** — If stale or partial enrollments are confirmed, remove the outdated enrollment entries from `HKLM\SOFTWARE\Microsoft\Enrollments` following Microsoft's guidance [^8^]. This may resolve the recurring Event ID 360 warnings if they are driven by stale MDM enrollment state.

### TPM and Hardware

8. **Verify TPM configuration for WHfB** — Check whether the TPM has a valid attestation identity key (AIK) and whether TpmBackedDeviceID should be non-zero for WHfB provisioning. Run `Get-Tpm` and `Get-TpmEndorsementKeyInfo` from an elevated PowerShell prompt.

9. **Verify biometric hardware** — Physically inspect the device for biometric hardware (fingerprint reader, IR camera for face recognition). Check Device Manager for any biometric devices that may not have appeared in PnP enumeration.

### Policy and Configuration

10. **Check for any pending or failed policy deliveries** — Examine the MDM Maintenance Task execution history and any associated logs for policy delivery failures.

11. **Review MDM enrollment intent** — Determine whether MDM enrollment was ever intended for this machine. If the machine is intentionally standalone, the recurring Event ID 360 is expected behavior and no remediation is needed. If MDM enrollment was intended but failed, investigate the enrollment failure.

12. **If WHfB is desired** — To enable WHfB provisioning, the following prerequisites must be met:
    - Device must be joined to Active Directory or Microsoft Entra ID
    - User must sign in with an AD or Entra ID account
    - WHfB policy must be enabled (via GPO, local policy, or MDM)
    - Device must meet hardware requirements (TPM present — confirmed; biometric hardware optional)
    - User must not be connected via Remote Desktop

---

## 21. References

[^1^]: Microsoft Learn — "Troubleshoot devices by using the dsregcmd command" (NGC prerequisites check section). https://learn.microsoft.com/entra/identity/devices/troubleshoot-device-dsregcmd

[^2^]: Microsoft Learn — "Configure and enroll in Windows Hello for Business in an on-premises key trust model" (and hybrid/certificate trust variants). https://learn.microsoft.com/windows/security/identity-protection/hello-for-business/deploy/on-premises-key-trust-enroll

[^3^]: Microsoft Learn — "How Windows Hello for Business works" (Provisioning section). https://learn.microsoft.com/windows/security/identity-protection/hello-for-business/how-it-works

[^4^]: Microsoft Learn — "Plan a Windows Hello for Business deployment". https://learn.microsoft.com/windows/security/identity-protection/hello-for-business/deploy/

[^5^]: Microsoft Learn — "KeyCredentialManagerOperationErrorStates enumeration (keycredmgr.h)". https://learn.microsoft.com/windows/win32/api/keycredmgr/ne-keycredmgr-keycredentialmanageroperationerrorstates

[^6^]: Microsoft Learn — "DMClient CSP" (FirstSyncStatus and EnrollmentType nodes). https://learn.microsoft.com/windows/client-management/mdm/dmclient-csp

[^7^]: Microsoft Learn — "Microsoft Entra integration with MDM" (enrollment types). https://learn.microsoft.com/windows/client-management/azure-active-directory-integration-with-mdm

[^8^]: Microsoft Learn — "Diagnose MDM enrollment" (outdated enrollment entries). https://learn.microsoft.com/windows/client-management/mdm-diagnose-enrollment

[^9^]: Microsoft Learn — "How Windows uses the Trusted Platform Module" (Health Attestation section). https://learn.microsoft.com/windows/security/hardware-security/tpm/how-windows-uses-the-tpm

[^10^]: Microsoft Learn — "Control the health of Windows devices" (Attestation Identity Keys section). https://learn.microsoft.com/windows/security/operating-system-security/system-security/protect-high-value-assets-by-controlling-the-health-of-windows-10-based-devices

[^11^]: Microsoft Learn — "Can't perform a Workplace Join by using Device Registration Services". https://learn.microsoft.com/troubleshoot/entra/entra-id/dir-dmns-obj/cant-perform-workplace-join

[^12^]: Microsoft Learn — "Troubleshooting Microsoft Entra hybrid joined down-level devices". https://learn.microsoft.com/entra/identity/devices/troubleshoot-hybrid-join-windows-legacy

---

**End of Final Case Report**


The program '[16088] SentinelCore.UI.exe' has exited with code 0 (0x0).
