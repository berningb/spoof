# Progress
- Authored Core, Inventory, WPF App, unit test source and build/test/publish scripts.
- Local Git is initialized. The remote is https://github.com/berningb/spoof.git. Build outputs, saved profiles, secrets, and raw inventory are not tracked.
- Release build of src/App/App.csproj succeeded with 0 warnings and 0 errors on .NET SDK 10.0.404.
- Current Release tests: Core.Tests 24 passed, Inventory.Tests 19 passed, and App.Tests 31 passed, with 0 failed and 0 skipped. The functional baseline section records the earlier Core.Tests run of 13. Milestone 2 recorded Core.Tests 16 and Inventory.Tests 11. Milestone 4 recorded Core.Tests 22 and App.Tests 19. Milestone 5 recorded Inventory.Tests 15 and App.Tests 22.
- Pending: solution file. Cooperative inventory cancellation and side-by-side presentation are in place. The Synthetic flag decides whether an identifier is shown. A LAB prefix alone does not.
- No raw hardware identifiers were recorded.

## Functional baseline
Verified locally on Windows NT 10.0.26300.0 x64 with .NET SDK 10.0.404. Hardware identifier values are omitted.

- Release start, render, resize from 1100x760 to 700x460, keyboard focus through the five buttons, and responsiveness: pass. Clean close of the Release process exited 0.
- Live inventory completed twice with status "Read-only inventory; selected lab profile unchanged." Device, board, and disk fields were present. The Unavailable branch was not observed. No inventory failure was injected.
- Synthetic generation, validation, distinct second profile, stable cooperating client, and inventory leaving the selected profile unchanged: pass.
- Save As of a synthetic profile passed. Status was "Synthetic profile saved." and the temp file was created. A later keyboard pass reloaded that profile, cancelled save and load, and rejected malformed, oversized, and non-synthetic files while keeping the previous profile.
- scripts/Publish.ps1 exited 0. The published executable started, generated a valid synthetic profile, and returned the same cooperating-client result twice. A later pass repeated inventory, save, and reload on the published executable with the same results. No identifier values were recorded.
- scripts/Verify.ps1 later exited 0. Release build had 0 warnings and 0 errors. Core.Tests passed 13, failed 0, skipped 0. Application source was unchanged. Temporary synthetic profile files were removed.
- No unhandled exception dialog was observed on the exercised paths. No application source was changed for this baseline.

## Milestone 2: Inventory reliability and privacy
- WMI reads go through IWmiQuery. WindowsInventory turns empty, missing, null, and blank values, plus ManagementException and UnauthorizedAccessException, into "Unavailable" without changing the production queries.
- Inventory.Tests passed 11. Core.Tests passed 16, including masking. Release build had 0 warnings and 0 errors.
- The output pane shows "Hidden" for real inventory values. Unavailable stays visible. Milestone 2 left a LAB prefix visible even when Synthetic was false. Milestone 3 removed that exemption. The stored inventory values are not modified. Inventory failures show "Inventory read failed." and do not include the exception text.
- Release and published UI checks passed for masked inventory, unchanged synthetic profile, generate, save, reload, cancel, rejection, and the cooperating test client.
- scripts/Publish.ps1 exited 0. Live WMI exceptions other than the two handled types are not unit-tested.

