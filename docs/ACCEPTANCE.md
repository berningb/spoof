# Local acceptance checklist

Run without elevation. Do not upload or record hardware identifiers. Fixture tests are not live hardware verification.

1. Run scripts/Verify.ps1 from a clean checkout and record the exit status and test count.
2. Build HardwareIdentityLab.sln in Release and confirm 0 warnings.
3. Launch each published executable. Verify startup, resize, a smaller window, keyboard focus, scrolling when the inventory does not fit, and shutdown. Include shutdown during an inventory read.
4. Read inventory. Confirm masked identifier fields and that the disk enumeration sentence distinguishes a result from an unavailable query. Do not record raw identifiers.
5. Generate a lab profile, save it, reload it, and run the cooperating client. Cancel both file dialogs. Reject malformed JSON, an oversized file, and a non-synthetic profile. Confirm the previous profile remains selected.
6. Confirm a different generated or loaded profile clears the previous test-client result, and a failed load or cancelled dialog does not.
7. Exercise Cancel when the inventory read is still active. If the query finishes first, record that outcome. Do not describe fixture cancellation tests as a live WMI interruption.
8. Run scripts/Publish.ps1. Confirm both zip names, sizes, SHA-256 checksums, product version 1.0.0-rc.2 on both executables, and an unsigned authenticode status. The 1.0.0-rc.1 checksums and checklist stay in docs/RELEASE-CANDIDATE.md.
9. Record the dependency vulnerability command. Record the guest result from `docs/INDEPENDENT-VALIDATION.md`. A fresh directory on the development machine does not satisfy that procedure. The 150% window-fit failure was corrected and retested. Unexpected listener loss while the window stays open is still unexecuted.
10. Record failures and limitations in PROGRESS.md. Do not claim unexecuted checks passed.
11. For the separate test client, start the endpoint only after a synthetic profile is selected, run HardwareIdentityLab.TestClient.exe verify against a profile file you saved, repeat it after an inventory read, and run it again after the window closes. Confirm exit codes 0, then 0, then 2. Compare disk count and identifier presence before and after without recording identifier values. The independent 10-step checklist against the published framework-dependent App.exe passed 10/10 after commit 0bae246: launch Ready, generate, save, start the endpoint, verify --repeat 2 with 8 PASS lines, activity received 8 successful 8 rejected 0, a different profile fails against the original file, reload passes, and close then fails to connect. That run did not include the self-contained layout. Milestone 9, later committed as f7c8186, repeated the 10 steps on both published layouts. Milestone 9.1, commit 80f49a5, repeated them again on both published layouts.

Stop before installing dependencies, signing binaries, tagging a release, or changing the license.
