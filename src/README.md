# Source
Core owns synthetic profiles, masking, and the in-process cooperating test client. Inventory owns read-only WMI access for the machine and every physical disk. Channel owns the local synthetic pipe. The WPF App binds MainWindow to MainWindowViewModel. HardwareIdentityLab.TestClient is the separate console executable. All of these projects are in HardwareIdentityLab.sln.
