# Building the setups and releasing

The workflow `.github/workflows/release.yml` builds `AutoEcoleManager-Setup-<version>-x64.exe` and `-x86.exe` on a GitHub Windows machine. No Windows PC or Inno Setup is needed on your side.

## When it runs

| Event | Version shown in Windows | Where the setups go |
|---|---|---|
| Push to `main` (a merged pull request too) | `0.0.0-<commit>` | The run's page: Actions › Release › the run › Artifacts. Kept 14 days |
| Push a tag `v1.2.0` | `1.2.0` | A draft release named after the tag, and the run's page |
| Actions › Release › Run workflow, on any branch | `0.0.0-<commit>` | The run's page only |

A newer push to `main` cancels a build of `main` still running. A tag build always runs to the end.

## What it does

1. Refuses to go on if `src/AutoEcole.Desktop/Licensing/licence-public.json` is the development key.
2. Runs every test. A failing test stops the run, and no setup is made.
3. Builds the program in Release mode for x64 and x86, with the product public key.
4. Downloads the .NET Framework 4.8 and Visual C++ redistributables from Microsoft and checks their Microsoft signature. The setups embed them, so a machine without them installs offline. A machine that already has them skips them.
5. Compiles both setups with Inno Setup 6 and writes `SHA256SUMS.txt` beside them.

## Releasing a version

```
git tag v1.2.0
git push origin v1.2.0
```

When the run is green, open Releases on GitHub. Check the draft, then press "Publish release". Tags must look like `v1.2.0`.

## Limits

- The setups are not code-signed. Windows SmartScreen shows "Windows protected your PC" the first time: "More info", then "Run anyway". Signing needs a code-signing certificate.
- Embedding the .NET Framework makes each setup about 110 MB bigger. To drop it, remove its line from the download step. The setup then looks for it in a `redist` folder beside itself.
- The licence private key is never used here. Licences are still issued on your own machine (`docs/licence-keys.md`).
