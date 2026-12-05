# Independent environment validation

This procedure checks the published 1.0.0-rc.1 packages on a Windows installation that is not the development machine. The proposed 1.0.0-rc.2 packages are recorded separately in `docs/RELEASE-CANDIDATE-1.0.0-rc.2.md`. The checksums in this file stay the 1.0.0-rc.1 guest record. A fresh directory on the development machine is not a substitute. Do not record hardware identifier values. Do not create a Git tag, a GitHub release, or a signing certificate. The endpoint stays opt-in and answers only a cooperating synthetic client.

Starting commit: 988000a7cebe25e5e7ca733fa4342c04a6155de6.

## Packages

Product version is still 1.0.0-rc.1. Authenticode status is NotSigned. The historical candidate checksums in `docs/RELEASE-CANDIDATE.md` stay framework-dependent zip 243554 bytes, SHA-256 8123a496eeca3e54002754a8792d9bd7f6f57e76d14681529af625c2867be9a1, and self-contained zip 63293235 bytes, SHA-256 f6af461136acf01ff47c379af61bf715e96bf935dd9a805dce0d1a8b117d1eab.

The table below is the Milestone 10.1 retest. Those packages include the stop-button fix and the window-fit correction. They do not include the later inventory-row change or the activity-header correction. The guest recomputed these SHA-256 values.

| Package | Zip bytes | Folder bytes | SHA-256 |
| --- | ---: | ---: | --- |
| HardwareIdentityLab-1.0.0-rc.1-win-x64-framework-dependent.zip | 368369 | 866339 | 196168b69792fb21ce23f3f5b3c62b58c2d7868dfe82b93245d0a48a46b20b5b |
| HardwareIdentityLab-1.0.0-rc.1-win-x64-self-contained.zip | 63419741 | 147127152 | 1f88e13b288f4e85a92d0fe2d1202da5e7545e26d0acb2ce7b784cb7d9b0c987 |

Both layouts contain `App.exe`, `HardwareIdentityLab.TestClient.exe`, and `PACKAGE.txt`. There is no installer. Unzip the archive and run `App.exe`.

The guest copies of those two zips have the same SHA-256 values and the same byte sizes. The zips were written after `src/App/MainWindowViewModel.cs`, `src/App/MainWindow.xaml.cs`, `src/App/WindowWorkAreaFit.cs`, and the matching tests. The stop-button packages that were measured before this correction were framework-dependent zip 364087 bytes, SHA-256 1aac94c6510a335537211873651067143d78f0edeb71064fd7411c7c1bd6c4a5, and self-contained zip 63415459 bytes, SHA-256 6da78dbf32ee1c1322f5cc814d3c3b40b40fbb883449714d2676cb57ece4212e. Those are not the packages in the retest.

The framework-dependent package requires the .NET 10 Windows Desktop Runtime for win-x64. The self-contained package carries that runtime and must be tested where `dotnet` is not installed.

## Stop-button defect

The first self-contained lifecycle run showed this before the packages above were published. After Stop, the status was `Test client endpoint stopped.` and the endpoint state was `Endpoint stopped.` UI Automation reported Start and Stop disabled. Start could not be invoked from the window.

`BeginStopEndpoint` in `src/App/MainWindowViewModel.cs` disposes the listening pipe on a thread-pool task. That completion used to call `RaiseCanExecuteChanged` for Start and Stop on the pool thread. `RelayCommand.RaiseCanExecuteChanged` in `src/App/RelayCommand.cs` raises `CanExecuteChanged` on the caller. WPF updates a button from that event only on the dispatcher thread. The status binding still changed, because WPF marshals `PropertyChanged`. The button did not.

`AStartWaitsUntilThePreviousEndpointIsDisposed` asserts `StartEndpointCommand.CanExecute` after the stop settles. The predicate was already true. That test does not create a WPF button, so a requery raised off the UI thread still passed.

The completion now posts those two command refreshes to the UI context. If the context is missing, or the completion is already on it, the refresh runs immediately. That is `src/App/MainWindowViewModel.cs` lines 785 through 792.

`StoppingPostsTheCommandRefreshOntoTheUiContext` builds the model on a queued synchronization context. After stop, the command predicate is true and only the synchronous Stopping requery has been delivered. The stopped requery is still queued. Running the queue increases the requery count.

## Window sizing defect

The 150% failure below is the measurement of the packages before this correction. It stays in this report as the original result.

