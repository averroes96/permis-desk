# ADR 007 — Offline installers for x86 and x64

- Status: Accepted
- Date: 2026-11-30

## Context

The PRD requires one offline setup executable, Windows 7 SP1, both bitnesses, bundled prerequisites, French and Arabic setup text, shortcuts, upgrades that keep data, and uninstall that keeps data unless the operator explicitly deletes it.

A 32-bit process runs on 32-bit Windows and on 64-bit Windows. A 64-bit process does not run on 32-bit Windows. Native SQLite must match the process.

## Decision

Inno Setup 6 produces two packages from one script configuration:

- `AutoEcoleManager-Setup-x86.exe`, the universal package
- `AutoEcoleManager-Setup-x64.exe`, for 64-bit Windows only

Both embed the offline .NET Framework 4.8 installer and the matching Visual C++ redistributable. The script's minimum Windows version is 6.1 SP1. Installer pages show French and Arabic side by side.

Upgrade runs a verified backup before replacing files, then the application applies migrations. Uninstall deletes binaries and shortcuts and leaves `C:\ProgramData\AutoEcoleManager` in place unless a separate confirmed task deletes it.

## Consequences

- Distributors who want a single download ship the x86 package.
- Tests must cover both installers on 64-bit Windows, and the x86 installer on 32-bit Windows 7.
- Repair reinstalls binaries and does not touch the data directory.
- Silent installation is supported for lab setup. It is not a substitute for the first-run wizard: language, school profile, and the administrator account are still collected at first launch.
