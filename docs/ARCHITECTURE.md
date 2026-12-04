# Architecture

App references Core and Inventory. Inventory references Core. The WPF window binds to MainWindowViewModel. The view model depends on inventory reading, profile generation, profile storage, file dialogs, and the in-process test client. Production code uses WindowsInventory, the Core profile methods, WPF file dialogs, and TestClient. Automated tests use fakes and synthetic fixtures.

## Identity and inventory models

Synthetic profiles and live inventory use separate models.

Identity remains the synthetic profile: Label, DeviceId, BoardId, DiskId, and Synthetic. Saved profile JSON keeps that shape, so existing files still load. Profiles.Valid, Profiles.Save, Profiles.Load, SyntheticProvider, and TestClient.Describe stay on that contract. The cooperating client still receives one synthetic device id, board id, and disk id.

HardwareSnapshot is the read-only inventory result. It carries the machine label, the raw device id, the raw board id, and an ordered list of PhysicalDisk values. Each PhysicalDisk carries the model, the raw WMI size, the interface type, and the serial taken from the same WMI object. A snapshot is not saved as a profile and is not passed to TestClient.

## Disk reads

IWmiQuery.Read still returns one property across instances for the computer-product UUID and the baseboard serial. The first non-blank value remains the device or board value. Disk enumeration uses IWmiQuery.ReadRows. That method returns one dictionary per Win32_DiskDrive object, and every requested property is taken from that object before the next object is read. Disk rows are not built by combining separate property lists.

Presentation keeps the row order from that single enumeration, so the same result set has a stable order. Blank and missing values become Unavailable when the snapshot is built. A disk query that throws ManagementException or UnauthorizedAccessException becomes one disk whose fields are Unavailable. That result is distinct from a successful query that returns no disks. Any other exception still fails the inventory read. The in-memory snapshot keeps raw identifier values. Masking happens only in presentation.

## Presentation

IdentityPresentation formats synthetic profiles in full. InventoryPresentation formats a HardwareSnapshot. Device id, board id, and every disk serial pass through IdentityPresentation.Mask. Model, capacity, and interface type stay visible. Capacity values that are byte counts are shown in gibibytes. Hidden and Unavailable remain distinct. The output is indented JSON with one object per disk, and the text box scrolls when the list is long. The five-button layout is unchanged.

No system state changes are required.