`MainWindow.xaml` line 1 sets the design size to 980 by 960 device-independent pixels, with a minimum of 760 by 520. Those units are not physical pixels. The manifest stays PerMonitorV2. At 150% the system DPI is 144, so 960 device-independent pixels is 1440 physical pixels. On the guest's 1920 by 1080 display the work area was 1920 by 1008. Windows did not shrink the window to that work area. It showed both packages at 1470 by 1106 and cascaded them, self-contained from (190, 190) and framework-dependent from (114, 114). The bottoms were 1296 and 1220. Both were past the screen and past the work area, so the status bar was outside the work area.

The design size, the font sizes, and DPI awareness were left as they were. `WindowWorkAreaFit` converts the monitor work area from physical pixels to device-independent pixels and clamps the requested outer width and height into that area. When the work area is shorter than the design minimum, the minimum for that axis becomes the work area so the window can still be placed. A missing position is centered. A position that would leave the window outside the work area slides back inside. `MainWindow` reads the nearest monitor with `MonitorFromWindow` and `GetMonitorInfo`, applies that fit when the HWND is created, when DPI changes, when the window returns to Normal, and when a resize or move ends. During the drag itself it updates the minimum and maximum without pulling the window back, so the pointer can cross onto another monitor. A second fit of an already fitted placement returns the same rectangle, and the window ignores a reentrant call while a fit is in progress. Assignments smaller than half a device-independent pixel are skipped. Maximized and minimized states are left unchanged. The guest has one display, so a move between monitors with different scaling was not part of the guest run. The tests cover a monitor to the left of the primary, a monitor above it, a work area smaller than both design minimums, and a repeated fit.

## Inventory pane at 150%

The guest retest moved the request-activity scroll percent and left the inventory scroll percent at 0. That inventory pattern also had an empty bounding rectangle. Measuring the same tree at the content size of a 672 device-independent-pixel window showed why. The inventory row stayed at its 80 minimum, the card header used that height, and the scroll viewport was 0 while the disk extent was about 361. The disk serial was outside the viewport, and scrolling did not bring it into view. The content did not fit. The viewport was not usable.

The inventory row is now a star row with a minimum of 140. The activity row stays 180 when the window is tall enough and can shrink to 88 when it is not. The cards clip to their bounds, and the profile body is in a scroll viewer. `AShortWindowKeepsPopulatedInventoryInsideTheScrollViewer` measures a populated disk at that short size. The viewport is non-zero, and scrolling to the end brings the disk serial inside it. At the design content height the activity row is still 180. This row change was not in the Milestone 10.1 packages listed above.

## Activity viewport

Forcing the activity row to its 88 device-independent-pixel minimum left the scroll viewer at height 0. The fixed header measured 122.4 device-independent pixels, which is more than the 56 device-independent pixels inside the card after its padding. At the design row of 180 the same header left a viewport of about 23.6, and scrolling to the end did not bring a request id into that strip.

The request activity title, explanation, endpoint state, counters, empty state, and request rows are now one scroll viewer. The row minimum stays 88, and the design height stays 180. `ConstrainedPanesKeepInventoryProfileAndActivityReachable` fills three synthetic disks, the stale-inventory message, the synthetic profile, a multi-line cooperating test client result, and four request rows. At content heights 600, 633, and 900, and again with the activity row forced to 88, each of the three scroll viewports stays usable. The last disk serial, the profile validation line, and a request id can be scrolled into view, and the test client result stays inside the arranged content.

`AMonitorAboveThePrimaryKeepsItsNegativeTop` converts a monitor above the primary with horizontal DPI 96 and vertical DPI 120. That is arithmetic in `WindowWorkAreaFit`. It is not a Windows multi-monitor session. The guest has one display.

## Final packages

These packages were published from the application source after the activity-header correction. The guest recomputed the same SHA-256 values and the same zip sizes. Before this commit, the host recomputed the same SHA-256 values, and no application source file was newer than the published zips. They are the latest validated packages. Product version remains 1.0.0-rc.1 and Authenticode remains NotSigned.

| Package | Zip bytes | Folder bytes | SHA-256 |
| --- | ---: | ---: | --- |
| HardwareIdentityLab-1.0.0-rc.1-win-x64-framework-dependent.zip | 368422 | 866363 | 142b7c72104c0374358f9fd0a63fc9675db565f00d5b2fd2abb77ee12e5e2152 |
| HardwareIdentityLab-1.0.0-rc.1-win-x64-self-contained.zip | 63419794 | 147127176 | 1895c4d3f2277bebbc23269730c1327bc24e00bd7bc6bf270cf9505c9ea39f86 |

