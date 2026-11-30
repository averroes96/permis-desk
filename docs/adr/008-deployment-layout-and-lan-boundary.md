# ADR 008 — Data directory and the future local-network boundary

- Status: Accepted
- Date: 2026-11-30

## Context

School data must survive uninstall and upgrade. A later version may serve several computers on a local network. The first release must not grow a server, an API, or a message bus for that possibility.

## Decision

Binaries live under Program Files. All school data lives under `C:\ProgramData\AutoEcoleManager\`, in the folders named in [architecture.md](../architecture.md): database, candidate documents, generated PDFs, automatic backups, manual backups, logs, and the licence file.

Primary keys are GUIDs. File paths stored in the database are relative to the data directory. Those two choices are the whole of the "future LAN" preparation.

When a shared-database release is eventually built, it replaces `AutoEcole.Data.Sqlite` and the file-store adapter. Domain services, the ledger rules, and the WPF screens stay.

The data directory receives a restricted ACL. The database file is not encrypted in the first release. Backup archives may be AES-encrypted with a password.

## Consequences

- Developers must not store the database next to the executable.
- Tests point the data directory at a temporary folder.
- A naive file copy of a live WAL database is not the backup implementation. Backup uses the SQLite backup API.
- Local-network work is a later project. No placeholder service is created now.
