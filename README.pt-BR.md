# Winget-Manager

> **Central nativa do Windows 11 para atualizar e manter seus aplicativos em 1 clique.**  
> Construída com C#, .NET 10, WinUI 3 (Fluent 2 + Mica), Clean Architecture e elevação UAC endurecida.

[🇺🇸 Read in English](README.md) | 🇧🇷 Português (Brasil)

[![CI](https://github.com/rafaelchampion/Winget-Manager/actions/workflows/ci.yml/badge.svg)](https://github.com/rafaelchampion/Winget-Manager/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/rafaelchampion/Winget-Manager?label=Release)](https://github.com/rafaelchampion/Winget-Manager/releases/latest)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![WinUI 3](https://img.shields.io/badge/UI-WinUI%203%20%2F%20Windows%20App%20SDK-0078D7)](https://learn.microsoft.com/windows/apps/winui/winui3/)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#início-rápido)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

---

![Captura de tela do Winget-Manager](docs/screenshots/hero.png)

---

## Por que o Winget-Manager?

O **Winget-Manager** transforma o `winget` em uma central visual amigável e nativa para Windows 11 — escondendo flags de terminal e IDs crípticos por trás de *progressive disclosure*.

- **Hero Health Card ("Consumer Velvet")**: Resumo imediato da saúde dos seus aplicativos com botão **"Update all"** em 1 clique.
- **Pílulas Segmentadas, Ordenação e Seleção Múltipla**: Filtre por `Updates`, `All` ou `Protected` (fixados/excluídos), pesquise em tempo real e atualize em lote.
- **Detecção de Versões Duplicadas**: Identifica cópias antigas instaladas lado a lado e permite removê-las com segurança.
- **Elevação UAC Endurecida (`WingetManager.Elevated`)**: Roda sem privilégios elevados por padrão e usa Named Pipe com ACL restrita ao usuário atual, token de 256 bits, validação estrita de `PackageId` e execução via `ArgumentList`.
- **Gaveta de Diagnóstico Progressivo**: Mostra explicações em linguagem humana quando algo falha, com gaveta expansível de logs sanitizados e botão **Copy Log** em 1 clique.
- **Interface Bilíngue**: Suporte nativo para `en-US` e `pt-BR`.

---

## Início Rápido

1. Baixe `Winget-Manager-v1.0.0-win-x64.zip` em [**GitHub Releases**](https://github.com/rafaelchampion/Winget-Manager/releases/latest).
2. *(Opcional)* Valide o checksum usando `SHA256SUMS.txt`.
3. Extraia o ZIP e execute **`WingetManager.UI.exe`** (mantenha `WingetManager.Elevated.exe` na mesma pasta para atualizações com UAC sob demanda).

---

## Visão Geral da Arquitetura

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

Veja [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) para detalhes das camadas e modelo de segurança.

---

## Compilação Local e Testes

### Pré-requisitos
- Windows 10 (Build 17763+) ou Windows 11 com `winget`
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`global.json` fixado em `10.0.401`)

### Comandos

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

- **Descoberta e Pesquisa Avançada** — Cartões ricos de catálogo e badges de origem.
- **Distribuição na Microsoft Store** — Empacotamento MSIX e certificação WACK.

---

## Licença

Licenciado sob a [Licença MIT](LICENSE) — Copyright (c) 2026 Rafael Comunhão Ferreira.
