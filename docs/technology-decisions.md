# Technology decisions

Status: approved on 30 November 2026.

Windows 7 SP1 compatibility is a hard constraint. Library choices below are compatible with that target according to vendor documentation available on 30 November 2026. A documented claim that this product runs on Windows 7 waits for milestone M0, executed on Windows 7 SP1 32-bit and 64-bit virtual machines. This repository's macOS host cannot perform that test.

## 1. Decision

| Concern | Choice |
| --- | --- |
| Language | C# |
| Runtime | .NET Framework 4.8 wherever Windows accepts it, otherwise 4.6.2. The program targets `net462`; never `net481` |
| UI | WPF, with `FlowDirection` for Arabic |
| Database | SQLite, accessed only through `Microsoft.Data.Sqlite` 8.0.x |
| SQL mapping | Dapper, inside the SQLite adapter |
| Schema changes | FluentMigrator 8.x, SQLite runner |
| PDF | QuestPDF, behind `IDocumentRenderer`, gated by the M0 spike |
| Print and preview | WPF documents, A4 |
| Logging | Serilog, file sink under ProgramData |
| Installer | Inno Setup 6, Unicode, offline |
| Tests | xUnit on `net8.0` for portable projects; WPF and installer tests on Windows |
| Desktop composition | `Microsoft.Extensions.DependencyInjection` and CommunityToolkit.Mvvm, pinned to versions that still support `netstandard2.0` / `net462` |

## 2. Why .NET Framework 4.8

Microsoft's system requirements list .NET Framework 4.8 as installable on Windows 7 SP1, 32-bit and 64-bit. It is also present on supported Windows 10 releases and on Windows 11. The offline redistributable can be embedded in the installer. The application does not download it.

.NET Framework 4.8.1 does not install on Windows 7. Its supported clients start at Windows 10 version 20H2 and Windows 11. A project that targets `net481` would fail the product's operating-system requirement.

.NET 6 was the last modern .NET release that supported Windows 7, and that support ended on 12 November 2024. .NET 7 and later do not support Windows 7. WinUI 3 and the Windows App SDK require Windows 10 version 1809 or later. Current Avalonia releases target modern .NET and inherit the same operating-system floor, and their Skia stack has already broken Windows 7 in the field.

The first two versions of Windows 10, 1507 and 1511, refuse 4.8 and stop at 4.6.2. Since 27 December 2026 the program targets 4.6.2, to run there too: the setup installs that version on them, and 4.8 everywhere else ([ADR 001](adr/001-runtime-and-wpf.md)).

WPF on .NET Framework 4.8 is the UI stack that still has an official Windows 7 runtime and a real right-to-left layout model. WinForms can set `RightToLeft`, but its mirroring is incomplete for dense data-entry screens. Arabic is a first-release requirement, so WPF is the UI.

Consequences:

- The desktop project builds on Windows. Visual Studio 2022 on Windows 10 or 11 is the expected IDE. It can target `net462` while running on a current Windows version.
- This Mac can edit code and run portable tests. It cannot compile or launch the WPF app.
- Windows 7 itself is out of support. The installer states that running on Windows 7 means the operating system no longer receives security fixes. The application does not require Windows 7; it refuses to drop it.

A clean Windows 7 SP1 image often lacks the SHA-2 servicing update and the Microsoft Root Certificate Authority 2011 certificate. Microsoft documents both as prerequisites for the offline .NET Framework 4.8 installer. Milestone M0 records the exact prerequisite set. The installer carries the certificate and adds it to a Windows 7 that lacks it (ADR 007). It does not carry the update: on a machine that still cannot accept .NET Framework 4.8, it stops with a French and Arabic message. It does not open a network connection to fetch the missing update.

## 3. Rejected stacks

| Candidate | Why it was not selected |
| --- | --- |
| .NET 8 or .NET 10 WPF | No Windows 7 support. |
| WinUI 3 | Requires Windows 10 1809 or later. |
| Electron | Current Chromium does not support Windows 7. The last branch that did is unsupported and large. |
| Avalonia 11 | Modern .NET and a Skia native binary that is already a known Windows 7 risk. |
| JavaFX on a current JDK | Current Java runtimes do not support Windows 7. Shipping an obsolete JDK recreates the same maintenance problem. |
| Qt 6 | No Windows 7 support. |
| Qt 5.15 | Can run on Windows 7 and handles RTL well. A closed-source product then takes on LGPL compliance or a commercial Qt licence. That cost does not buy a simpler CRUD application than WPF on .NET Framework. |
| Python 3.12 and PySide6 | Python 3.10 dropped Windows 7. Qt 6 dropped it as well. |
| Delphi or Lazarus | Native Win32 would meet the OS constraint. The approved product direction is C#, and the hiring pool for long-term maintenance follows that. |

