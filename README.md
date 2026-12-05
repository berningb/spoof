# Hardware Identity Lab

Windows desktop application for read-only hardware inventory and explicitly cooperating synthetic test profiles. It does not change hardware, registry, or operating system identifiers, and it does not modify other processes.

The proposed release candidate is 1.0.0-rc.2. The executables are not digitally signed, and Windows SmartScreen does not treat them as signed or as a known publisher. The 1.0.0-rc.1 records remain in `docs/RELEASE-CANDIDATE.md`. The repository is https://github.com/berningb/spoof.git. Concise end-user instructions are in `docs/USER-GUIDE.md`.

## Scope

The application can:

- Read a local inventory of the computer product UUID, the baseboard serial, and every physical disk returned by one WMI query.
- Show that inventory with device, board, and disk serial values masked.
- Generate, save, and load a synthetic lab profile that contains one disk id.
- Pass that profile to the in-process cooperating test client.
- Serve that same selected profile to a separate HardwareIdentityLab.TestClient.exe process after the operator starts the local endpoint.

The application does not match identifiers, apply a profile to a physical device, or return hardware inventory to another process.

## Supported systems

- Operating system: 64-bit Windows. The development checks used Windows NT 10.0.26300 x64.
- Architecture: win-x64.
- The guest results for this candidate are in `docs/INDEPENDENT-VALIDATION.md`. Checks on the development machine do not replace that guest run.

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

`HardwareIdentityLab.sln` contains Core, Inventory, Channel, App, TestClient, Core.Tests, Inventory.Tests, Channel.Tests, TestClient.Tests, and App.Tests. `scripts/Build.ps1` builds that solution in Release. `scripts/Test.ps1` runs the solution tests. `scripts/Verify.ps1` runs the environment check, the Release build, and the tests.

`scripts/Publish.ps1` writes two win-x64 folders under `artifacts/publish` and two zip archives plus `SHA256SUMS.txt` under `artifacts/release`. Published output is not committed. If script execution is blocked, run the same `dotnet` commands directly. Do not weaken the execution policy.

## Commands

The window starts with no inventory, no synthetic profile, and no test-client result.

- Read inventory. Reads the local machine on a background thread. Device, board, and disk serial values are shown as Hidden or Unavailable. Model, capacity, and interface stay visible. The selected profile is left in place.
- Generate lab profile. Creates a new valid synthetic profile and selects it. A previous cooperating test-client result is cleared.
- Save profile. Asks for a JSON path and writes the selected profile. Cancel leaves the profile and any test-client result unchanged. Save requires a selected profile.
- Load profile. Asks for a JSON path. A valid file replaces the selected profile and clears a previous test-client result when the profile differs. Cancel, malformed JSON, an oversized file, and a non-synthetic file leave the selected profile and the test-client result unchanged.
- Run test client. Describes the selected profile inside this process. It requires a selected profile.
- Cancel. Enabled only while an inventory read is running. A cancelled refresh keeps the previous masked inventory, marks it stale, and does not change the selected profile.
- Start test client endpoint. Opens the local pipe for HardwareIdentityLab.TestClient.exe. The pipe stays closed until this command. Requests read the currently selected synthetic profile. With no profile selected, the client receives a controlled error.
- Stop test client endpoint. Closes the pipe. Closing the window also closes it.

The status line states the outcome. Inventory and profile commands are unavailable while one operation is active, and they become available after success, failure, or cancellation.

## Synthetic profile format

A profile is indented JSON with `Label`, `DeviceId`, `BoardId`, `DiskId`, and `Synthetic`. `Synthetic` must be true. Each id is `LAB-` plus 32 hexadecimal digits, and the three ids are distinct. The label contains 1 to 100 characters. Files larger than 65536 bytes are rejected. Unknown JSON properties are ignored and are not shown. Saving writes only the five profile fields. Existing files that follow this shape still load. The profile always has one disk id, regardless of how many physical disks the inventory lists.

## Independent test client

HardwareIdentityLab.TestClient.exe is a separate console process. It does not call a method inside the WPF process. App.exe listens only after Start test client endpoint. The listener is a named pipe, `HardwareIdentityLab.Synthetic`, created with `PipeOptions.CurrentUserOnly`. The client always connects to the local pipe server and has no host argument. There is no socket listener. Run both programs as the same user and at the same elevation. Neither command needs elevation.