## Milestone 3: MVVM and separation of responsibilities
- MainWindow binds its five buttons, status text, and output text to MainWindowViewModel. The code-behind only constructs WindowsInventory, ProfileGenerator, ProfileStore, WpfFileDialogService, and InProcessTestClient.
- Profile generation, persistence, dialogs, and the cooperating client are injectable. Production implementations call the existing Core and WPF types. View model tests use fakes and synthetic fixtures only.
- Inventory still runs through Task.Run. While one command is in progress, the others cannot change status, output, or the selected profile. No cancellation infrastructure was added.
- Save and load keep the messages "Malformed profile JSON", "Invalid lab profile", and "Profile exceeds size limit". Any other failure uses "Synthetic profile could not be saved." or "Synthetic profile could not be loaded." and does not show the exception text.
- Failed loads and cancelled dialogs leave the view model's selected profile in place. Inventory does not replace it.
- scripts/Verify.ps1 exited 0. Release build had 0 warnings and 0 errors. Core.Tests passed 16, Inventory.Tests passed 11, and App.Tests passed 19.
- Release and published UI checks passed for synthetic visibility, save, reload, the cooperating client, save and load cancellation, malformed, oversized, and non-synthetic rejection, masked inventory, and preservation of the selected profile. Published inventory values were only Hidden or Unavailable. No identifier values were recorded.
- Live WMI exceptions other than ManagementException and UnauthorizedAccessException are still not unit-tested. The live Unavailable branch was not observed on this machine. Comparison and cancellation remained deferred. Milestone 4 is recorded below.

## Milestone 4: Multiple disk enumeration
- Synthetic profiles stay on Identity, with one DiskId. Existing profile JSON, validation, save, load, and TestClient.Describe are unchanged. Live inventory uses HardwareSnapshot and an ordered PhysicalDisk list. A snapshot is not saved and is not passed to the cooperating client.
- Disk model, size, interface, and serial come from one Win32_DiskDrive row query. Separate property lists are not zipped together. Presentation keeps that row order. Blank values become Unavailable. Milestone 4 represented a failed disk query as one unavailable disk. Milestone 5 replaces that with an unavailable enumeration and an empty disk list.
- InventoryPresentation masks device id, board id, and every disk serial. Model, capacity, and interface stay visible. Capacity byte counts are shown in gibibytes. The five-button layout is unchanged.
- The previous 11 Inventory.Tests asserted a single Identity.DiskId. Those assertions were replaced by 15 HardwareSnapshot tests. Device and board still use the first usable value. Disks are no longer collapsed to one serial. An empty disk query is an empty list. Repeated reads now count 4 single-field reads and 2 row reads. Core.Tests gained a legacy profile test and inventory presentation tests. All 19 App.Tests still pass.
- scripts/Verify.ps1 exited 0. Release build had 0 warnings and 0 errors. Core.Tests passed 22, Inventory.Tests passed 15, and App.Tests passed 19.
- Release and published UI checks passed for synthetic visibility, save, reload, the cooperating client, cancellation, malformed, oversized, and non-synthetic rejection, masked inventory, and preservation of the selected profile. Both executables showed 1 disk entry. Identifier fields were only Hidden or Unavailable. No identifier values were recorded. This machine did not show a live multi-disk list, so that presentation is covered by fixture tests.
- scripts/Publish.ps1 exited 0. Cancellation remained deferred. Milestone 5 is recorded below.

## Milestone 5: Identity comparison interface
- MainWindowViewModel keeps four independent slots: masked inventory, the selected synthetic profile, the last cooperating test-client result, and operation status. Reading inventory does not replace the profile or the client result. Generating or loading a profile does not replace the masked inventory. The view model does not keep HardwareSnapshot or raw serials. The previous Output property was removed, and App.Tests assert the separate properties instead.
- The window shows read-only masked inventory beside the synthetic profile. Inventory lists each physical disk with model, capacity, interface, and a masked serial, and the list scrolls. The profile panel keeps the single-disk contract, shows validation, and states that the profile is available only to the cooperating test client. The five commands and the busy gate are unchanged. There is no identifier matching or substitution. Milestone 6 adds cancellation.
- Disk enumeration status is explicit. A successful query with disks says how many were enumerated. A successful query with none says "No physical disks were found." A ManagementException or UnauthorizedAccessException says "Disk enumeration unavailable." and presents no disk. "Physical disk N" is the current result position only.
- The three Inventory.Tests that expected one fabricated unavailable disk now expect DiskEnumeration Unavailable and an empty list. Core.Tests gained failed-enumeration and position-label tests. App.Tests gained independent presentation, empty and failed enumeration, and inventory-failure preservation coverage. Existing profile JSON and TestClient.Describe are unchanged.
- scripts/Verify.ps1 exited 0. Release build had 0 warnings and 0 errors. Core.Tests passed 24, Inventory.Tests passed 15, and App.Tests passed 22.
- Release and published UI checks passed for resize, keyboard tab order through the five buttons, synthetic generation, save, reload, the cooperating client, save and load cancellation, malformed, oversized, and non-synthetic rejection, masked inventory, and preservation of the selected profile. Both executables showed 1 disk entry. Identifier fields were only Hidden or Unavailable. No identifier values were recorded. This machine did not show a live multi-disk list or a live empty or failed enumeration, so those presentations are covered by fixture tests.
- scripts/Publish.ps1 exited 0. Screenshots in artifacts/milestone5 show the empty state, a synthetic profile, and masked inventory. They are not committed. Milestone 6 is recorded below.