## Remaining limitations

- The guest has one display, so a DPI change while moving between monitors was not independently exercised.
- Unexpected listener loss is covered by the automated tests and remains UNEXECUTED in the published guest. No public diagnostic command was added.
- The guest is one virtual machine. Physical hardware diversity was not tested.
- Both distribution packages remain unsigned.

## Environment

Use one of these, in this order:

1. A separate Windows 10 or Windows 11 x64 machine that does not have the .NET SDK or the .NET 10 Desktop Runtime installed.
2. A virtual machine with a clean Windows installation and no .NET SDK.
3. Windows Sandbox, only if `WindowsSandbox.exe` is already available. Do not enable the feature on the development machine as part of this check. The sandbox user is a standard account. For the network check, disable sandbox networking.

Copy only the two zip files to that environment. Do not copy the repository, the SDK, or a saved profile that contains identifiers from the development machine.

Confirm the account is a standard user. `whoami /groups` should show Medium Mandatory Level. The Administrators group should not be an enabled group used for allow decisions. Do not elevate the prompt or the application.

Before the first launch, record only these facts. Do not write the identifier strings.

- Whether the computer product UUID is non-empty.
- Whether the baseboard serial is non-empty.
- The physical disk count.

Repeat that record after the last check. The three facts must match the first record.

## Self-contained package

Run this where `dotnet --list-runtimes` fails or lists no runtimes.

1. Unzip the self-contained archive.
2. Launch `App.exe`. It must reach status Ready without asking for a runtime install and without an elevation prompt.
3. Complete the 10-step checklist below.
4. Complete the lifecycle and scaling checks below.

## Framework-dependent package

Use the same clean environment before any runtime install.

1. Unzip the framework-dependent archive.
2. Launch `App.exe`. It must not reach status Ready. Record the exact dialog or exit text.
3. Install only the .NET 10 Windows Desktop Runtime for win-x64. Do not install the SDK.
4. Launch `App.exe` again. It must reach status Ready without elevation.
5. Complete the 10-step checklist below.
6. Complete the lifecycle and scaling checks below.

## Ten-step checklist

Run this once for each package after that package can reach Ready. Stay in the unzipped folder. Do not record profile identifier values. Delete the temporary profile file at the end.

1. Launch `App.exe`. Status is Ready.
2. Generate a lab profile. Validation reads Valid synthetic profile.
3. Save the profile. Status reads Synthetic profile saved.
4. Start the test client endpoint. Status reads Test client endpoint is listening. Endpoint state reads Endpoint listening for the current user.
5. Open PowerShell in that published directory.
6. Run `.\HardwareIdentityLab.TestClient.exe verify --expected <saved.json> --repeat 2`. Exit 0, eight PASS lines, and OVERALL PASS.
7. Activity reads received 8, successful 8, rejected 0.
8. Generate a different profile and repeat the verify command against the original file. Exit 1 and OVERALL FAIL.
9. Load the original file and repeat verify. Exit 0, eight PASS lines, and OVERALL PASS.
10. Close the window. Run verify once more. Exit 2 and the line `ERROR Could not connect to the test client endpoint.`

## Lifecycle

On each package, after a profile is selected:

1. Start. The phase text becomes Endpoint starting. and then Endpoint listening for the current user. Status becomes Test client endpoint is listening.
2. Stop. The phase text becomes Endpoint stopping. and then Endpoint stopped. Status becomes Test client endpoint stopped. Start stays unavailable until stopping finishes.
3. Start again immediately. The second start reaches listening, and verify against the saved file exits 0.
4. Close the window while it is listening. The process exits, and the next verify exits 2 with the connection error above.

Unexpected listener loss while the window remains open is not a public command. Do not mark that manual case passed. The development-machine automated tests cover a listener that stops after it was shown as listening and a listener that stops before listening is published. Those tests are not this independent check.

## Display scaling

Where the environment can change scale, relaunch `App.exe` at 100%, 125%, and 150%. At each scale, confirm the window opens inside the work area, the operation buttons remain reachable, text is not clipped, and the inventory and activity lists scroll. The design minimum is 760 by 520, and it is lowered only when the work area is smaller. Do not record identifier values.

## Privileges, installation, and network

