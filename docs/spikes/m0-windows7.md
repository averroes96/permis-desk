# M0 Windows 7 spike

Status: not signed off. The harness builds. Automated checks passed on the development Mac, and both Windows builds ran on a Windows 11 ARM virtual machine on 30 November 2026. The Windows 7 rows have not been executed. This note does not say that AutoEcoleManager supports Windows 7.

## What was built

The throwaway program is in `spikes/m0-windows7`. It is not the product.

- `SpikeChecks` is a `netstandard2.0` library. It writes and reads an Arabic and Latin name through `Microsoft.Data.Sqlite` 8.0.27, and it writes an A4 PDF with QuestPDF 2026.9.2 and the bundled Noto Naskh Arabic font.
- `SpikeApp` is a .NET Framework 4.8 WPF window with `FlowDirection="RightToLeft"`, an Arabic sentence, and the mixed name `Amine بن علي`. A button runs the same checks and writes `m0-report.txt`.
- `installer/m0-setup.iss` is an Inno Setup 6 script. Its welcome page shows French and Arabic together. It requires Windows 7 SP1, detects .NET Framework 4.8 by release key `528040`, and runs `redist\ndp48-x86-x64-allos-enu.exe` only when that file was placed next to the setup. A failed runtime install tells the operator to look for the SHA-2 update or the Microsoft Root Certificate Authority 2011 certificate. The redistributable is not in the repository.

Release builds from this Mac produced separate executables:

- `win-x86`: 32-bit exe and 32-bit `e_sqlite3.dll`
- `win-x64`: 64-bit exe and 64-bit `e_sqlite3.dll`

Those files were not launched. A .NET Framework executable cannot start on macOS.

## Automated checks on this Mac

Host: macOS 15.6 (build 24G84), arm64, .NET SDK 8.0.428.

```text
dotnet test spikes/m0-windows7/AutoEcole.Spike.M0.sln
dotnet build spikes/m0-windows7/AutoEcole.Spike.M0.sln
dotnet build spikes/m0-windows7/src/SpikeApp/SpikeApp.csproj -c Release -r win-x86
dotnet build spikes/m0-windows7/src/SpikeApp/SpikeApp.csproj -c Release -r win-x64
```

Result: solution build succeeded with 0 warnings. Tests: 4 passed, 0 failed.

| Check | Result on this Mac | Counts as the Windows 7 test |
| --- | --- | --- |
| SQLite round-trip of `Amine بن علي` | Passed, using the macOS SQLite native library | No |
| QuestPDF A4 file with the Noto font name embedded | Passed, using the macOS Skia native library. The page was not opened and read | No |
| Installer script contains Windows 7 SP1, both languages, and the offline runtime file name | Passed as a source check. Inno Setup is not installed here, so the setup was not compiled or launched | No |
| WPF right-to-left window | The project compiled. The window was not opened | No |
| Offline .NET Framework 4.8 install | Not run | No |

## Windows 11 ARM virtual machine

The machine reports `OSDescription=Microsoft Windows 10.0.26300`. That is a Windows 11 build number. `Environment.OSVersion` prints `6.2.9200.0` because .NET Framework hides the real version unless the program declares Windows 11 support; the `OSDescription` line is the one that counts. The 32-bit run reports `OSArchitecture=Arm64`, so this is Windows on ARM, with the 32-bit and 64-bit programs running through emulation.

Both Release builds succeeded with 0 warnings. The operator opened both Arabic PDFs and reported that they look fine.

| Check | win-x64 process | win-x86 process |
| --- | --- | --- |
| Process architecture | X64 | X86 |
| .NET Framework | 4.8.10008.0 | 4.8.10008.0 |
| SQLite Arabic and Latin round-trip | Passed | Passed |
| QuestPDF file written | Passed, 13644 bytes | Passed, 13645 bytes |
| Arabic PDF read by a person | Looks fine | Looks fine |
| WPF window launched | Yes, the check button produced the report. Right-to-left layout was not separately described | Same |
| Installer | Not run | Not run |
| Offline .NET Framework 4.8 install | Not applicable; Windows 11 already has 4.8 | Not applicable |

This shows that the Windows x64 and x86 builds, SQLite, and QuestPDF Arabic output work on this Windows 11 ARM machine. It does not show that the same native libraries load on Windows 7.

## Windows 7 checklist

The spike still contains QuestPDF 2026.9.2, whose 32-bit library does not load on Windows 7: its PDF check fails on the 32-bit machine. The program itself uses 2026.6.0 since 27 December 2026 ([ADR 005](../adr/005-document-generation-and-win7-spike.md)), so test PDFs there with the program.

Run this on a Windows 7 SP1 32-bit virtual machine and again on a Windows 7 SP1 64-bit virtual machine, with the network adapter disconnected. Record the OS build from `winver` and paste `m0-report.txt`.

On a Windows machine, from `spikes/m0-windows7`:

```text
dotnet build src/SpikeApp/SpikeApp.csproj -c Release -r win-x86
dotnet build src/SpikeApp/SpikeApp.csproj -c Release -r win-x64
```

Copy the matching output folder onto the virtual machine. Run `AutoEcole.Spike.M0.exe`. Confirm the Arabic sentence and the mixed name are right-aligned and the letters are joined. Click the button. Open `m0-arabic.pdf` on that same machine and read it.

Compile the installer on Windows with Inno Setup 6, after copying the chosen app folder to `spikes/m0-windows7/out/app` and, for the runtime test, placing `ndp48-x86-x64-allos-enu.exe` in `redist` next to the generated setup:

```text
ISCC.exe installer\m0-setup.iss
```

| Check | Windows 7 SP1 32-bit | Windows 7 SP1 64-bit |
| --- | --- | --- |
| OS build number | Not run | Not run |
| Offline .NET Framework 4.8 install, or the named missing prerequisite | Not run | Not run |
| WPF Arabic right-to-left window | Not run | Not run |
| SQLite read and write | Not run | Not run |
| QuestPDF Arabic A4 page opened locally | Not run | Not run |
| Installer page showing French and Arabic, network disconnected | Not run | Not run |

## Acceptance criteria

AC-01, AC-12, and INS-04 are not met. This spike only prepares the evidence those criteria will need.
