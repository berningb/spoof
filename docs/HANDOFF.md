# Handoff

Read AGENTS.md, README.md, PROGRESS.md, CHANGELOG.md, and docs/RELEASE-CANDIDATE.md before changing the tree. Milestones 1 through 7 are committed through 92d1bc6. Milestone 8, the separate test client and local synthetic endpoint, is commit 0bae246. Milestone 9, the source-review corrections, is commit f7c8186. Milestone 9.1, endpoint lifecycle and UI responsiveness, is commit 80f49a5.

Do not add identifier matching or system-modification behavior. Do not create a Git tag or a GitHub release until that is explicitly approved. Do not add or change a license without approval. Ask before installing dependencies or changing files outside the workspace.

The solution is HardwareIdentityLab.sln. Verification is scripts/Verify.ps1. Packaging is scripts/Publish.ps1. Inventory remains read-only. The in-process test client remains. The named-pipe endpoint serves only a validated synthetic profile, and only after the operator starts it. An in-flight WMI query still runs to completion after Cancel.

The guest results are in `docs/INDEPENDENT-VALIDATION.md`. Development-machine results are not that guest run. The checksums in `docs/RELEASE-CANDIDATE.md` are the historical candidate. The latest validated package checksums are the final package table in the validation report. The earlier table in that report is the Milestone 10.1 retest. Multi-monitor DPI transitions have not been independently exercised. Unexpected listener loss is covered by automated tests and was not executed in the published guest. Physical hardware diversity remains untested. The distribution packages remain unsigned. Do not create a tag from this candidate until that is explicitly approved. Do not begin Milestone 11 until this commit has been independently reviewed.