- Do not run an installer for the application. Unzip and launch.
- Do not accept a User Account Control prompt. If one appears, stop and record the package and the action that caused it.
- For the network observation, disable external network access before launch. Run the self-contained checklist. The pipe client is local. Then record whether `App.exe` and `HardwareIdentityLab.TestClient.exe` opened any remote connection. Normal operation must not require one.

## Results

Mark each row PASS, FAIL, or UNEXECUTED. Do not convert UNEXECUTED to PASS because the development machine already ran a similar check.

| Check | Self-contained | Framework-dependent |
| --- | --- | --- |
| No SDK and no separate .NET 10 Desktop Runtime before the intended install | PASS | PASS |
| Launch before the runtime install does not reach Ready | Not applicable | PASS |
| Launch reaches Ready after only the required runtime is present | PASS | PASS |
| Ten-step checklist | PASS | PASS |
| Standard user, no elevation | PASS | PASS |
| Start, stop, and immediate restart | PASS | PASS |
| Window close releases the pipe | PASS | PASS |
| Unexpected listener loss while the window stays open | UNEXECUTED | UNEXECUTED |
| Scale 100% before the window fit, empty Ready | PASS | PASS |
| Scale 125% before the window fit, empty Ready | PASS | PASS |
| Scale 150% before the window fit | FAIL | FAIL |
| Scale 100% after the window fit, populated | PASS | PASS |
| Scale 125% after the window fit, populated | PASS | PASS |
| Scale 150% after the window fit, populated | PASS | PASS |
| Final packages, scale 100%, populated panes and checklist | PASS | PASS |
| Final packages, scale 125%, populated panes | PASS | PASS |
| Final packages, scale 125%, stop, restart, maximize, and restore | PASS | PASS |
| Final packages, scale 150%, populated panes | PASS | PASS |
| UUID presence, board serial presence, and disk count unchanged, values omitted | PASS | PASS |
| No application installer | PASS | PASS |
| No remote network connection during normal operation | PASS | PASS |

The self-contained checklist, lifecycle, 100% layout, and offline observation ran as LabTester before any .NET runtime was installed. `dotnet` was not available then. The framework-dependent `App.exe` showed the dialog text `You must install .NET Desktop Runtime to run this application.` It also showed `Download it now`, `See details`, and `Close`. It did not reach Ready and it did not show a User Account Control prompt.

A quiet install from a filtered LabAdmin token failed with Burn result `0x800705b3` and did not install a runtime. LabAdmin then started an elevated PowerShell and ran the same installer with `/install /quiet /norestart`. That log ended with exit code `0x0` and no restart. The installed runtimes are Microsoft.NETCore.App 10.0.15 and Microsoft.WindowsDesktop.App 10.0.15. `dotnet --list-sdks` printed nothing. The framework-dependent checks after that point ran again as LabTester at Medium Mandatory Level, with the Administrators group absent.

Both checklists recorded Ready, Valid synthetic profile, Synthetic profile saved., Test client endpoint is listening., and Endpoint listening for the current user. `verify --repeat 2` exited 0 with eight PASS lines and OVERALL PASS. Activity was received 8, successful 8, rejected 0. A different profile against the saved file exited 1 with eight FAIL lines and OVERALL FAIL. Reloading the saved file exited 0 with eight PASS lines and OVERALL PASS. After the window closed, verify exited 2 with `ERROR Could not connect to the test client endpoint.` No App.exe launch showed a User Account Control prompt.

On both packages the endpoint reached Endpoint listening for the current user. and Test client endpoint is listening., then Endpoint stopped. and Test client endpoint stopped. Start was enabled after the stop, the second start reached listening, and verify exited 0. The poll did not observe the transient strings `Endpoint starting.` or `Endpoint stopping.`, and it did not observe Start disabled during the stop. Those unseen strings are not marked passed. Closing the listening window again produced exit 2.

At 100% the system DPI was 96 and both windows were 980 by 920. At 125% the system DPI was 120 and both windows were 1225 by 922. Those two scales recorded Ready, no elevation, and all eight operation buttons inside the window. They did not compare the window bottom with the work area. At Ready, with empty inventory and no request rows, no pane reported a vertical scroll range. Those rows are the measurements from before the window-fit correction.

