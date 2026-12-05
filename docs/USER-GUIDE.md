# Hardware Identity Lab

Version 1.0.0-rc.2. The executables are not digitally signed. Windows SmartScreen does not treat them as signed or as a known publisher.

This application reads a masked hardware inventory and can serve a synthetic profile to a cooperating test client. It serves that profile only after you start the local endpoint, and only to a client that speaks its protocol. It does not intercept arbitrary Windows hardware queries. It does not modify system identifiers, the registry, firmware, drivers, or other processes.

Normal operation does not require administrator privileges.

## Installation and first launch

Choose one Windows x64 package.

- Framework-dependent. The computer must already have the .NET 10 Windows Desktop Runtime for win-x64. The package does not include that runtime.
- Self-contained. The package includes the runtime it needs. It is larger and it is not trimmed.

Unzip the archive into a folder your user account can write. There is no installer. Start `App.exe`. The window opens with no inventory, no synthetic profile, and no test-client result. The status line says Ready when startup has finished. Do not approve an elevation prompt. These packages do not ask for one during normal operation.

The SHA-256 checksum of each zip is the matching line in `SHA256SUMS.txt`, which is stored next to the zip and is not inside it.

## Reading masked hardware inventory

Choose Read inventory. The application queries the local computer on a background thread. Device, board, and disk serial values are shown as Hidden when a value is present and as Unavailable when it is blank or missing. Model, capacity, and interface stay visible. The disk status sentence says how many physical disks were enumerated. A failed disk query says enumeration is unavailable and does not invent a disk row.

Choose Cancel only while a read is running. If the query has already entered Windows Management Instrumentation, it runs to completion and its result is discarded. A cancelled or failed refresh marks an existing inventory stale. The next successful read clears that mark.

## Generating, saving, and loading synthetic profiles

Choose Generate lab profile to create a new synthetic profile and select it. A profile is JSON with `Label`, `DeviceId`, `BoardId`, `DiskId`, and `Synthetic`. `Synthetic` is true. Each id starts with `LAB-` and the three ids are different. The profile always has one disk id, even when the computer has more than one physical disk.

Choose Save profile and pick a JSON path. Cancel leaves the selected profile unchanged. Choose Load profile and pick a JSON file. A valid file replaces the selected profile. Cancel, malformed JSON, a file larger than 65536 bytes, and a file that is not a synthetic profile leave the selected profile unchanged.

## Starting and stopping the local test endpoint

Select a synthetic profile first. Choose Start test client endpoint. The application opens a local named pipe, `HardwareIdentityLab.Synthetic`, for the current user only. It does not open a socket, and it stays closed until you start it. The status line says the endpoint is listening.

Choose Stop test client endpoint to close the pipe. Closing the window also closes it. After a stop, Start is enabled again. Start the endpoint again only after the previous one has stopped.

## Running the independent test client

`HardwareIdentityLab.TestClient.exe` is a separate console program in the same folder. It does not call into the window process. Run it as the same user, without elevation.

Save the selected profile, start the endpoint, then run:

```powershell
.\HardwareIdentityLab.TestClient.exe verify --expected C:\path\to\profile.json --repeat 2
```

The client reads the profile file you name and compares it with the responses. The window does not read that file. Repeat the same command after Read inventory. The same file should still pass, because the endpoint serves the selected synthetic profile and does not serve the inventory.

## Request activity and verification exit codes

The request activity list shows the newest requests kept in memory. It is not written to disk. Each row has a time, a request id, a field, the synthetic response, a status, and a handling time. Received, Successful, and Rejected are running totals. Successful means the endpoint wrote a Success response. It does not prove that the client received or accepted that response.

A matching verify run prints PASS for each field and ends with OVERALL PASS.

- Exit code 0 means the comparison passed.
- Exit code 1 means a comparison failed. The output contains FAIL and OVERALL FAIL. A response whose request id or field does not match the request is a comparison failure.
- Exit code 2 means the command could not be completed. The output contains ERROR. This includes a missing or invalid expected file, no selected profile, a rejected request, an inconsistent response, a stopped endpoint, and a closed window.

`ERROR No synthetic profile is selected.` means the endpoint is listening and no valid synthetic profile is selected. `ERROR Could not connect to the test client endpoint.` means the endpoint is stopped or the window is closed. `ERROR The response was inconsistent.` means the response did not match the response schema.

## Troubleshooting and removing the application

- The framework-dependent executable reports a missing runtime. Install the .NET 10 Windows Desktop Runtime for win-x64, or use the self-contained package.
- A button stays disabled. Another command is still running. Wait for the status line to leave the running state, or use Cancel during an inventory read.
- Save or the test client says to select a profile. Generate or load a synthetic profile first.
- Load reports malformed JSON, an invalid lab profile, or a size limit. The previous profile remains selected.
- The test client cannot connect. Start the endpoint, then run both programs as the same user without elevation.
- The window is shorter than its contents. The inventory, profile, and request activity areas scroll. The window is fitted to the monitor work area.

To remove the application, close the window, delete the unzipped folder, and delete any profile JSON files you saved. There is no installed service, driver, or application log to remove. The application does not change system identifiers, so removal does not restore them.

## Known limitations

- The packages are unsigned. SmartScreen can warn that the publisher is unknown.
- The independent guest run used one display and one virtual machine. Moving a window between monitors with different scaling was not part of that run. Physical hardware diversity was not tested.
- An unexpected listener stop is covered by automated tests and was not executed through the published window. There is no public diagnostic command for it.
- Model, capacity, and interface text are visible. Masking covers the device, board, and disk serial values.
- Request activity stays in memory, keeps the newest 50 rows, and is discarded when the window closes.
