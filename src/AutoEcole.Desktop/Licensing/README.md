# Product licence key

`licence-public.json` goes here: the **public** half of the vendor's key pair. A Release build embeds it and checks
every licence against it; without it, a Release build stops with an error.

The private half never goes in this repository. See `docs/licence-keys.md`.
