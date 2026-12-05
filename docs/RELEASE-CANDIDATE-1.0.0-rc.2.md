# Proposed release candidate 1.0.0-rc.2

Baseline: d197effd8a9afe065192812c9991bd9631dd957a. These edits are uncommitted for review. This is not a Git tag and it is not a GitHub release. No certificate was purchased. No project license was selected.

The functional behavior is frozen. This candidate adds the version, the end-user guide, the dependency notices, and the package contents described here. The corrections validated through Milestone 10.2 are in the baseline.

## Historical records

`docs/RELEASE-CANDIDATE.md` remains the 1.0.0-rc.1 checklist. Its checksums stay framework-dependent zip 243554 bytes, SHA-256 8123a496eeca3e54002754a8792d9bd7f6f57e76d14681529af625c2867be9a1, and self-contained zip 63293235 bytes, SHA-256 f6af461136acf01ff47c379af61bf715e96bf935dd9a805dce0d1a8b117d1eab.

`docs/INDEPENDENT-VALIDATION.md` remains the 1.0.0-rc.1 guest record, including the Milestone 10.1 table, the final 10.2 table, and the 150% failure from before the window fit. Those checksums were not replaced.

## Repository audit

`main` matched `origin/main` at d197effd8a9afe065192812c9991bd9631dd957a and the working tree was clean before these edits. `scripts/Verify.ps1` then passed 24, 19, 18, 6, and 60 tests, 127 in total, with 0 warnings and 0 errors. The same counts passed again after the version change.

