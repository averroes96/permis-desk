# ADR 002 — SQLite behind repositories

- Status: Accepted
- Date: 2026-11-30

## Context

One school uses one computer. The database must be transactional, file-based, and included in an offline backup. Business rules must not depend on SQLite-specific APIs, because a later version may move the database to a shared machine.

Entity Framework 6 can talk to SQLite, and the PRD lists it as an option. Its query objects tend to spread into services, and SQLite's limited schema changes make those migrations brittle.

## Decision

SQLite is the MVP database. The only project that references `Microsoft.Data.Sqlite` is `AutoEcole.Data.Sqlite`. Mapping uses Dapper. Schema changes use FluentMigrator 8.

`Microsoft.Data.Sqlite` is pinned to the 8.0 line, which targets `netstandard2.0`, until the Windows 7 spike freezes the exact patch version whose native binary loads.

Every connection enables foreign keys and WAL mode. Application services depend on repository interfaces and receive domain objects.

## Consequences

- Use cases are tested with in-memory fakes or with a temporary SQLite file. They do not require WPF.
- A future shared-database adapter can implement the same interfaces. That adapter is not built now.
- Authors of migrations must remember SQLite rebuild rules. FluentMigrator covers the common cases; unusual migrations need a test against a copy of a populated file.
- The native SQLite library is part of the installer, per architecture. It does not need the Visual C++ redistributable (corrected on 28 December 2026, [ADR 007](007-installer-and-bitness.md)).