## 4. Database access

SQLite is public domain, embedded, and transactional. One school on one computer does not need a server.

`Microsoft.Data.Sqlite` 8.0.x is pinned because that line still targets `netstandard2.0`. The same project then runs inside .NET Framework and inside the `net8.0` test host used on macOS and in Docker. Newer major versions also still advertise `netstandard2.0` as of November 2026, but the 8.0 line is the one the Windows 7 spike will freeze if its native SQLite binary is the one that loads.

The native `e_sqlite3` binary must match the process architecture. The installer also bundles the Visual C++ redistributable that this native binary needs, for x86 and for x64. Whether that binary loads on Windows 7 SP1 is part of M0, not an assumption.

Dapper stays inside the SQLite adapter. Application services receive domain objects. They never receive `IDbConnection`, `SqliteConnection`, or open SQL.

Entity Framework 6 was the PRD's alternative. It is not used. SQLite's limited `ALTER` support makes EF migrations awkward, and `IQueryable` tends to leak storage details into business code. FluentMigrator 8 targets `net48` and `netstandard2.0` and already knows SQLite's table-rebuild rules. Migrations are append-only C# classes.

Connection pragmas, set on every open:

- `foreign_keys = ON`
- `journal_mode = WAL`
- `busy_timeout` of several seconds
- `synchronous = NORMAL` while WAL is on

Backup uses the SQLite backup API so a hot database is copied consistently.

## 5. PDF and Arabic text

QuestPDF 2026.6.0 runs on .NET Framework 4.6.2 and .NET Standard 2.0, in process, with no licence server and no network call. It documents right-to-left layout, bidirectional text, and HarfBuzz shaping. Arabic pages must embed an Arabic font; the library's default Latin font does not cover Arabic.

Licence: QuestPDF is free for commercial use when the publisher's annual gross revenue is under 1,000,000 USD, and for open-source, charity, and academic use. Above that revenue the published paid tier starts at 1,999 USD per year. There is no per-school royalty. The decision record is [ADR 005](adr/005-document-generation-and-win7-spike.md). If the revenue threshold becomes relevant, the adapter boundary is what makes a later library change local.

QuestPDF ships its own native Skia (m149 in 2026.6.0). The version is held there: from 2026.6.1 on, the 32-bit library needs a Windows 8 function and does not load on a 32-bit Windows 7 ([ADR 005](adr/005-document-generation-and-win7-spike.md)). Other Skia builds from the same period fail to start on Windows 7 when they hard-link `d3d12.dll`, which Windows 7 does not have. Vendor documentation does not state a Windows 7 test result for QuestPDF. M0 is the gate:

1. Load the native library on Windows 7 SP1 x86 and x64.
2. Write an A4 PDF containing Arabic prose, a mixed Arabic and Latin candidate name, and DZD amounts.
3. Open that PDF in a reader on the same machine and check direction, joining, and alignment.

A pass freezes the QuestPDF version for the first release. A failure keeps `IDocumentRenderer` and selects another renderer. WPF print preview does not depend on that result, because WPF text layout on Windows 7 uses the operating system's text stack.

PDFsharp alone is not sufficient: typical PDF consumers do not shape Arabic. Glyphs have to be shaped before they are placed.

## 6. Installer and bitness

Inno Setup 6 is Unicode, so French and Arabic strings can appear on any code page. Its default minimum OS is Windows 7 SP1. The script sets that minimum explicitly and also refuses anything older.

The package name is `AutoEcoleManager-Setup.exe`. It contains the application, both architecture builds' native assets for the selected installer, fonts, the offline .NET Framework 4.8 and 4.6.2 redistributables, and the Visual C++ redistributable. Nothing is downloaded.

Two installers are produced from one codebase:

- x86, which runs on 32-bit Windows and on 64-bit Windows under WOW64
- x64, which runs on 64-bit Windows

Schools on 32-bit Windows use the x86 installer. Schools on 64-bit Windows may use either. The x86 build is the universal package if a distributor wants to ship a single file.

Installer chrome shows French and Arabic together on each page. Inno Setup's wizard is not a full right-to-left shell. The first-run wizard inside WPF is the fully mirrored Arabic experience, and it is where the language is chosen. That satisfies the requirement that the language is selected before normal use.