The expected profile is a JSON file you supply. The client loads that file itself and compares it with the responses. The server does not read that file.

From the repository, start the window:

```powershell
dotnet run --project src/App/App.csproj -c Release
```

Generate or load a synthetic profile, save it if you want a file to compare, then start the endpoint. In a second PowerShell window:

```powershell
dotnet run --project src/TestClient/TestClient.csproj -c Release -- verify --expected C:\path\to\profile.json --repeat 2
```

From a published folder, the same check is:

```powershell
.\App.exe
.\HardwareIdentityLab.TestClient.exe verify --expected C:\path\to\profile.json --repeat 2
```

A matching run prints one line per field and exits 0:

```text
PASS DeviceId request 1
PASS BoardId request 1
PASS DiskId request 1
PASS Profile request 1
PASS DeviceId request 2
PASS BoardId request 2
PASS DiskId request 2
PASS Profile request 2
OVERALL PASS
```

The request activity panel shows the same eight requests. Counts read Received 8, Successful 8, Rejected 0, with endpoint state "Endpoint listening for the current user." Successful means the server wrote a Success response to the pipe. It does not mean the client received that response or that the client accepted it. Each row has a timestamp, a request id such as verify-1-DeviceId, the field, the synthetic response, status Success, and a handling time in milliseconds. Handling time starts after the request line is read and includes the write attempt. It does not include waiting for the client to send the request, and it does not show that the client received the response. For a single field, the response is that synthetic id. For the profile request, the response is the label and the three ids. An illustration of a device response is LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa. That illustration is the shape of a lab id, not a value read from this computer. The live row shows the id from the profile you generated or loaded.

Exit code 1 means a comparison failed and the output contains FAIL and OVERALL FAIL. A response whose request id or field does not match the request is a comparison failure, not a pass. Exit code 2 means the endpoint was not started, the profile was missing or invalid, the request was rejected, or the response was structurally inconsistent. Those cases print an ERROR line. `ERROR No synthetic profile is selected.` is the controlled result when the endpoint is listening and no valid synthetic profile is selected. `ERROR Could not connect to the test client endpoint.` is the result after Stop or after the window closes. `ERROR The response was inconsistent.` means the response did not match the strict response schema.

Repeat the verify command after Read inventory. The same expected file should still pass. A failed load leaves the previous responses in place. Generate or load a different valid profile and the next verify against the old file fails until you point `--expected` at the new profile.

Ordinary Windows hardware queries stay read-only. Compare disk count, and compare whether the product UUID and baseboard serial are present, before and after the inventory read. Do not record the identifier values.

## Privacy

Inventory queries are read-only. The inventory service holds raw identifier values only while it builds a snapshot. Masking runs before the view model stores inventory text. The view model keeps the masked inventory, the selected synthetic profile, the test-client text, and the status. It does not keep the raw snapshot.

Real device, board, and disk serial values are presented as Hidden. Blank and missing values stay Unavailable. A LAB prefix is masked when `Synthetic` is false. Model, capacity, and interface type are shown because they are not used as the masked identifiers. Disk capacity is a gibibyte value with two decimal places when the WMI size is a byte count.

Unexpected inventory and profile failures use fixed sentences. Known profile failures keep the messages `Malformed profile JSON`, `Invalid lab profile`, and `Profile exceeds size limit`. Exception text is not copied into the status line. The application does not write a diagnostic log. Request activity stays in memory, keeps the newest 50 rows, and is not written to disk. The pipe message is protocol version 1. A request has exactly `Version`, `RequestId`, and `Field`. A response has only `Version`, `RequestId`, `Field`, `Status`, `Value`, `Profile`, and `Error`, and only the combination allowed for that status. It does not contain inventory fields. Profile files are unchanged and do not carry a protocol version.

These guarantees do not hide model, capacity, or interface text. They also do not stop a WMI query that has already started.

## Cancellation

Cancellation is cooperative. The token is checked before a read is scheduled, between WMI queries, between disk rows, and before a result is shown. `ManagementObjectSearcher.Get` does not accept a token. A query that has already entered `Get` runs to completion on a background thread. Other commands stay disabled until it returns, and the snapshot it returns is discarded. Closing the window cancels the active read and ignores a later result.

`Inventory read cancelled.` is distinct from `Inventory read failed.` A cancelled or failed refresh marks an existing inventory stale. The next successful read clears that mark. The first read has nothing to mark stale when it fails or is cancelled before any inventory is shown.

