# Hardware Identity Lab
Windows .NET 10 WPF starter with read-only WMI inventory and explicitly cooperating synthetic test client. LAB-prefixed identifiers are intentionally not real hardware serials. No system-wide modifications.

## Start
Extract, open this folder in Cursor, and read AGENTS.md and docs/HANDOFF.md. Install the .NET 10 SDK from Microsoft if needed, with approval. In PowerShell run:
```powershell
 dotnet --info
 .\scripts\Build.ps1
 .\scripts\Test.ps1
 dotnet run --project src/App/App.csproj
```
If scripts are blocked, use the equivalent dotnet commands directly; do not weaken execution policy. To package run scripts/Publish.ps1. Framework-dependent output requires the .NET 10 Windows Desktop Runtime.

Source is authored but not compiled here. No Windows runtime or .NET SDK was available. Package versions and Windows behavior require local verification. UI uses simple code-behind for the first prototype; MVVM is a later refactor. No remote repository has been created.

## Verification
Run `./scripts/Verify.ps1` from PowerShell on Windows with the .NET 10 SDK installed. Follow `docs/ACCEPTANCE.md` before publishing. The source has received a static review but has not been compiled in the authoring environment.
