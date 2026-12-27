# Building the setups, releasing, and updates

The workflow `.github/workflows/release.yml` builds four setups on a GitHub Windows machine. No Windows PC or Inno Setup is needed on your side.

| File | What it is for |
|---|---|
| `AutoEcoleManager-Setup-<version>-x64.exe`, `-x86.exe` | First install. .NET Framework (4.8, and 4.6.2 for the first Windows 10) and Visual C++ are inside, so it installs offline |
| `AutoEcoleManager-Update-<version>-x64.exe`, `-x86.exe` | The update the application downloads by itself. Same program, without .NET and Visual C++ (about 10 MB) |

## When it runs

| Event | Version shown in Windows | Where the setups go |
|---|---|---|
| Push to `main` (a merged pull request too) | `0.0.0-g<commit>` | The "Latest main build (test)" pre-release, replaced at each push: a public link, no GitHub account needed. Also the run's page |
| Push a tag `v1.2.0` | `1.2.0` | A draft release named after the tag, and the run's page |
| Actions › Release › Run workflow, on any branch | `0.0.0-g<commit>` | The run's page only (downloading needs a GitHub account) |

A newer push to `main` cancels a build of `main` still running. A tag build always runs to the end.

The main-build pre-release is for test machines. A build of `main` never looks for updates, and the application never offers a pre-release as an update.

## What it does

1. Refuses to go on if `src/AutoEcole.Desktop/Licensing/licence-public.json` is the development key.
2. Runs every test. A failing test stops the run, and no setup is made.
3. Builds the program in Release mode for x64 and x86, with the product licence key and the update key.
4. Downloads the .NET Framework 4.8, .NET Framework 4.6.2 and Visual C++ redistributables from Microsoft and checks their Microsoft signature. The first-install setups embed them. A machine that already has them skips them.
   The first-install setups also embed Microsoft's 2011 root certificate, kept in `installer/certificates`. A Windows 7 without it refuses the .NET setup, so ours adds it first (ADR 007). The tests of step 2 check that the file is Microsoft's.
5. Compiles the four setups with Inno Setup 6 and writes `SHA256SUMS.txt` beside them.
6. Tries the two first-install setups on the build machine: installs, makes a backup with the program, opens its window, uninstalls. If anything fails, the run stops and nothing is released. The screens and the setup logs are on the run's page, in the file ending in `-proof`.

## Releasing a version

1. Tag and push:

   ```
   git tag v1.2.0
   git push origin v1.2.0
   ```

2. Wait for the run to be green. It leaves a draft release with the setups and `SHA256SUMS.txt`.
3. Sign and publish, on your Mac:

   ```
   tools/sign-release.sh v1.2.0
   ```

   The script downloads `SHA256SUMS.txt`, shows it, and signs it with `~/autoecole-keys/update-private.json`. It refuses a key that is not the other half of `Licensing/update-public.json`. It uploads only `SHA256SUMS.txt.sig`, then asks before publishing. It needs `gh` (signed in) and the .NET SDK.

Tags must look like `v1.2.0`.

## Updates in the application

- A Release build looks for a newer published release soon after it starts, then every six hours, or one hour after a failure (offline).
- It downloads the update package for its own architecture to `%LOCALAPPDATA%\AutoEcoleManager\Updates\<version>`.
- It keeps the download only when two checks pass: the signature of `SHA256SUMS.txt` holds against the update key embedded in the build, and the package matches its line in that file.
- A release without `SHA256SUMS.txt.sig`, or signed with another key, is ignored.
- The owner, and only the owner, then sees a green "Mise à jour · Version 1.2.0 prête · Installer" plate in the sidebar. Other roles see nothing.
- Installing asks for confirmation, then checks the file once more and holds it open. It starts the setup with `/SILENT /RELAUNCH=1` and closes the application.
- Windows asks for administrator rights. The setup backs the data up (as for any upgrade) and replaces the program. It then reopens the application for the person who was using it.
- If the administrator prompt is refused, nothing changes and the plate stays.

What is sent: a request to `api.github.com` for the latest release, then the file downloads. Nothing about the school is sent.

Builds that never look for updates:
- a Debug build
- a build with a suffixed version (`0.0.0-g<commit>`)

A build made by hand without a version reports 1.0.0. It will look for updates.

## Keys

| Key | Private half | Public half (in the repository) | Signs |
|---|---|---|---|
| Licence key | `~/autoecole-keys/licence-private.json` | `src/AutoEcole.Desktop/Licensing/licence-public.json` | Licences |
| Update key | `~/autoecole-keys/update-private.json` | `src/AutoEcole.Desktop/Licensing/update-public.json` | Release checksums |

Two keys, so a leak of one does not give the other. Neither private half is ever used by GitHub.

Back up both private halves outside this Mac.
- Without the update key, the installed applications refuse every new update. They would then need a setup run by hand with a new key.
- Generate a key pair with `AutoEcole.LicenceIssuer --generate-keypair ~/autoecole-keys --key-name update`.

## Limits

- Supported Windows: Windows 7 SP1, Windows 8.1, Windows 10 and Windows 11. The setup installs .NET Framework 4.8 if it is missing, or 4.6.2 on Windows 10 1507 (build 10240, also LTSB 2015) and 1511 (build 10586), which refuse 4.8. On Windows 8, the setup stops at once and asks to update Windows first.
- The setups are not code-signed. Windows SmartScreen shows "Windows protected your PC" when a setup is run by hand: "More info", then "Run anyway". Updates started from the application go through the Windows administrator prompt. Signing needs a code-signing certificate.
- Embedding the .NET Framework makes each first-install setup about 170 MB bigger. To drop it, remove its two lines from the download step (the script refuses only one of the two files). The setup then looks for them in a `redist` folder beside itself.
- Someone in control of the GitHub account could change what the workflow builds. Such a build reaches schools only if you sign it, so look at what you sign.
