#!/usr/bin/env bash
# Signs a draft release's checksums with the update key, then publishes the release.
# Only a signed release is ever offered to schools as an update.
#
#   tools/sign-release.sh v1.2.0 [path/to/update-private.json]
#
# Needs: gh (signed in), and the .NET SDK (dotnet on PATH or ~/.dotnet/dotnet).
# The private key defaults to ~/autoecole-keys/update-private.json and never leaves this computer:
# only SHA256SUMS.txt.sig is uploaded.
set -euo pipefail

tag="${1:?usage: tools/sign-release.sh v1.2.0 [update-private.json]}"
key="${2:-$HOME/autoecole-keys/update-private.json}"
root="$(cd "$(dirname "$0")/.." && pwd)"
public="$root/src/AutoEcole.Desktop/Licensing/update-public.json"

if [[ ! "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "Release tags look like v1.2.0, not '$tag'." >&2
  exit 2
fi
if [[ ! -f "$key" ]]; then
  echo "Update private key not found: $key" >&2
  exit 2
fi

dotnet_cli="$(command -v dotnet || true)"
if [[ -z "$dotnet_cli" && -x "$HOME/.dotnet/dotnet" ]]; then
  dotnet_cli="$HOME/.dotnet/dotnet"
fi
if [[ -z "$dotnet_cli" ]]; then
  echo "The .NET SDK is needed to sign (dotnet, or ~/.dotnet/dotnet)." >&2
  exit 2
fi

if [[ "$(gh release view "$tag" --json isDraft -q .isDraft)" != "true" ]]; then
  echo "$tag is not a draft release: nothing to sign." >&2
  exit 2
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
gh release download "$tag" --pattern SHA256SUMS.txt --dir "$work"

echo "Files of $tag about to be signed:"
cat "$work/SHA256SUMS.txt"
echo

"$dotnet_cli" run --project "$root/src/AutoEcole.LicenceIssuer" -c Release -v q -- \
  --sign-checksums "$work/SHA256SUMS.txt" --private-key "$key" --public-key "$public" >/dev/null

gh release upload "$tag" "$work/SHA256SUMS.txt.sig" --clobber
echo "Signature uploaded."

read -r -p "Publish $tag now? Schools will be offered it as an update. [y/N] " answer
if [[ "$answer" == "y" || "$answer" == "Y" ]]; then
  gh release edit "$tag" --draft=false --latest
  echo "Published: $(gh release view "$tag" --json url -q .url)"
else
  echo "Left as a draft. Publish it on GitHub when ready."
fi
