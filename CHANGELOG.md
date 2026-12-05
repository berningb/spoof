# Changelog

## Unreleased

Independent VM validation and both defect corrections are recorded in `docs/INDEPENDENT-VALIDATION.md`. The stop-button command refresh is posted onto the UI thread. The window is clamped to the monitor work area, which corrects the 150% case where the status bar fell outside a 1080-pixel display. The inventory row keeps a scroll viewport at that height. The request activity header now scrolls with the request rows, so the 88 device-independent-pixel minimum no longer leaves that list with a zero viewport. The latest validated package checksums are the final package table in that report. The self-contained 125% stop, restart, maximize, and restore check is recorded there. Multi-monitor DPI transitions were not independently exercised. Unexpected listener loss is covered by automated tests and was not executed in the published guest. Physical hardware diversity remains untested. The distribution packages remain unsigned. This is not a tagged release. The proposed candidate version is 1.0.0-rc.2. The historical sections below still describe 1.0.0-rc.1. No project license was selected, and no signing certificate was purchased.

## 80f49a5

Milestone 9.1 was committed as 80f49a5 and pushed to origin/main. It is not a tagged release and it does not change the 1.0.0-rc.1 version.

- Show endpoint phases Stopped, Starting, Listening, and Stopping, and wait for disposal before another start.
- Bound each UI activity update to 8 rows. Handling time is the server work after the request line is read, including the write attempt.

## f7c8186

Milestone 9 was committed as f7c8186 and pushed to origin/main. It is not a tagged release and it does not change the 1.0.0-rc.1 version.

- Bound endpoint connections, added server read and write deadlines, and report an unexpected listener stop.
- Versioned the pipe protocol, reject unexpected properties and inconsistent responses, and compare verify results to the submitted request id and field.
- Count a successful request only after the Success response is written. A failed write is Transport and does not claim the client received it.

## 0bae246

Milestone 8 was committed as 0bae246 and pushed to origin/main. It is not a tagged release and it does not change the 1.0.0-rc.1 version.

- Added HardwareIdentityLab.TestClient.exe, a separate console process, and an opt-in current-user named pipe that serves only the selected synthetic profile.
- Added the request activity panel and tests for validation, profile changes, shutdown, and a separate-process verification run.

## 1.0.0-rc.1

Release candidate prepared from commit 2ba5921 on 2026-12-04. This candidate packages the existing application. It does not add inventory, profile, or test-client behavior.

- Added `HardwareIdentityLab.sln` for Core, Inventory, App, Core.Tests, Inventory.Tests, and App.Tests.
- Set the product version to 1.0.0-rc.1.
- Publish now produces framework-dependent and self-contained win-x64 zip archives and SHA-256 checksums.
- The executables are not digitally signed.
- Documentation covers use, privacy, cancellation, packaging, and the release checklist.

## 2026-12-04

- Milestone 6: cooperative cancellation for inventory reads, stale inventory after a failed or cancelled refresh, and removal of an obsolete cooperating test-client result when a different profile is generated or loaded.
- Milestone 5: side-by-side masked inventory and synthetic profile presentation, with independent state and an explicit disk enumeration status.
- Milestone 4: every physical disk is read from one WMI row. Synthetic profiles keep a single disk id.
- Milestone 3: the window uses a view model and injectable services. A LAB prefix is masked when `Synthetic` is false.
- Milestone 2: WMI access is behind a testable query boundary, and real inventory identifiers are masked in the presentation.
- Functional baseline: the first verified local run of inventory, synthetic profiles, save and load, and the cooperating test client.
