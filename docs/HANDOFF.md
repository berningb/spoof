# Handoff

Read AGENTS.md, README.md, PROGRESS.md, CHANGELOG.md, and docs/RELEASE-CANDIDATE.md before changing the tree. Milestones 1 through 7 are committed through 92d1bc6. Milestone 8, the separate test client and local synthetic endpoint, is commit 0bae246. Milestone 9, the source-review corrections, is commit f7c8186. Milestone 9.1, endpoint lifecycle and UI responsiveness, is uncommitted and stays that way until review.

Do not add identifier matching or system-modification behavior. Do not create a Git tag or a GitHub release until that is explicitly approved. Do not add or change a license without approval. Ask before installing dependencies or changing files outside the workspace.

The solution is HardwareIdentityLab.sln. Verification is scripts/Verify.ps1. Packaging is scripts/Publish.ps1. Inventory remains read-only. The in-process test client remains. The named-pipe endpoint serves only a validated synthetic profile, and only after the operator starts it. An in-flight WMI query still runs to completion after Cancel.

An independent clean Windows installation was not part of the candidate environment. Do not treat development-machine results as clean-machine certification.
