# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-11-30

### Added
- **Consumer Velvet UX (`#4`, `#5`)**: Fluent 2 Hero Health Card, segmented filter pills (`Updates`, `All`, `Protected`), real app icon resolution with monogram fallback, duplicate install detection, `RemoveOlderVersionsUseCase`, and `en-US`/`pt-BR` localization.
- **Hardened Named Pipe IPC (`#2`)**: Least-privilege `PipeSecurity` ACLs scoped to current user SID/Admins/SYSTEM, 256-bit handshake token, command allowlist, strict `PackageId` & version validation, and tokenized `ArgumentList` execution in `WingetManager.Elevated`.
- **Diagnostic Drawer (`#3`)**: Collapsible error diagnostics across both `AppsPage` rows and the Activity Queue tray, plain-language failure mapping, user-profile/token log sanitization, and one-click `Copy Log` diagnostic report.
- **Winget Execution Resilience (`#1`)**: Non-interactive agreement flags, timeout/process-tree cancellation, and typed exit-code parsing.
- **Release Packaging & Docs**: Unpackaged self-contained `win-x64` portable distribution bundling `WingetManager.Elevated.exe`, bilingual documentation (`README.md`, `README.pt-BR.md`), `ARCHITECTURE.md`, `CONTRIBUTING.md`, `SECURITY.md`, and MIT `LICENSE`.

### Changed
- Removed redundant `WingetManager.sln` and standardized on root `WingetManager.slnx` with `Directory.Build.props` and `.editorconfig`.