The 150% follow-up used a DPI-aware measurement on a 1920 by 1080 display at system DPI 144. The work area was 1920 by 1008. Both packages were opened with a read inventory, a selected synthetic profile, and eight request rows. The outer window was 1470 by 1106 for both. The self-contained window started at (190, 190), so its bottom was 1296. The framework-dependent window started at (114, 114), so its bottom was 1220. Both bottoms are below the 1080 screen edge and below the work-area bottom at 1008. The status line was outside the work area on both. The eight operation buttons were inside the work area. Two panes were vertically scrollable, and a large scroll increment moved each one. Tab reached Read inventory, Generate lab profile, Save profile, Load profile, Run test client, and Stop test client endpoint. Cancel and Start were disabled in that state, so they were not tab stops. No focused element was offscreen. The fixed window height in `src/App/MainWindow.xaml` line 1 is 960 device-independent pixels, which is 1440 physical pixels at 150%. The shown outer height was 1106. That is the 150% failure. It was recorded before the window-fit correction and it is retained here.

The corrected packages were tested again on the same 1920 by 1080 display with inventory read, a synthetic profile selected, and eight request rows. At 100%, DPI 96, the work area was 1920 by 1032. The self-contained window was 980 by 960 at (156, 72). The framework-dependent window was 980 by 960 at (234, 72). Both bottoms met the work area. At 125%, DPI 120, the work area was 1920 by 1020. Both windows were 1225 by 1020 physical pixels, which is the design width and the work-area height. The self-contained window was at (32, 0) and the framework-dependent window was at (192, 0). At 150%, DPI 144, the work area was again 1920 by 1008. Both windows were 1470 by 1008 at (38, 0). That height is the work area. 1470 by 1008 physical pixels is 980 by 672 device-independent pixels, so the design height of 960 was clamped and the design width was kept. On every one of these six runs the status text and the request counters were inside the work area, no operation button was outside it, no focused element was offscreen, and tab reached the six enabled buttons. Cancel and Start were disabled while the endpoint was listening, so they were not tab stops. Stop then reported `Test client endpoint stopped.`, Start was enabled, and the next start reported listening. Maximize kept the status text inside the work area. Restore returned the same rectangle and kept the status text inside it. There was no User Account Control prompt. `verify --repeat 2` exited 0 and the activity count was 8. At 100% and 125% both vertically scrollable panes moved. At 150% the request-activity pane moved from 0 to about 1.9 percent. The inventory pane stayed at 0 percent while the measured inventory and profile fields remained inside the work area. The same corrected packages repeated the checklist at 100%: both exited 0 with eight PASS lines, mismatch exited 1 with eight FAIL lines, reload exited 0, and close exited 2.

LogPixels was set back to 96 after that 150% retest, and LabTester was signed out. The next sign-in used 100%.

The final packages were tested on the same guest after the activity header moved into its scroll viewer. The guest has one physical disk. Three synthetic disks, the stale-inventory line, and a populated request list were covered by the layout test, not by extra guest disks. At 100%, DPI 96, the work area was 1920 by 1032. The self-contained window was 980 by 960 at (26, 26). The framework-dependent window was 980 by 960 at (208, 72). Inventory and profile scroll panes were 266 physical pixels high, and the activity pane was 146. The masked disk serial was the text Hidden and scrolled into the inventory pane. All 8 request rows scrolled into the activity pane. At 125%, DPI 120, the work area was 1920 by 1020. Both windows were 1225 by 1020. The self-contained window was at (224, 0). Inventory and profile panes were 154 physical pixels high, about 123 device-independent pixels, and the activity pane was 182 physical pixels, about 146 device-independent pixels. The masked serial and all 8 request rows scrolled into those panes. The first self-contained 125% log stopped after the keyboard pass and did not record stop or maximize. A later lifecycle-only run of the same extracted self-contained package, without repeating the pane measurements, recorded DPI 120, work area 1920 by 1020, the same window 1225 by 1020 at (224, 0), Stop, Start enabled, a second start listening, maximize with the status text inside the work area, and restore of that rectangle with the status text inside it. The framework-dependent 125% run had already recorded Stop, an enabled Start, maximize, and restore inside the work area. At 150%, DPI 144, the work area was 1920 by 1008. Both windows were 1470 by 1008. The self-contained window was at (38, 0) and the framework-dependent window was at (152, 0). Inventory and profile panes were 71 physical pixels high, about 47 device-independent pixels, and the activity pane was 219 physical pixels, about 146 device-independent pixels. The masked serial and all 8 request rows scrolled into those panes. Both 150% runs recorded Stop, an enabled Start, maximize, and restore with the status text inside the work area. No focused element was offscreen. `verify --repeat 2` exited 0 and the activity count was 8 on every completed populated run.

