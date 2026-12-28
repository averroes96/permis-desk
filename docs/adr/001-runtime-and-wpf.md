# ADR 001 — .NET Framework 4.8 and WPF

- Status: Accepted, updated on 27 December 2026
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

## Update, 27 December 2026: the program targets 4.6.2

Windows 10 versions 1507 (build 10240) and 1511 (build 10586) refuse .NET Framework 4.8. Version 4.6.2 is the last one they accept. The setup had to refuse such a computer, so the desktop application now targets `net462`.

- The setup installs 4.6.2 on those two versions only. Everywhere else it still installs 4.8, or finds it there, and the same program runs on it.
- On 4.8, Windows gives a program built for 4.6.2 some older behaviours. `src/AutoEcole.Desktop/App.config` asks for the newer ones, which computers with 4.8 had until now.
- .NET Framework 4.6.2 has no tuple type, so the program carries one, and 4.8 has its own. A library that gives a tuple to the program, or takes one, fails on 4.8. `LibraryBorderTests` refuses it. Tuples inside a library are fine.
- About a hundred small Microsoft files (2.6 MB) stand beside the program. They link it to the `netstandard2.0` libraries on 4.6.2.
- Microsoft ends its support of 4.6.2 on 12 January 2027. It lists no end date for 4.8.

What was checked on 27 December 2026: every call of the program and its libraries, against Microsoft's reference assemblies of both versions. On 4.6.2 one is missing, `AppContext.GetData`. Microsoft.Data.Sqlite uses it only to load SQLite extensions, which the program never does. The program had not yet run on Windows 10 1507 or 1511.
