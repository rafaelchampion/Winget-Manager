# Security Policy

## Local Privacy
- **Winget-Manager** runs **100% locally** with zero telemetry, ads, or remote tracking.
- Diagnostic reports copied via the Diagnostic Drawer automatically redact `%USERPROFILE%` paths and bearer/token query strings.

## Elevation & IPC Security Model
- The main UI runs unprivileged by default and spawns `WingetManager.Elevated.exe` only when administrative elevation (UAC) is required.
- Communication uses a per-invocation Named Pipe secured by `PipeSecurity`:
  - Access restricted to the initiating user SID, `Administrators`, and `SYSTEM` (`NetworkSid` and `AnonymousSid` explicitly denied).
  - Constant-time verification of a 256-bit cryptographic handshake token.
  - Command allowlist (`upgrade`, `install`, `uninstall`), strict `PackageId` & version regex validation, bounded message size (`64 KB`), and tokenized `ProcessStartInfo.ArgumentList` execution (preventing shell/command injection).

## Reporting a Vulnerability
Please report security vulnerabilities privately via GitHub Security Advisories (`rafaelchampion/Winget-Manager`) before public disclosure.
