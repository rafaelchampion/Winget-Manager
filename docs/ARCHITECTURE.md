# Winget-Manager Architecture

Winget-Manager follows **Clean Architecture** + **MVVM** on `.NET 10` and `WinUI 3`, isolating domain rules and application use cases from Windows Presentation and `winget` process interop.

## High-Level Component Diagram

```mermaid
flowchart TB
    UI["WingetManager.UI (WinUI 3 + MVVM + Mica)"] --> App["WingetManager.Application (UseCases, Cache, Display)"]
    App --> Domain["WingetManager.Domain (Entities & Interfaces)"]
    Infra["WingetManager.Infrastructure (CLI/COM, JSON Persistence, Logging)"] --> App
    Infra --> Domain
    Infra -- "Hardened Named Pipe IPC + 256-bit Token" --> Elevated["WingetManager.Elevated (On-Demand UAC Helper)"]
    Elevated -- "ArgumentList + Allowlisted Verbs" --> Winget["winget.exe"]
    Infra --> Winget
```

## Layer Responsibilities

| Project | Layer | Responsibility |
| --- | --- | --- |
| `WingetManager.Domain` | Domain | Core entities (`Package`, `PackageUpgradeResult`, `UpgradeProgress`, `AppSettings`) and repository/elevation abstractions. |
| `WingetManager.Application` | Application | Use cases (`ScanForUpgradesUseCase`, `UpgradePackagesUseCase`, `RemoveOlderVersionsUseCase`, pins/exclusions), `PackageCacheService`, deduplication, version comparison, and plain-language diagnostic formatting. |
| `WingetManager.Infrastructure` | Infrastructure | `HybridPackageRepository` (COM + CLI fallback with timeout & exit-code parsing), `ElevatedIpcProtocol`, `ProcessElevationService`, JSON settings/cache stores, Serilog logging. |
| `WingetManager.Elevated` | Privilege Boundary | Isolated UAC-elevated helper hosting a user-scoped ACL Named Pipe server (`CreateUserScopedPipeSecurity`), verifying cryptographic handshake tokens and validating commands/IDs before invoking `winget` via `ArgumentList`. |
| `WingetManager.UI` | Presentation | WinUI 3 Fluent 2 interface (`AppsPage`, `SearchPage`, `SettingsPage`, `MainWindow` Activity Queue tray, Diagnostic Drawer, `en-US`/`pt-BR` localization, and icon resolution). |
