# Progress
- Authored Core, Inventory, WPF App, unit test source and build/test/publish scripts.
- Local Git is initialized. The remote is https://github.com/berningb/spoof.git. Build outputs, saved profiles, secrets, and raw inventory are not tracked.
- Release build of src/App/App.csproj succeeded with 0 warnings and 0 errors on .NET SDK 10.0.404.
- Core.Tests Release run passed: 13 passed, 0 failed, 0 skipped.
- Pending: solution file, MVVM refactor, comparison UI, multiple disks, and cancellation. Masked inventory presentation is now in place.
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
- The output pane shows "Hidden" for real inventory values and leaves LAB identifiers visible. Unavailable stays visible. The stored inventory values are not modified. Inventory failures show "Inventory read failed." and do not include the exception text.
- Release and published UI checks passed for masked inventory, unchanged synthetic profile, generate, save, reload, cancel, rejection, and the cooperating test client.
- scripts/Publish.ps1 exited 0. Live WMI exceptions other than the two handled types are not unit-tested. Milestone 3 was not started.

## Static review pass
- Hardened synthetic provider validation, label validation, duplicate-ID rejection and JSON import size/error handling.
- Added tests for malformed and oversized imports, duplicate IDs, blank labels and stable provider reads.
- Added Verify.ps1 and a manual acceptance checklist.
- The authoring environment had no SDK. Compilation and Core.Tests were later run locally, and those results are recorded above.