## Milestone 6: Asynchronous operations, cancellation, and presentation consistency
- Inventory reading uses AsyncRelayCommand. Generate, save, load, and the cooperating test client stay synchronous. The view model tracks the active operation and keeps the other commands disabled until it finishes. Cancel is enabled only during an inventory read.
- Cancellation is cooperative. The token is checked before scheduling, between the disk query and the machine queries, between disk rows, and before publication. A cancelled refresh keeps the previous masked inventory, marks it stale, and uses "Inventory read cancelled." A failed refresh uses "Inventory read failed." and the same stale mark. The next successful read clears it. The selected profile stays in place. Generating or successfully loading a different profile clears the test-client result. A failed load or a cancelled dialog does not.
- ManagementObjectSearcher.Get cannot be interrupted. A query already inside Get runs to completion, its snapshot is discarded, and the other commands stay disabled until it returns. Closing the window cancels the token and ignores a later completion. Each read creates one CancellationTokenSource and disposes it when the read finishes.
- The previous 61 tests still pass. Inventory.Tests gained four cancellation tests, and App.Tests gained coverage for completion, cancellation before and during execution, late results, stale inventory, test-client clearing, repeated cancellation, and disposal. Core.Tests stayed at 24.
- scripts/Verify.ps1 exited 0. Release build had 0 warnings and 0 errors. Core.Tests passed 24, Inventory.Tests passed 19, and App.Tests passed 31.
- scripts/Publish.ps1 exited 0.
- Release UI checks passed for resize to 800 by 560 and to 760 by 520, keyboard tab order through the five operations, Cancel disabled while idle, synthetic generation, save, reload, the cooperating client, save and load cancellation, malformed, oversized, and non-synthetic rejection, and masked inventory with the selected profile unchanged. The Release window showed 1 disk entry. A Cancel click on Release lost the race: the query finished and the status stayed "Read-only inventory; selected lab profile unchanged." Closing the Release window while the status was "Reading local inventory..." let the process exit.
- The published executable passed the same inventory, save, reload, cooperating client, and profile-preservation checks, with 1 disk entry. Cancel on that executable was observed. The status became "Inventory read cancelled.", the selected profile stayed, masking still passed, and the disk enumeration sentence still said 1 physical disk. The serial element was not in the automation tree at that instant, so the script did not read it again. No identifier values were recorded.
- Live WMI cannot be paused between queries from the UI. Cancellation during a query and between queries is covered by the fake-query tests. Milestone 7 was not started.

## Static review pass
- Hardened synthetic provider validation, label validation, duplicate-ID rejection and JSON import size/error handling.
- Added tests for malformed and oversized imports, duplicate IDs, blank labels and stable provider reads.
- Added Verify.ps1 and a manual acceptance checklist.
- The authoring environment had no SDK. Compilation and Core.Tests were later run locally, and those results are recorded above.
