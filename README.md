# Hardware Identity Lab

Windows .NET 10 WPF application for read-only hardware inventory and explicitly cooperating synthetic test profiles. It does not change hardware, registry, or operating system identifiers, and it does not modify other processes.

Verified locally on Windows NT 10.0.26300 x64 with .NET SDK 10.0.404. The repository is https://github.com/berningb/spoof.git.

## Architecture

The App project is the WPF window. `MainWindow` creates the production services and binds to `MainWindowViewModel`. The view model keeps masked inventory, the selected synthetic profile, the cooperating test-client result, and status text as separate state. Inventory reading is the asynchronous command. The other operations stay synchronous. Code-behind stays at startup and disposes the view model when the window closes.

Core owns the synthetic identity record, profile validation and JSON persistence, presentation masking, and the cooperating test client. Inventory owns read-only WMI access. `WindowsInventory` returns every physical disk from one WMI row query. Tests do not query live hardware.

`Synthetic` is the only flag that shows identifier values. Real device, board, and disk serial values are presented as Hidden. Model, capacity, and interface type stay visible. Blank and unavailable values stay Unavailable. A LAB prefix is masked when `Synthetic` is false. Existing profile files still contain one disk id.

## Tests

`scripts/Test.ps1` runs three xUnit projects:

- Core.Tests covers profile generation, validation, persistence limits, and masking.
- Inventory.Tests covers WMI result handling with fake queries, including multiple disks.
- App.Tests covers the view model with fake services. Those tests do not open file dialogs or read live hardware.

## Run

From the repository root in PowerShell:

```powershell
.\scripts\Verify.ps1
.\scripts\Build.ps1
.\scripts\Test.ps1
dotnet run --project src/App/App.csproj
```

If script execution is blocked, run the same `dotnet` commands directly. Do not weaken the execution policy.

## Publish

`scripts/Publish.ps1` writes a framework-dependent win-x64 build to `artifacts/app`. The published executable needs the .NET 10 Windows Desktop Runtime. Published output is not committed.

## Completed milestones

- Functional baseline on the verified Windows machine.
- Milestone 2: testable WMI inventory and masked presentation.
- Milestone 3: MVVM command bindings, service boundaries, and view model tests.
- Milestone 4: read-only enumeration of every physical disk.
- Milestone 5: side-by-side inventory and synthetic profile presentation.
- Milestone 6: cancellable inventory reads, stale inventory presentation, and removal of an obsolete test-client result when the selected profile changes.

Still deferred: a solution file.
