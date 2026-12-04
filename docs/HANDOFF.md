# Handoff

Read AGENTS.md, README.md, PROGRESS.md, CHANGELOG.md, and docs/RELEASE-CANDIDATE.md before changing the tree. Milestones 1 through 6 are committed through 2ba5921. Milestone 7 is the 1.0.0-rc.1 candidate and stays uncommitted until review.

Do not add inventory, profile, matching, or system-modification behavior. Do not create a Git tag or a GitHub release until that is explicitly approved. Do not add or change a license without approval. Ask before installing dependencies or changing files outside the workspace.

The solution is HardwareIdentityLab.sln. Verification is scripts/Verify.ps1. Packaging is scripts/Publish.ps1. Inventory remains read-only. Synthetic profiles remain inside the in-process cooperating test client. An in-flight WMI query still runs to completion after Cancel.

An independent clean Windows installation was not part of the candidate environment. Do not treat development-machine results as clean-machine certification.