The installer also:

- checks Windows version and architecture
- checks free disk space
- installs .NET Framework 4.8 only when it is absent, and 4.6.2 instead on Windows 10 versions 1507 and 1511
- creates Start Menu and desktop shortcuts
- writes an installation log
- supports a silent switch
- on upgrade, runs a verified backup before replacing binaries
- on uninstall, keeps `C:\ProgramData\AutoEcoleManager` unless a separate confirmed task deletes it

Repair is implemented as a reinstall of binaries that does not touch the data directory.

## 7. Libraries and redistribution

| Component | Licence situation | Redistribution |
| --- | --- | --- |
| .NET Framework 4.8 and 4.6.2 offline installers | Microsoft redistributables | Bundled |
| Visual C++ redistributable | Microsoft redistributable | Bundled |
| SQLite | Public domain | Bundled native binary |
| Microsoft.Data.Sqlite, Dapper, FluentMigrator, Serilog, xUnit, CommunityToolkit.Mvvm, DI extensions | MIT or Apache 2.0 | Normal NuGet use; notices in the about box |
| QuestPDF | Free under 1,000,000 USD revenue, otherwise a paid yearly licence | In-process, no phone-home |
| Inno Setup 6 | Inno Setup licence, commercial applications allowed | The compiler stays on the build machine |
| Noto Arabic and Latin fonts | SIL Open Font License | Bundled, licence file included |
| FluentAssertions 8 and later | Commercial licence from the maintainer's change | Not used. Tests use xUnit assertions |

No telemetry package, no auto-update client, and no analytics SDK is added.

## 8. Development and test hosts

### 8.1 What Docker on a Mac can do

Docker Desktop on macOS runs Linux containers. It does not run Windows containers, and it does not boot Windows 7. The WPF application, Windows printing, the Inno installer, and the Windows 7 spike therefore have no Docker-on-Mac path.

The portable automated tests do have a path. Domain, application, and SQLite libraries target `netstandard2.0`. Their xUnit projects target `net8.0`. A Linux SDK image runs them:

```bash
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 \
  dotnet test tests/AutoEcole.Domain.Tests tests/AutoEcole.Application.Tests tests/AutoEcole.Data.Sqlite.Tests
```

That container is a valid place to check:

- eligibility, balances, reversals, lesson conflicts, and hour totals
- FluentMigrator migrations against a real SQLite file
- storage of Arabic names and round-trip of DZD centime amounts
- French and Arabic resource files having the same keys

`Microsoft.Data.Sqlite` ships a Linux native SQLite, so those tests exercise the same SQL the Windows app uses. They exercise the Linux build of that native library. They do not exercise `e_sqlite3.dll` on Windows 7.

A Dockerfile can be added at milestone M1, when those test projects exist. Adding one before the solution exists would not test any software.

QuestPDF's Linux native build can be smoke-tested in Docker later, as a check that a template lays out. An Arabic PDF produced inside Linux Docker is evidence about the template. It is not evidence about Windows 7.

### 8.2 Where the desktop application is tested

Daily UI development uses a Windows 10 or Windows 11 machine, or a Windows virtual machine hosted on the Mac (Parallels, VMware Fusion, or UTM). The build uses the .NET Framework 4.6.2 targeting pack.

Windows 7 SP1 x86 and x64 virtual machines are mandatory for M0 and for acceptance criteria AC-01, AC-11, and AC-12. On an Apple silicon Mac, a Windows 7 x86 or x64 guest runs under emulation and is slower; it is still the right guest for that spike. A Windows 11 ARM guest does not stand in for Windows 7.

Reference hardware for the performance targets (startup under 5 seconds, candidate search under 2 seconds at 10,000 rows) will be written down when the first Windows test PCs are chosen. The PRD requires the numbers to be measured, and it does not yet name the PC.

## 9. Security choices that are technical

- PBKDF2-HMAC-SHA256 for passwords, iteration count stored with the hash so it can rise later.
- No database encryption in the first release. SQLCipher adds a native binary and a licence review that the offline ACL plus optional encrypted backups do not need yet.
- Optional AES encryption for a backup archive when the school sets a backup password.
- Restricted ACL on the ProgramData directory.
- Ledger trigger described in [database-design.md](database-design.md).
- Licence signatures verified locally. The private key never enters the school build.

Personal-data obligations under Algerian law are not implemented from guesswork. They are an open legal review in [assumptions-and-open-questions.md](assumptions-and-open-questions.md).