The final packages repeated the checklist at 100% for both layouts. There was no User Account Control prompt. Ready, Valid synthetic profile, Synthetic profile saved., and Test client endpoint is listening. were recorded. Verify exited 0 with received 8, successful 8, and rejected 0. Mismatch exited 1. Reload exited 0. After the window closed, verify exited 2.

LogPixels was set back to 96 after the final 150% run, and LabTester was signed out. The next sign-in used 100%. After the self-contained 125% lifecycle completion, LogPixels was set to 96 again and LabTester was signed out. Snapshot clean-baseline was not deleted or merged. No tag and no release were created.

Before the first launch, as LabTester, the product UUID was non-empty, the baseboard serial was non-empty, and the physical disk count was 1. After the last check those three facts were the same. The identifier strings were not written. The temporary profile file was absent at the end. Both packages were unzipped folders. With the guest network link disabled, neither `App.exe` nor `HardwareIdentityLab.TestClient.exe` had a non-loopback TCP endpoint, and verify exited 0. The link was turned back on.

Unexpected listener loss has no public command. The controlled mechanism is `InterruptListenerForTests` on the view model, which drops the listening pipes. `UnexpectedListenerStopIsVisibleAndAStoppedEndpointCannotUpdateTheNextOne` and `ListenerLossDuringStartupDoesNotStayListening` call it. The published guest packages do not expose that method, and no diagnostic command was added. The guest rows stay UNEXECUTED. The development-machine tests are not that guest check.

After the window-fit correction and before the inventory row change, `scripts/Verify.ps1` on the development machine exited 0 with 0 warnings and 0 errors. Core.Tests passed 24, Inventory.Tests passed 19, Channel.Tests passed 18, TestClient.Tests passed 6, and App.Tests passed 54. The previous 114 tests still pass. That run is not a clean-machine result. The later run that includes the inventory viewport test is recorded in `PROGRESS.md`. No tag, release, or certificate was created. Snapshot clean-baseline, UUID 31358b8c-e852-46db-b8a5-cf38e77c4114, was not deleted or merged.

## This host

The procedure was prepared on the development machine. That machine is Microsoft Windows 11 Home, version 10.0.26300, 64-bit. Its current session is `banana\berni` at Medium Mandatory Level, with the Administrators group deny-only. The .NET SDK 10.0.404 and Microsoft.WindowsDesktop.App 10.0.15 are installed. `WindowsSandbox.exe` is not present. Windows Sandbox component packages exist in the component store, and the feature was not enabled. The Hyper-V PowerShell module, VMware, and an installed WSL distribution were not available. No separate physical machine was provided.

The host has 31.7 GB of RAM, about 16 GB free at measurement, an Intel Core i7-14700K with 20 cores and 28 logical processors, and about 579 GB free on C:. Virtualization-based security is running, so VirtualBox uses the Windows hypervisor. Host security features were not disabled. Oracle VirtualBox 7.2.22 build 175245 is installed. The installer downloaded from `download.virtualbox.org` matches SHA-256 `afd0ff1656cbe04ed88ce619594ae021419d97cce89fa9bdc443e9a963f1713f` and has a valid Oracle America, Inc. Authenticode signature. The Windows 11 Enterprise 26H2 x64 English (United States) evaluation ISO was downloaded from Microsoft's `software-static.download.prss.microsoft.com` host. It is 8225329152 bytes and matches the SHA-256 published in Microsoft KB 5130867: `BC3F24086EBADC94489066B5AD78089E2CF5C3491E90E790BB81A2B199C10E38`.

The guest is named HardwareIdentityLab-Validation. It has 6144 MB of RAM, 4 virtual CPUs, an 80 GB dynamically allocated VDI, EFI64 firmware, a virtual TPM 2.0, UEFI Secure Boot, and a virtual HPET. The HPET was enabled after the first setup boot recorded `HAL_INITIALIZATION_FAILED` (bugcheck 0x5C). The installed system is Windows 11 Enterprise Evaluation, computer name hil-lab, build 26100.ge_release.240331-1435. LabTester is a standard local user. LabAdmin was used only to install the Desktop Runtime. Guest Additions 7.2.22 are installed on the differencing disk. Snapshot clean-baseline, UUID 31358b8c-e852-46db-b8a5-cf38e77c4114, is the disk under that differencing disk and was not deleted or merged. Host security features were not disabled. VirtualBox uses the Windows hypervisor because virtualization-based security owns VT-x.
