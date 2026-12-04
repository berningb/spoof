# Architecture

App references Core and Inventory. Inventory references Core. The WPF window binds to MainWindowViewModel. The view model depends on inventory reading, profile generation, profile storage, file dialogs, and the in-process test client. Production code uses WindowsInventory, the Core profile methods, WPF file dialogs, and TestClient. Automated tests use fakes and synthetic fixtures.

## Identity and inventory models

Synthetic profiles and live inventory use separate models.

Identity remains the synthetic profile: Label, DeviceId, BoardId, DiskId, and Synthetic. Saved profile JSON keeps that shape, so existing files still load. Profiles.Valid, Profiles.Save, Profiles.Load, SyntheticProvider, and TestClient.Describe stay on that contract. The cooperating client still receives one synthetic device id, board id, and disk id.

HardwareSnapshot is the read-only inventory result returned by the inventory service. It carries the machine label, the raw device id, the raw board id, the disk enumeration result, and an ordered list of PhysicalDisk values. Each PhysicalDisk carries the model, the raw WMI size, the interface type, and the serial taken from the same WMI object. A snapshot is not saved as a profile and is not passed to TestClient. The view model does not keep the snapshot. It keeps the masked PresentedInventory, the selected synthetic Identity, and the last cooperating test-client text as separate state.

## Disk reads

IWmiQuery.Read still returns one property across instances for the computer-product UUID and the baseboard serial. The first non-blank value remains the device or board value. Disk enumeration uses IWmiQuery.ReadRows. That method returns one dictionary per Win32_DiskDrive object, and every requested property is taken from that object before the next object is read. Disk rows are not built by combining separate property lists.

The current result keeps the row order from that single enumeration. That position is only a display label for the current result. It is not a persistent disk identity and it is not used to match or replace hardware. Blank and missing values on a returned disk become Unavailable when the snapshot is built. A disk query that throws ManagementException or UnauthorizedAccessException sets DiskEnumeration to Unavailable and returns no disks. A successful query that returns no rows stays Succeeded with an empty list. Any other exception still fails the inventory read and leaves the previous presentation in place. Masking happens before the view model stores inventory text.

## Presentation

The window shows hardware inventory and the synthetic profile side by side, with the cooperating test-client result in its own area. InventoryPresentation.Present masks device id, board id, and every disk serial. Model, capacity, and interface type stay visible. Capacity values that are byte counts are shown in gibibytes. Hidden and Unavailable remain distinct. The inventory list scrolls. The synthetic panel shows the one saved disk id, its validation state, and states that the profile is available only to the cooperating test client. Reading inventory does not replace the profile or the test-client result. Generating or loading a profile does not replace the masked inventory. Generating or successfully loading a different profile clears the previous test-client result. A failed load or a cancelled file dialog leaves that result in place. A failed or cancelled refresh keeps the previous masked inventory and marks it stale. The next successful read clears that mark. There is no identifier matching or substitution.

## Asynchronous commands and cancellation

AsyncRelayCommand is used for inventory reading. Generate, save, load, and the cooperating test client stay on RelayCommand. Those operations do not query inventory, so they are not wrapped in another task. The view model records the active operation. While one operation is active, the other commands cannot start. Cancel is enabled only while an inventory read is running, and it disables itself once cancellation is requested or the result has already been published.

Each inventory read creates one CancellationTokenSource and disposes it when that read finishes. The token is checked before the read is scheduled, between the disk query and the machine-identifier queries, between disk rows, and again before a snapshot is copied into presentation state. A cancelled read, a disposed view model, and a result that arrives after cancellation do not publish. Closing the window cancels the active token and ignores a later completion. Repeated reads do not retain earlier sources.

ManagementObjectSearcher.Get does not take a cancellation token. A query that has already entered Get runs to completion on the background thread. Cancellation does not abort it. The other commands stay disabled until that call returns, and the snapshot it returns is discarded. "Inventory read cancelled." is a different status from "Inventory read failed." Neither status includes exception text or hardware identifiers.

No system state changes are required.

## Release layout

`HardwareIdentityLab.sln` builds Core, Inventory, App, and the three test projects. App references Core and Inventory. Inventory references Core and System.Management 10.0.0. The test projects reference xUnit 2.9.3, the Visual Studio test runner 3.1.1, and the test SDK 17.14.1. `Directory.Build.props` sets version 1.0.0-rc.1.

`scripts/Publish.ps1` produces a framework-dependent win-x64 folder and an untrimmed self-contained win-x64 folder. Each folder is zipped. The executables are not signed. Published files stay under `artifacts` and are not committed.

## Privacy path

`SystemWmiQuery` returns raw WMI strings. `WindowsInventory` normalizes blanks to Unavailable and returns a `HardwareSnapshot`. That snapshot is not saved and is not passed to `TestClient`. `InventoryPresentation.Present` masks device id, board id, and disk serials before `MainWindowViewModel` stores them. Profile load accepts only a validated synthetic `Identity`. Profile failures shown in the window are the known validation sentences or a fixed save/load sentence. The view model does not copy unexpected exception text into status, inventory, or the test-client result.