`dotnet list package --vulnerable --include-transitive` reported no vulnerable packages for any project. The direct shipped dependency is `System.Management` 10.0.0, with transitive `System.CodeDom` 10.0.0. Test-only packages are `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, and `xunit.runner.visualstudio` 3.1.1, plus their transitive test packages. None of the test packages are in the zips.

Tracked files are source, tests, scripts, and documentation. `.gitignore` excludes build output, published packages, profiles, and secret material. The tracked tests use fixture strings such as `fixture-wmi-secret`. Those strings are not credentials or hardware identifiers. No password, key, raw inventory, or diagnostic log is tracked.

## Package results

Both packages are win-x64. Product version is 1.0.0-rc.2 on `App.exe` and `HardwareIdentityLab.TestClient.exe`. File version is 1.0.0.0 on both, because a prerelease label cannot be stored in the four-part file version. Authenticode status is NotSigned for both executables in both packages. The packages do not claim SmartScreen trust.

Debug symbol files are omitted. `deps.json` and `runtimeconfig.json` remain because the executables need them. Each zip contains `PACKAGE.txt`, `USER-GUIDE.md`, and `THIRD-PARTY-NOTICES.md`. The self-contained zip also contains `dotnet-library-license.txt` and `windowsdesktop-license.txt`. `SHA256SUMS.txt` is written next to the zips and is not inside them.

| Package | Zip bytes | Folder bytes | SHA-256 |
| --- | ---: | ---: | --- |
| HardwareIdentityLab-1.0.0-rc.2-win-x64-framework-dependent.zip | 317943 | 785927 | 45bd869ea4e932ccecac97a13de1274db941e3f230059734a279d69aaa932650 |
| HardwareIdentityLab-1.0.0-rc.2-win-x64-self-contained.zip | 63374272 | 147057396 | 723dc75c53e57ef4a59e7085c63939e60a07cf9bdaa84ef693a895991b26453d |

Normal operation does not require administrator privileges. The framework-dependent package requires the .NET 10 Windows Desktop Runtime for win-x64. The self-contained package includes its runtime and is not trimmed.

## Dependency licenses

`System.Management` and `System.CodeDom` are MIT. The MIT notice is in `THIRD-PARTY-NOTICES.md`, which is inside both zips. `System.Management.dll` is in both packages. `System.CodeDom.dll` is in the self-contained package. The framework-dependent package uses `System.CodeDom` from the installed runtime.

The self-contained package copies `C:\Program Files\dotnet\LICENSE.txt` from SDK 10.0.404 as `dotnet-library-license.txt`. That file is the Microsoft .NET Library license, a proprietary license. Its distributable-code section permits copying the runtime object code into a program only if all four of these are met: the program adds significant primary functionality; distributors and external end users agree to terms that protect the runtime at least as much as that license; the program displays a valid copyright notice; and the distributor indemnifies Microsoft for claims related to distribution or use. The same section forbids altering runtime notices, using Microsoft trademarks to imply endorsement, shipping the runtime in a malicious program, and placing the runtime source under a license that requires source disclosure or a right to modify it. No project copyright notice and no downstream terms have been selected. Those are distribution decisions, and they are not the same thing as choosing an open-source license for this project.

The Windows Desktop SDK component is MIT. `windowsdesktop-license.txt` in the self-contained package is that full notice. MIT requires its own copyright and permission text to stay with the component. It does not require this project to adopt MIT, and it does not require a separate project copyright notice.

No project license was selected.

Test packages stay on the development machine. xUnit components are Apache-2.0. `Newtonsoft.Json` 13.0.3 and the Microsoft test packages are MIT.

## Signing options

This candidate stays unsigned. No certificate or signing service was purchased.

- Azure Artifact Signing, formerly Trusted Signing. Microsoft lists Basic at $9.99 per account each month for 5,000 signatures, and Premium at $99.99 per account each month for 100,000 signatures. Extra signatures are $0.005. Billing starts when the account is created and is not prorated. A free, trial, or sponsored Azure subscription cannot create the account. A paid Azure subscription is required. Source: Microsoft Azure Artifact Signing pricing and the SKU article, checked with this review.
- Commercial Organization Validation code signing. Public one-year list prices seen for this review ranged from about $129 before required hardware key storage to about $996, depending on the vendor and whether a token or cloud key is included. Extended Validation one-year list prices ranged from about $349 before key storage to about $1,272. Since June 2023 the private key must be held in certified hardware or a compliant cloud service. These are vendor list prices, not a quote.
- Extended Validation does not make SmartScreen treat a new file as known on the first download. Sectigo's current product page says that since 2024 Microsoft no longer gives EV-signed files instant SmartScreen reputation, and that both OV and EV reputation build over time. This review did not buy either kind.

An unsigned executable has no publisher identity and no integrity signature. Windows can show SmartScreen or an unknown-publisher warning. A user can still choose to run the file. That choice does not make the file signed, and it does not mean SmartScreen trusts it. A signature would show who signed the file and whether it changed after signing. It would not by itself prove the program is safe.

## Guest validation

Both packages were copied to the existing validation VM and the guest recomputed the same SHA-256 values and zip sizes. LabTester is a standard user: Medium Mandatory Level, and the Administrators group is absent. Neither checklist showed a User Account Control prompt.

Both packages reached Ready, Valid synthetic profile, Synthetic profile saved., and Test client endpoint is listening. Verify exited 0 with received 8, successful 8, and rejected 0. A different profile against the saved file exited 1. Reload exited 0. After the window closed, verify exited 2. Product version was 1.0.0-rc.2 and file version was 1.0.0.0 on both executables in both packages. Authenticode status was NotSigned.

The 100%, 125%, and 150% layout measurements from Milestone 10.2 were not repeated. `MainWindow.xaml` and the window-fit code are unchanged, so those results still describe the layout. This guest run confirms that the version and packaging changes still complete the acceptance checklist. Snapshot clean-baseline, UUID 31358b8c-e852-46db-b8a5-cf38e77c4114, was not deleted or merged.

## Remaining limitations

- The packages are unsigned, and SmartScreen does not treat them as signed or trusted.
- No project license, copyright notice, or downstream terms have been approved. Public redistribution of the self-contained runtime still needs the four Microsoft .NET Library conditions, including a copyright notice on the program and terms that protect the runtime at least as much as that license.
- The guest has one display. A Windows multi-monitor DPI transition was not run.
- Unexpected listener loss remains UNEXECUTED in the published guest.
- Physical hardware diversity was not tested. The guest is one virtual machine.
- The candidate is not tagged.
