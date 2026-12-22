# Licence signing keys

A licence is a `.aem` file signed with the vendor's **private key**. The application checks it with the matching
**public key**, embedded in the build, and against the fingerprint of the computer it was issued for. Anyone holding the
private key can issue licences, so it stays with the vendor, outside the repository and off school computers.

## Two keys

| Key | Where | Accepted by |
| --- | --- | --- |
| Development | `tests/keys/dev-licence-*.json`, committed | Debug builds only. Its private half is public: never sign a real licence with it. |
| Product | Private half: kept by the vendor, outside any repository. Public half: `src/AutoEcole.Desktop/Licensing/licence-public.json` | Release builds, which are what the installer ships |

A Release build stops with an error while `Licensing/licence-public.json` is missing, so the development key cannot be
shipped by mistake. A Debug build says on its licence screen that it also accepts test licences.

Releases are signed with a separate **update key** (`~/autoecole-keys/update-private.json`, public half in
`Licensing/update-public.json`), never with the licence key: see `docs/releasing.md`.

## Creating the product key (once)

1. On the vendor's computer, choose a folder **outside** the repository, ideally on an encrypted USB key. The tool
   refuses a folder inside a working copy, and refuses to overwrite an existing pair.

   ```
   dotnet run --project src/AutoEcole.LicenceIssuer -- --generate-keypair E:\autoecole-keys
   ```

2. Copy `licence-public.json` from that folder to `src/AutoEcole.Desktop/Licensing/licence-public.json` and commit it.
   The public half is not a secret.
3. Keep `licence-private.json` secret, and keep at least one backup in a second place (a second USB key in a safe, for
   example). `.gitignore` ignores `*private*.json` files, except the development one.
4. Build Release for both targets, then the installer:

   ```
   dotnet build src/AutoEcole.Desktop/AutoEcole.Desktop.csproj -c Release -r win-x64
   dotnet build src/AutoEcole.Desktop/AutoEcole.Desktop.csproj -c Release -r win-x86
   ```

## Issuing a licence

1. The school opens the licence screen and sends the identifier of its computer: **Copier**, or
   **Enregistrer dans un fichier…**. It looks like `3f2a9c1e-7b4d-4e0a-9c61-2d8f5a7b1e44:5A1C9E3F`.
2. Sign a licence for that identifier:

   ```
   dotnet run --project src/AutoEcole.LicenceIssuer -- --private-key E:\autoecole-keys\licence-private.json --fingerprint "3f2a9c1e-7b4d-4e0a-9c61-2d8f5a7b1e44:5A1C9E3F" --licensee "Auto-école El Amel" --output el-amel.aem
   ```

   `--licensee` is the name the school sees on its sign-in screen. `--licence-id` and `--issued-at` are optional.
3. Send the licence, in either form:
   - the `.aem` file, which the school imports with **Choisir le fichier de licence…**;
   - or its text, which needs no file: leave out `--output` and the tool prints the licence (three lines, from
     `AEM-LICENCE-1`). On a Mac, add `| pbcopy` to put it on the clipboard; on Windows, `| clip`. Paste it into a
     message. The school pastes it into the box of the licence screen and clicks **Activer la licence**. The text still
     works if a messenger or an e-mail joins its lines or cuts them, but it must be copied whole.

A file signed with the development key is accepted by a Debug build only; the tool warns when it signs with it.

## The tool without .NET installed

The commands above need the .NET SDK. A standalone build of the tool carries .NET inside one file (about 70 MB) and
runs on any computer of its kind:

```
dotnet publish src/AutoEcole.LicenceIssuer/AutoEcole.LicenceIssuer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o artifacts/licence-issuer/win-x64
```

Use `-r osx-arm64` for a Mac with Apple silicon, `-r osx-x64` for an Intel Mac. Then run the file with the same options,
for example `AutoEcole.LicenceIssuer.exe --private-key E:\autoecole-keys\licence-private.json --fingerprint "…" --licensee "…" --output school.aem`.
`artifacts/` is not committed.

## The free trial

A school without a licence uses the whole application for 7 days from its first sign-in, then only the licence screen opens
(architecture.md section 9). To see the end of the trial without waiting, run a development (Debug) build with the
environment variable `AUTOECOLE_TRIAL_DAYS` set to `0` (trial already over) or a number from 1 to 7. Do not put the computer's
date forward and back: the application remembers the latest date it saw, so the trial stays ended.

## If the private key is lost or leaked

- **Lost:** no new licence can be issued for the current builds. Existing licences keep working.
- **Leaked:** anyone can issue licences for the current builds.

In both cases, create a new pair, replace `Licensing/licence-public.json`, and ship a new release. Licences signed with
the old key are refused by builds that carry the new one, so every school on the new release needs a new licence file.
Plan that as an upgrade, and keep the private key backed up so it never has to happen for a loss.
