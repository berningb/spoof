# Release candidate 1.0.0-rc.1

Starting commit: 2ba5921. Do not create a Git tag or a GitHub release until that is explicitly approved. The candidate changes stay uncommitted until review.

## Checklist

- [x] `main` matches `origin/main` at 2ba5921 before the candidate edits.
- [x] `scripts/Verify.ps1` passes on that commit before the edits. Result: 24, 19, and 31 tests, 0 warnings.
- [x] `HardwareIdentityLab.sln` builds in Release with 0 warnings.
- [x] The existing 74 tests pass. No new tests were added because the review found no missing behavior coverage.
- [x] `dotnet list package --vulnerable --include-transitive` reported no vulnerable packages.
- [x] Framework-dependent and self-contained win-x64 zips exist, with SHA-256 checksums in `artifacts/release/SHA256SUMS.txt`.
- [x] Both executables report Authenticode status NotSigned. The docs do not call them signed.
- [x] Product version on `App.exe` is 1.0.0-rc.1.
- [x] UI checks passed for both published executables. No hardware identifier values were recorded.
- [x] Clean-machine verification was recorded as unavailable. A fresh directory copy on this development machine passed Verify.ps1.
- [x] README, PROGRESS, architecture, requirements, handoff, changelog, and this checklist describe the same candidate.
- [x] No license file was added or changed.

## Package results

| Package | Zip bytes | Folder bytes | SHA-256 |
| --- | ---: | ---: | --- |
| HardwareIdentityLab-1.0.0-rc.1-win-x64-framework-dependent.zip | 243554 | 595981 | 8123a496eeca3e54002754a8792d9bd7f6f57e76d14681529af625c2867be9a1 |
| HardwareIdentityLab-1.0.0-rc.1-win-x64-self-contained.zip | 63293235 | 146829178 | f6af461136acf01ff47c379af61bf715e96bf935dd9a805dce0d1a8b117d1eab |

## Remaining gates before a final 1.0.0

- Digital signing is not done.
- The later guest run is recorded in `docs/INDEPENDENT-VALIDATION.md`. The 150% window-fit failure was corrected in a later unpublished package and retested. The checksums in this file are the earlier candidate packages.
- The candidate is not tagged.
