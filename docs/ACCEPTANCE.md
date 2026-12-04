# Local acceptance checklist
Run without elevation. Do not upload hardware identifiers.

1. Run scripts/Verify.ps1 and record actual exit status and test count.
2. Launch the Release app. Verify startup, resizing, keyboard navigation and shutdown.
3. Read inventory. Missing WMI values must be handled without crashing. Do not record raw identifiers in reports.
4. Generate a lab profile, run the cooperating client twice and verify identical results. Generate another and verify it differs.
5. Save and reload a synthetic profile. Verify equality. Cancel both dialogs and confirm no changes.
6. Attempt to load malformed JSON, an oversized file and a non-synthetic profile. Confirm a readable error and preservation of the previously selected profile.
7. Confirm inventory reads do not change the selected synthetic profile. Confirm simulation is only an in-process provider and does not affect unrelated applications.
8. Run scripts/Publish.ps1 and launch the published app on a compatible Windows system.
9. Record failures, fixes, test results and remaining limitations in PROGRESS.md. Do not claim unexecuted checks passed.

Stop and request approval before installing dependencies or making changes outside the workspace. Never add privileged drivers, hooks, firmware changes or third-party process modification.
