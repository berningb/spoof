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

The window shows hardware inventory and the synthetic profile side by side, with the cooperating test-client result in its own area. InventoryPresentation.Present masks device id, board id, and every disk serial. Model, capacity, and interface type stay visible. Capacity values that are byte counts are shown in gibibytes. Hidden and Unavailable remain distinct. The inventory list scrolls. The synthetic panel shows the one saved disk id, its validation state, and states that the profile is available only to the cooperating test client. Reading inventory does not replace the profile or the test-client result. Generating or loading a profile does not replace the masked inventory. The five commands, the busy gate, and the profile file contract are unchanged. There is no identifier matching or substitution.

No system state changes are required.
