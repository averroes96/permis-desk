# ADR 009 — What macOS and Docker are allowed to prove

- Status: Accepted
- Date: 2026-11-30

## Context

The development machine available for Phase 0 is macOS. Docker Desktop on macOS runs Linux containers. It does not run Windows containers and it does not boot a Windows 7 desktop.

The product UI is WPF on .NET Framework 4.8. That stack needs Windows both to compile and to run. Windows 7 compatibility additionally needs a Windows 7 SP1 virtual machine in both bitnesses.

The domain, application, and SQLite libraries are `netstandard2.0`, and their tests are `net8.0`, specifically so a non-Windows host can run them.

## Decision

Docker on macOS is a supported runner for portable automated tests, using a Linux .NET SDK image. From milestone M1 those tests cover business rules, migrations, Unicode storage of Arabic text, centime arithmetic, and French/Arabic resource-key parity.

Docker on macOS is not a runner for the WPF application, print preview, the Inno Setup package, or the Windows 7 spike. A PDF rendered by QuestPDF's Linux native library is not evidence for AC-12.

Daily UI work uses Windows 10 or 11, on hardware or in a virtual machine hosted on the Mac. Windows 7 SP1 x86 and x64 virtual machines are required for M0 and for the final acceptance pass. On Apple silicon, the Windows 7 guests run under emulation. A Windows 11 ARM guest does not replace them.

A Dockerfile is added when the test projects exist, at M1. It is not added in Phase 0.

## Consequences

- A green Docker run is a real gate for business-logic regressions.
- A green Docker run is not a release candidate.
- CI can split later into a Linux job for portable tests and a Windows job for the desktop build, without changing the architecture.
- Nobody writes "tested on Mac" in customer-facing compatibility notes.
