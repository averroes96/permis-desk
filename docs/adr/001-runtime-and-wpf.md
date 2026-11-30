# ADR 001 — .NET Framework 4.8 and WPF

- Status: Accepted
- Date: 2026-11-30

## Context

The product must run on Windows 7 SP1, 32-bit and 64-bit, and on later Windows versions through Windows 11. Arabic right-to-left layout is required in the first release. The application is a desktop program installed from an offline package.

.NET Framework 4.8 is the last .NET Framework release that Microsoft documents as installable on Windows 7 SP1. .NET Framework 4.8.1 is not. Modern .NET after .NET 6 does not support Windows 7, and .NET 6 itself has been out of support since 12 November 2024. WinUI 3 does not support Windows 7.

WinForms can mark controls right-to-left, but the layout behaviour is a poor fit for a dense bilingual desktop application. WPF `FlowDirection` is the layout model that mirrors a tree of controls and still ships inside .NET Framework 4.8.

## Decision

The desktop application targets `net48` and uses WPF. It does not target `net481`, .NET 6, or .NET 8. Domain, application, and data libraries target `netstandard2.0` so tests can run on a current runtime.

The UI is built on Windows. A compatibility claim for Windows 7 is made only after the M0 spike records a pass on 32-bit and 64-bit Windows 7 SP1.

## Consequences

- Visual Studio 2022 on Windows 10 or 11 is required to compile the desktop project.
- macOS development is limited to portable libraries and their tests.
- The installer bundles the offline .NET Framework 4.8 redistributable and refuses to download it.
- Clean Windows 7 images may need SHA-2 and root-certificate prerequisites. The installer detects that case offline.
- Windows 7 remains an out-of-support operating system. The installer says so.
