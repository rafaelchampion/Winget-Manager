# Contributing to Winget-Manager

Thank you for contributing to **Winget-Manager**!

## Prerequisites
- Windows 10 (Build 17763+) or Windows 11 with `winget` (App Installer)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (matching `global.json`)
- Visual Studio 2022/2026 or VS Code with C# Dev Kit

## Local Development

```powershell
git clone https://github.com/rafaelchampion/Winget-Manager.git
cd Winget-Manager
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run --project src/WingetManager.UI/WingetManager.UI.csproj
```

## Conventions
1. Follow the issue/branch workflow (`feature/issue-<ID>-<short-name>` -> `staging` -> `main`). Never commit directly to `main` or `staging`.
2. Preserve Clean Architecture boundaries: `Domain` has zero dependencies; `Application` does not reference WinUI or Infrastructure.
3. Any change touching elevation, `WingetManager.Elevated`, or CLI argument construction must pass `ElevatedIpcSecurityTests` and include a STRIDE check.
4. Keep `en-US` and `pt-BR` resource dictionaries synchronized.
