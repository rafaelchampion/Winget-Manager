# Winget-Manager

> **A calm, native Windows 11 software update and maintenance hub.**  
> Powered by C#, .NET 10, WinUI 3 (Fluent 2 + Mica), Clean Architecture, and hardened UAC elevation.

🇺🇸 English | [🇧🇷 Leia em Português](README.pt-BR.md)

[![CI](https://github.com/rafaelchampion/Winget-Manager/actions/workflows/ci.yml/badge.svg)](https://github.com/rafaelchampion/Winget-Manager/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/rafaelchampion/Winget-Manager?label=Release)](https://github.com/rafaelchampion/Winget-Manager/releases/latest)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![WinUI 3](https://img.shields.io/badge/UI-WinUI%203%20%2F%20Windows%20App%20SDK-0078D7)](https://learn.microsoft.com/windows/apps/winui/winui3/)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#quick-start)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

---

![Winget-Manager Screenshot](docs/screenshots/hero.png)

---

## Why Winget-Manager?

**Winget-Manager** turns `winget` into a reassuring, first-party-feeling Windows 11 maintenance hub — hiding cryptic package flags and terminal noise behind progressive disclosure.

- **Consumer Velvet Hero Card**: At-a-glance PC health summary with 1-click **"Update all"** when updates are ready.
- **Segmented Pills, Sorting & Multi-Selection**: Filter by `Updates`, `All`, or `Protected` (pinned/excluded), search instantly, and batch-update selected packages.
- **Duplicate Install Detection & Cleanup**: Detects multiple installed versions of the same app and lets you safely remove older copies.
- **Hardened UAC Elevation (`WingetManager.Elevated`)**: Runs unprivileged by default and communicates over a user-scoped ACL Named Pipe with 256-bit token authentication, strict `PackageId` validation, and tokenized `ArgumentList` execution.
- **Progressive Diagnostic Drawer**: Shows plain-language failure explanations by default, with a collapsible drawer for sanitized technical logs and 1-click **Copy Log** reporting.
- **Bilingual UI**: Built-in `en-US` and `pt-BR` localization.

---

## Quick Start

1. Download `Winget-Manager-v1.0.0-win-x64.zip` from [**GitHub Releases**](https://github.com/rafaelchampion/Winget-Manager/releases/latest).
2. *(Optional)* Verify checksum with `SHA256SUMS.txt`.
3. Extract the folder and launch **`WingetManager.UI.exe`** (keep `WingetManager.Elevated.exe` in the same folder for on-demand UAC upgrades).

---

## Architecture Overview

```mermaid
flowchart TB
    UI["WingetManager.UI (WinUI 3 + MVVM)"] --> App["WingetManager.Application (UseCases & Display)"]
    App --> Domain["WingetManager.Domain (Entities & Interfaces)"]
    Infra["WingetManager.Infrastructure (COM/CLI & Cache)"] --> App
    Infra --> Domain
    Infra -- "ACL Named Pipe + Token" --> Elevated["WingetManager.Elevated (UAC Helper)"]
    Elevated --> Winget["winget.exe"]
    Infra --> Winget
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for detailed layer responsibilities and security boundaries.

---

## Building from Source & Testing

### Prerequisites
- Windows 10 (Build 17763+) or Windows 11 with `winget`
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`global.json` pinned to `10.0.401`)

### Commands

```powershell
git clone https://github.com/rafaelchampion/Winget-Manager.git
cd Winget-Manager

dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run --project src/WingetManager.UI/WingetManager.UI.csproj
```

---

## Roadmap (`v1.1+`)

- **Discovery & Search UX Polish** — Rich catalog cards with source badges (`#5` / `#6` in `.product/ROADMAP.md`).
- **Microsoft Store Distribution** — MSIX packaging and Windows App Certification Kit (WACK) submission.

---

## License

Licensed under the [MIT License](LICENSE) — Copyright (c) 2026 Rafael Comunhão Ferreira.
