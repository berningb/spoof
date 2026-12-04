# Tests
Core.Tests, Inventory.Tests, Channel.Tests, TestClient.Tests, and App.Tests are xUnit projects in HardwareIdentityLab.sln. Use synthetic fixtures and fakes rather than live hardware identifiers or file dialogs. TestClient.Tests launches HardwareIdentityLab.TestClient.exe as a separate process. A passing test run is not live hardware verification.