## Distribution

Both packages target win-x64 and contain `App.exe`, `HardwareIdentityLab.TestClient.exe`, and `PACKAGE.txt`. None of these executables are digitally signed.

| Package | Prerequisite | Tradeoff |
| --- | --- | --- |
| framework-dependent | .NET 10 Windows Desktop Runtime for win-x64 | Smaller download. The target machine must already have the runtime. |
| self-contained | 64-bit Windows | Larger download. The runtime travels with the application. It is not trimmed. |

`artifacts/release/SHA256SUMS.txt` lists the SHA-256 checksum of each zip from the latest local publish. The historical 1.0.0-rc.1 checksums remain in `docs/RELEASE-CANDIDATE.md` and in the Milestone 7 section of `PROGRESS.md`. The proposed 1.0.0-rc.2 checksums are recorded in `docs/RELEASE-CANDIDATE-1.0.0-rc.2.md` after publish. Later local publishes are not a tagged release.

## Troubleshooting

- The framework-dependent executable exits immediately or reports a missing runtime: install the .NET 10 Windows Desktop Runtime for win-x64, or use the self-contained package.
- A button stays disabled: another command is still running. Wait for the status to leave `Reading local inventory...`, or use Cancel during an inventory read. Cancel does not interrupt a WMI query that has already started.
- Save or Run test client says to generate or load a profile first: select a synthetic profile before those commands.
- Load reports malformed JSON, an invalid lab profile, or a size limit: the previous profile remains selected.
- Inventory says disk enumeration is unavailable: the disk query failed. No disk row is invented. Device and board values can still be shown.
- The window is shorter than its contents: the inventory list and the request list scroll. The minimum window size is 760 by 520.
- The test client cannot connect: start the endpoint, then run both programs as the same user without elevation. A second app instance cannot listen while the first endpoint is started.
- The test client reports that no synthetic profile is selected: generate or load a profile before the request.

## Known limitations

- No digital signature. The distribution packages remain unsigned. The guest results are in `docs/INDEPENDENT-VALIDATION.md`.
- Multi-monitor DPI transitions have not been independently exercised. The guest has one display.
- Unexpected listener loss is covered by automated tests and was not executed in the published guest.
- Physical hardware diversity remains untested. The independent run used one virtual machine.
- No solution-wide installer.
- WMI order is display order only. `Physical disk N` is not a durable identity.
- A returned disk row whose fields are blank is one succeeded disk of Unavailable values. A failed disk query has no disk and a different status sentence.
- Exceptions other than `ManagementException` and `UnauthorizedAccessException` fail the whole inventory read.
- The test-client sentence stays until a different profile is generated or loaded, or until the client is run again.
- Model, capacity, and interface text are visible.
- Live cancellation can lose the race when a WMI query finishes before Cancel is invoked.
- The test client endpoint is opt-in, limited to the current user and elevation, and allows 8 pipe instances, with at most 7 connections being served at once. It is not a system-wide hook and it does not answer arbitrary programs that do not speak protocol version 1.
- A request or response is at most 8192 bytes. The server reads and writes with a 5 second deadline. The client allows 3 seconds to connect and 5 seconds for each exchange. An idle client, an incomplete frame, invalid UTF-8, or a frame that stays oversized after 8192 extra discarded bytes closes that connection without an activity row.
- Request activity is memory only. The window keeps the newest 50 rows, and pending UI notifications are also capped at 50. Received, successful, and rejected stay as running totals. Successful counts a Success response written to the pipe. It does not prove client receipt or client validation. A write that fails is Transport and counts as rejected.
- Milestone 8 is commit 0bae246. Milestone 9 is commit f7c8186. Milestone 9.1 is commit 80f49a5. None of these is a new package version, tag, or GitHub release.

## Milestones

The committed candidate includes the functional baseline and Milestones 2 through 10.2. Milestone 7 is commit 92d1bc6. Milestone 8 is commit 0bae246. Milestone 9 is commit f7c8186. Milestone 9.1 is commit 80f49a5. Milestone 10.2 is commit d197effd8a9afe065192812c9991bd9631dd957a. `CHANGELOG.md` records the release history. `docs/RELEASE-CANDIDATE.md` is the checklist for 1.0.0-rc.1. `docs/RELEASE-CANDIDATE-1.0.0-rc.2.md` is the proposed 1.0.0-rc.2 checklist. It awaits independent review and distribution decisions.
