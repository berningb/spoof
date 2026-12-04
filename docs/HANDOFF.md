# Cursor handoff
Paste into Agent mode: Read AGENTS.md, README.md, PROGRESS.md and this file. Inspect source before changing it. Execute milestone 1 and continue in order; report actual results, not assumptions. Ask before privileged actions or dependency installation.

1. Run dotnet --info, git --version and the environment script. Verify Windows and SDK. Initialize local Git if absent; do not publish remotely without approval.
2. Restore packages and build App. Verify package versions against NuGet if restore fails. Fix compiler errors with minimal changes. Create a solution with dotnet new sln and dotnet sln add for all four projects if desired.
3. Run Core.Tests; add tests for malformed JSON, missing fields, invalid labels and stable repeated provider reads. Record output and checkpoint.
4. Launch app locally without elevation. Verify inventory fields, unavailable values, generate/save/load and test client. Confirm no actual system identifiers change. Do not copy raw serials into logs or chat.
5. Improve UI: separate view model, masked inventory, multiple disk display, side-by-side comparison, and cooperative cancellation are in place. The comparison view does not match or replace identifiers. An in-flight WMI query still runs to completion. Keep inventory read-only and simulation dependency-injected only.
6. Run build and tests again, publish, launch published executable, record results. Document dependencies and remaining defects. Checkpoint with Git.

Escalate to ChatGPT for persistent compiler errors, architecture changes, security review, or confusing test failures. Supply sanitized error messages and relevant source. Never use unrestricted auto-approval or add hooks, drivers, firmware changes, or third-party process modification.
