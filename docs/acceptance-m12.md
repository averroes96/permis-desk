# M12 acceptance sheet

Status: not signed off. The installer script, the upgrade migration, and both Windows program builds were checked on the development Mac on 4 December 2026. Inno Setup is not installed here, so `AutoEcoleManager-Setup-x86.exe` and `AutoEcoleManager-Setup-x64.exe` were not compiled and were not run. Nothing in this sheet was executed on Windows 7. This note does not say that AutoEcoleManager supports Windows 7, and it does not mark AC-01, AC-09, AC-11, or INS-01 through INS-14 as met.

## What the Mac run checked

- A database at the previous milestone (schema version 2, with a candidate, an enrolment, and a payment) migrates forward and keeps those rows.
- `installer/AutoEcoleManager.iss` requires Windows 7 SP1, builds separate x86 and x64 setup names, shows French and Arabic together, logs the install, asks for extra disk space, creates shortcuts, skips the .NET Framework 4.8 redistributable when release `528040` is already present, copies a verified pre-upgrade backup before replacing files, and leaves `C:\ProgramData\AutoEcoleManager` in place unless a second confirmation deletes it. Silent uninstall does not ask and does not delete that folder.
- `AutoEcoleManager.exe` builds for win-x64 and win-x86.

The .NET Framework and Visual C++ redistributables are not in the repository. Place them in `installer/redist` before compiling if the target machine does not already have them:

- `ndp48-x86-x64-allos-enu.exe` and `ndp462-kb3151800-x86-x64-allos-enu.exe`, both or neither
- `vc_redist.x86.exe` for the x86 setup
- `vc_redist.x64.exe` for the x64 setup

Compile on Windows with Inno Setup 6, from the repository root, after the Release builds:

```text
ISCC.exe /DArch=x86 installer\AutoEcoleManager.iss
ISCC.exe /DArch=x64 installer\AutoEcoleManager.iss
```

The setups are written to `installer/output`. Repair is a second run of the same setup: it replaces the program and does not remove the data folder.

## Machines

Run with the network adapter disconnected. Record `winver`. Do not treat a Windows 11 ARM virtual machine as a Windows 7 result.

| Check | Windows 7 SP1 32-bit | Windows 7 SP1 64-bit | Windows 11 |
| --- | --- | --- | --- |
| OS build from winver | Not run | Not run | Not run |
| x86 setup installs with the network disconnected | Not run | Not run | Not run |
| x64 setup installs with the network disconnected | Not applicable | Not run | Not run |
| .NET Framework 4.8 already present, so the redistributable does not run | Not run | Not run | Not run |
| Missing runtime uses the bundled offline installer, or names the missing file | Not run | Not run | Not run |
| Without Microsoft's 2011 root certificate, the setup adds it, then .NET Framework 4.8 installs | Not run | Not run | Not applicable |
| Start menu and desktop shortcuts | Not run | Not run | Not run |
| Install log written | Not run | Not run | Not run |
| The Arabic of the setup's pages and of the uninstaller's questions reads in the right order, with the final full stop of a question box on the left | Not run | Not run | Not run |
| First launch reaches the language wizard | Not run | Not run | Not run |
| A receipt and an exam list open as PDF, in French and in Arabic (needs a PDF reader, which Windows 7 does not include) | Not run | Not run | Not run |
| Upgrade over an existing school keeps candidates and payments, after a pre-upgrade folder under `Backups\Automatic` | Not run | Not run | Not run |
| Upgrade from version 0.2.11 or earlier leaves no `questpdf_*` file in the program folder | Not run | Not run | Not run |
| Running the setup again replaces the program and leaves the data folder | Not run | Not run | Not run |
| Uninstall removes shortcuts and the program, and leaves `C:\ProgramData\AutoEcoleManager` | Not run | Not run | Not run |
| A second confirmation is required before that data folder is deleted | Not run | Not run | Not run |
| Silent install on a machine that already has .NET Framework 4.8 | Not run | Not run | Not run |

The first two versions of Windows 10, 1507 (build 10240) and 1511 (build 10586), get .NET Framework 4.6.2 instead of 4.8 (ADR 001). One computer is enough:

| Check on Windows 10 1507 or 1511 | Result |
| --- | --- |
| OS build from winver | Not run |
| The setup installs .NET Framework 4.6.2 with the network disconnected, and offers the restart if .NET asks for one | Not run |
| The program opens, and a school can be created | Not run |
| The screens look the same as on another computer: the columns, the calendar, the road signs | Not run |
| A receipt and an exam list open as PDF, in French and in Arabic | Not run |
| A backup, then its restore, bring the candidates and payments back | Not run |
| A published version finds the next one (a build of a branch never looks for updates) | Not run |

## Acceptance criteria

AC-01, AC-09, and AC-11 are not met. INS-01 through INS-14 are not met. Performance numbers on reference PCs were not collected.
