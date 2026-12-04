# Hardware Identity Lab

Windows desktop application for read-only hardware inventory and explicitly cooperating synthetic test profiles. It does not change hardware, registry, or operating system identifiers, and it does not modify other processes.

The release candidate is 1.0.0-rc.1. The executables are not digitally signed. The repository is https://github.com/berningb/spoof.git.

## Scope

The application can:

- Read a local inventory of the computer product UUID, the baseboard serial, and every physical disk returned by one WMI query.
- Show that inventory with device, board, and disk serial values masked.
- Generate, save, and load a synthetic lab profile that contains one disk id.
- Pass that profile only to the in-process cooperating test client.

The application does not match identifiers, apply a profile to a physical device, or expose inventory to another process.

## Supported systems

- Operating system: 64-bit Windows. The development checks used Windows NT 10.0.26300 x64.
- Architecture: win-x64.
- An independent clean Windows installation was not available for this candidate. Checks on the development machine do not establish clean-machine compatibility.

## Prerequisites

- Build and test: .NET SDK 10.0.404, or another SDK that can target `net10.0` and `net10.0-windows`.
- Framework-dependent package: the .NET 10 Windows Desktop Runtime for win-x64, on a 64-bit Windows machine. Administrator rights are not required for the checked operations.
- Self-contained package: 64-bit Windows. The runtime for win-x64 is inside the package. Administrator rights are not required for the checked operations.
- Git is used by the environment check. It is not required to run a published executable.

## Build, test, and publish

From the repository root in PowerShell:

```powershell
.\scripts\Verify.ps1
.\scripts\Build.ps1
.\scripts\Test.ps1
.\scripts\Publish.ps1
dotnet run --project src/App/App.csproj
```

`HardwareIdentityLab.sln` contains Core, Inventory, App, Core.Tests, Inventory.Tests, and App.Tests. `scripts/Build.ps1` builds that solution in Release. `scripts/Test.ps1` runs the solution tests. `scripts/Verify.ps1` runs the environment check, the Release build, and the tests.

`scripts/Publish.ps1` writes two win-x64 folders under `artifacts/publish` and two zip archives plus `SHA256SUMS.txt` under `artifacts/release`. Published output is not committed. If script execution is blocked, run the same `dotnet` commands directly. Do not weaken the execution policy.

## Commands

The window starts with no inventory, no synthetic profile, and no test-client result.

- Read inventory. Reads the local machine on a background thread. Device, board, and disk serial values are shown as Hidden or Unavailable. Model, capacity, and interface stay visible. The selected profile is left in place.
- Generate lab profile. Creates a new valid synthetic profile and selects it. A previous cooperating test-client result is cleared.
- Save profile. Asks for a JSON path and writes the selected profile. Cancel leaves the profile and any test-client result unchanged. Save requires a selected profile.
- Load profile. Asks for a JSON path. A valid file replaces the selected profile and clears a previous test-client result when the profile differs. Cancel, malformed JSON, an oversized file, and a non-synthetic file leave the selected profile and the test-client result unchanged.
- Run test client. Describes the selected profile inside this process. It requires a selected profile.
- Cancel. Enabled only while an inventory read is running. A cancelled refresh keeps the previous masked inventory, marks it stale, and does not change the selected profile.

The status line states the outcome. Inventory and profile commands are unavailable while one operation is active, and they become available after success, failure, or cancellation.

## Synthetic profile format

A profile is indented JSON with `Label`, `DeviceId`, `BoardId`, `DiskId`, and `Synthetic`. `Synthetic` must be true. Each id is `LAB-` plus 32 hexadecimal digits, and the three ids are distinct. The label contains 1 to 100 characters. Files larger than 65536 bytes are rejected. Unknown JSON properties are ignored and are not shown. Saving writes only the five profile fields. Existing files that follow this shape still load. The profile always has one disk id, regardless of how many physical disks the inventory lists.

## Privacy

Inventory queries are read-only. The inventory service holds raw identifier values only while it builds a snapshot. Masking runs before the view model stores inventory text. The view model keeps the masked inventory, the selected synthetic profile, the test-client text, and the status. It does not keep the raw snapshot.

Real device, board, and disk serial values are presented as Hidden. Blank and missing values stay Unavailable. A LAB prefix is masked when `Synthetic` is false. Model, capacity, and interface type are shown because they are not used as the masked identifiers. Disk capacity is a gibibyte value with two decimal places when the WMI size is a byte count.

Unexpected inventory and profile failures use fixed sentences. Known profile failures keep the messages `Malformed profile JSON`, `Invalid lab profile`, and `Profile exceeds size limit`. Exception text is not copied into the status line. The application does not write a diagnostic log.

These guarantees do not hide model, capacity, or interface text. They also do not stop a WMI query that has already started.

## Cancellation

Cancellation is cooperative. The token is checked before a read is scheduled, between WMI queries, between disk rows, and before a result is shown. `ManagementObjectSearcher.Get` does not accept a token. A query that has already entered `Get` runs to completion on a background thread. Other commands stay disabled until it returns, and the snapshot it returns is discarded. Closing the window cancels the active read and ignores a later result.

`Inventory read cancelled.` is distinct from `Inventory read failed.` A cancelled or failed refresh marks an existing inventory stale. The next successful read clears that mark. The first read has nothing to mark stale when it fails or is cancelled before any inventory is shown.

## Distribution

Both packages target win-x64 and contain `App.exe` plus `PACKAGE.txt`. Neither executable is digitally signed.

| Package | Prerequisite | Tradeoff |
| --- | --- | --- |
| framework-dependent | .NET 10 Windows Desktop Runtime for win-x64 | Smaller download. The target machine must already have the runtime. |
| self-contained | 64-bit Windows | Larger download. The runtime travels with the application. It is not trimmed. |

`artifacts/release/SHA256SUMS.txt` lists the SHA-256 checksum of each zip. Sizes for this candidate are recorded in `PROGRESS.md`.

## Troubleshooting

- The framework-dependent executable exits immediately or reports a missing runtime: install the .NET 10 Windows Desktop Runtime for win-x64, or use the self-contained package.
- A button stays disabled: another command is still running. Wait for the status to leave `Reading local inventory...`, or use Cancel during an inventory read. Cancel does not interrupt a WMI query that has already started.
- Save or Run test client says to generate or load a profile first: select a synthetic profile before those commands.
- Load reports malformed JSON, an invalid lab profile, or a size limit: the previous profile remains selected.
- Inventory says disk enumeration is unavailable: the disk query failed. No disk row is invented. Device and board values can still be shown.
- The window is shorter than its contents: the inventory list scrolls. The minimum window size is 760 by 520.

## Known limitations

- No digital signature and no independent clean-machine run for this candidate.
- No solution-wide installer.
- WMI order is display order only. `Physical disk N` is not a durable identity.
- A returned disk row whose fields are blank is one succeeded disk of Unavailable values. A failed disk query has no disk and a different status sentence.
- Exceptions other than `ManagementException` and `UnauthorizedAccessException` fail the whole inventory read.
- The test-client sentence stays until a different profile is generated or loaded, or until the client is run again.
- Model, capacity, and interface text are visible.
- Live cancellation can lose the race when a WMI query finishes before Cancel is invoked.

## Milestones

The candidate includes the functional baseline and Milestones 2 through 7. `CHANGELOG.md` records the release history. `docs/RELEASE-CANDIDATE.md` is the checklist for 1.0.0-rc.1.
