# Progress
- Authored Core, Inventory, WPF App, unit test source and build/test/publish scripts.
- Local Git is initialized. The remote is https://github.com/berningb/spoof.git. Build outputs, saved profiles, secrets, and raw inventory are not tracked.
- Release build of src/App/App.csproj succeeded with 0 warnings and 0 errors on .NET SDK 10.0.404.
- Current Release tests: Core.Tests 22 passed, Inventory.Tests 15 passed, and App.Tests 19 passed, with 0 failed and 0 skipped. The functional baseline section records the earlier Core.Tests run of 13. Milestone 2 recorded Core.Tests 16 and Inventory.Tests 11.
- Pending: solution file, comparison UI, and cancellation. MVVM, masked presentation, and multiple-disk inventory are in place. The Synthetic flag decides whether an identifier is shown. A LAB prefix alone does not.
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
- Disk model, size, interface, and serial come from one Win32_DiskDrive row query. Separate property lists are not zipped together. Presentation keeps that row order. Blank values become Unavailable. A failed disk query becomes one unavailable disk, which is distinct from a query that returns no disks.
- InventoryPresentation masks device id, board id, and every disk serial. Model, capacity, and interface stay visible. Capacity byte counts are shown in gibibytes. The five-button layout is unchanged.
- The previous 11 Inventory.Tests asserted a single Identity.DiskId. Those assertions were replaced by 15 HardwareSnapshot tests. Device and board still use the first usable value. Disks are no longer collapsed to one serial. An empty disk query is an empty list. Repeated reads now count 4 single-field reads and 2 row reads. Core.Tests gained a legacy profile test and inventory presentation tests. All 19 App.Tests still pass.
- scripts/Verify.ps1 exited 0. Release build had 0 warnings and 0 errors. Core.Tests passed 22, Inventory.Tests passed 15, and App.Tests passed 19.
- Release and published UI checks passed for synthetic visibility, save, reload, the cooperating client, cancellation, malformed, oversized, and non-synthetic rejection, masked inventory, and preservation of the selected profile. Both executables showed 1 disk entry. Identifier fields were only Hidden or Unavailable. No identifier values were recorded. This machine did not show a live multi-disk list, so that presentation is covered by fixture tests.
- scripts/Publish.ps1 exited 0. Comparison and cancellation remain deferred. Milestone 5 was not started.

## Static review pass
- Hardened synthetic provider validation, label validation, duplicate-ID rejection and JSON import size/error handling.
- Added tests for malformed and oversized imports, duplicate IDs, blank labels and stable provider reads.
- Added Verify.ps1 and a manual acceptance checklist.
- The authoring environment had no SDK. Compilation and Core.Tests were later run locally, and those results are recorded above.
