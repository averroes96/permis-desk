# Architecture

Status: approved on 30 November 2026. This document is the Phase 0 baseline. It does not authorise feature implementation before milestone M0, the Windows 7 compatibility spike, has a recorded result.

The product name is AutoEcoleManager. The repository is `permis-desk`. The product requirements in [PRD.md](PRD.md) remain the source of truth for behaviour.

## 1. Purpose

AutoEcoleManager is a Windows desktop application for one Algerian driving school on one computer. It manages candidates, enrolments, training, lessons, examinations, student payments, and school documents. It runs without a network.

The first release configures Algerian licence category B as data. Business rules read the configured programme. They do not contain a special case for category B.

## 2. Quality constraints that shape the design

- The installed application targets Windows 7 SP1 and later, on 32-bit and 64-bit Windows.
- Installation, licence activation, and daily use work with the network disconnected.
- French and Arabic ship together. Arabic uses a right-to-left layout in the interface and in generated documents.
- School data lives outside the installation directory.
- Financial rows are append-only. A correction is a new reversal row.
- A later local-network deployment must be possible by replacing the storage adapter. The first release does not include a server, an API, or a second process.

## 3. Layering

```mermaid
flowchart TD
  ui[WpfDesktop]
  app[ApplicationServices]
  domain[Domain]
  ports[Ports]
  sqlite[SqliteAdapter]
  files[LocalFileStore]
  docs[DocumentAdapter]
  licence[LicenceVerifier]
  ui --> app
  app --> domain
  app --> ports
  sqlite --> ports
  files --> ports
  docs --> ports
  licence --> ports
```

Dependencies point inward. The desktop project is the composition root. Domain and application projects do not reference WPF, SQLite, QuestPDF, or the file system.

| Project | Responsibility | Forbidden dependencies |
| --- | --- | --- |
| `AutoEcole.Domain` | Entities, value objects, eligibility, balances, scheduling conflicts, hour progress | UI, ADO.NET, file IO, clocks that read the OS |
| `AutoEcole.Application` | Use cases, port interfaces, authorization checks, transaction boundaries | WPF, SQLite types, PDF library types |
| `AutoEcole.Data.Sqlite` | Migrations, SQL, repository implementations, SQLite pragmas | WPF, document templates |
| `AutoEcole.Documents` | A4 templates, print preview model, PDF adapter | SQL |
| `AutoEcole.Licensing` | Signature verification of a licence file | SQL, WPF |
| `AutoEcole.Desktop` | Windows, view models, resource lookup, dependency injection | SQL strings |
| `AutoEcole.LicenceIssuer` | Vendor tool that signs licence files | Not shipped to schools, not referenced by Desktop |

View models call application services and expose display-ready values. They do not calculate balances, eligibility, or booking conflicts.

## 4. Ports

Application services depend on these interfaces:

- Repositories for candidates, enrolments, programmes, documents, instructors, vehicles, lessons, examinations, the ledger, users, and settings.
- A unit of work that commits one business action in one database transaction.
- A clock, so tests can fix "today".
- A file store for photographs, scans, and generated PDFs. The database stores a relative path and a SHA-256 hash.
- A document renderer and a printer.
- A backup archive builder and a restore coordinator.
- A licence verifier.
- The current user and permission checker.

SQLite-specific behaviour stays inside `AutoEcole.Data.Sqlite`. That includes `PRAGMA foreign_keys = ON`, WAL mode, busy timeout, the delete trigger on the ledger, and the limited `ALTER TABLE` rules of SQLite. FluentMigrator migrations are the only supported way to change the schema.

## 5. Main workflows

Candidate registration creates a person, then an enrolment bound to one programme version. Later enrolments for the same person are new rows. Progress, documents, lessons, examinations, and money belong to the enrolment.

Completing a lesson adds its duration to that enrolment's completed minutes when the lesson type matches the programme (theoretical or practical) and the status is Completed. Cancelled and absent lessons do not add time.

Examination eligibility reads the enrolment's programme version. The candidate can be marked eligible only when the school's required minutes are complete and every document the school marked mandatory is Validated and unexpired. The screen cannot override that result. The school sets those hours and that checklist. Setup proposes defaults, and Settings can change them later. A change publishes a new programme version. Enrolments already opened keep the version they were registered on.

Recording a payment appends a ledger row and can issue a receipt. Changing an amount appends a reversal and, when needed, a replacement row. The original row remains.

Backup copies the database, attachment tree, generated documents, settings, and programme data, then stores a checksum. Restore writes a fresh backup of the current data before it replaces anything.

## 6. Localization

French (`fr-DZ`) and Arabic (`ar-DZ`) resource sets ship in the first release. Setup asks for the language before the main window. Settings can change it later. Changing language reloads resources and sets WPF `FlowDirection`. It does not rewrite stored data.

User-visible sentences live in resources. Configurable labels that a school can edit, such as a custom document type or payment method, store French and Arabic columns in the database.

Arabic and Latin text may appear in the same record. Candidate search matches the Latin name, the Arabic name, the phone number, and the public candidate code.

Bundled fonts cover Arabic even when Windows was installed without an Arabic language pack. Noto Naskh Arabic, or Noto Sans Arabic, under the SIL Open Font License, is the intended face. The interface also embeds a Latin face so French remains stable if the school PC has a minimal font set.

Dates display as `DD/MM/YYYY`. Times display as 24-hour local times. Algeria's civil time is Africa/Algiers, UTC+1, with no daylight-saving transition. The application stores school-local date-times and does not convert them through the PC's time zone setting.

## 7. Documents and printing

P0 documents:

- Candidate registration form
- Candidate information sheet
- Payment receipt
- Candidate payment statement
- Training progress report
- Lesson attendance sheet
- Instructor schedule
- Vehicle schedule
- Examination preparation report

- Cash journal (Caisse, a day or a week)

Each school document exists in French and Arabic, whatever the language of the screens: the Documents screen chooses it per document. Arabic documents set right-to-left flow, print the candidate's Arabic name when there is one, and keep figures and codes left to right. Mixed names keep their own direction inside a run. Every school document states in its footer that it is an internal school document, with no tax or administrative value.

Official forms are the exception. The application also fills two forms of the administration, laid out like the originals so the school can hand them in:

- Model 01 (النموذج رقم 01), the list of candidates of an exam session, printed from the session in Examens.
- Annex 04 (ملحق رقم 04), the candidate's training card, printed from the candidate's file. Two things in it are the school's to decide:
  - The date "registered at the school" is typed on the enrolment card (Dossier and Parcours, beside the delegation file). Left empty, it is the day the candidate's file was created. It is not the enrolment's own `registered_on`, which balances, receipts and the board keep using.
  - The history table (practical lessons, exams, examiner remarks) and the instructor's name are filled from the app, or left empty for handwriting when Paramètres › Examens says so (`forms.training_card_from_app`, on by default). The candidate's identity, the registration date and the delegation file stay filled either way.

They are in Arabic, as the originals, and carry no "internal document" footer. They are written under `Documents\Officiels`.

Every document is a PDF made with QuestPDF (`AutoEcole.Documents`), on A4. The preview is that same PDF, written to a temporary folder and opened in the computer's PDF viewer; printing writes it under `Documents` and sends it to the viewer's print command, or opens it when the viewer has none. A receipt gets its number the first time it is printed or saved as PDF, never on a preview. Templates' data contracts stay in the application layer.

Receipt and other document numbers come from `number_sequences`, not from the database row id.

## 8. Identity, permissions, and session

Accounts are local. Passwords are stored as PBKDF2-HMAC-SHA256 hashes with a unique salt and a stored iteration count. The application never stores the password itself.

Seeded roles (the permission codes are listed in [database-design.md](database-design.md)):

| Role | Shown as | What it does |
| --- | --- | --- |
| owner | Responsable | Everything, including Paramètres, reversing ledger lines and moving a phase by hand |
| receptionist | Secrétaire | Candidates, documents, exams, planning, payments. Not Paramètres, not reversals |
| instructor | Moniteur | Planning: status and comments of lessons, their own only when the account is linked to an instructor record. Candidate files in read-only |
| accountant | Comptable | Caisse: payments, charges, reversals, receipts. Candidate files in read-only |

The roles are enforced in the desktop application. The sidebar shows only the screens a role may open, and the shell refuses the others. Inside a screen, write buttons are hidden for a role without the permission (`Gate.Requires` in XAML), and the view-model commands behind them do nothing without it (`Gate.Command`), so a hidden action cannot be reached another way. The home screen shows only the figures and to-dos a role can act on.

An account created, or given a new password, by the manager has a provisional password: the person chooses their own at the next sign-in, before anything else.

The Owner role keeps user management and backup, and the school always keeps one active manager, so a school cannot lock itself out. That guard is a product rule, recorded here so it is not treated as an accident of the seed data.

The desktop shell locks after a configurable idle period. The default in settings is 15 minutes. Unlock requires the current user's password.

## 9. Licensing

The school imports a signed licence file, typically from a USB drive. The desktop application verifies the signature with an embedded public key on every start. It does not contact a server.

The vendor signing tool holds the private key. That key is not committed and is not installed on school computers. A Release build embeds the product public key from `src/AutoEcole.Desktop/Licensing/licence-public.json` and refuses to build without it; a Debug build embeds the development key of `tests/keys`, whose private half is committed for the tests. How to create the product key and issue licences: [licence-keys.md](licence-keys.md).

The approved technical policy is one perpetual licence bound to one computer. The payload carries a fingerprint of the Windows machine GUID and the system volume serial number. Replacing the computer is a vendor-issued replacement file. Commercial fine print that is still open (transfer fee, upgrade entitlement, support duration) is listed in [assumptions-and-open-questions.md](assumptions-and-open-questions.md). The file format stays versioned so those policies can be expressed without a new activation protocol.

An installation without a valid licence can open the first-run wizard and the activation screen. After sign-in it opens the operational modules only during the free trial.

The free trial lasts 7 days from first use, and is the same full application. It is counted from the first sign-in after setup (an existing school without a licence starts its 7 days the first time it signs in after the upgrade). The start is written to `school_settings` as `trial.started_at`, with `trial.last_seen_at`, the latest moment the clock was seen at: the clock only counts forward, so putting the computer's date back does not give the days again. A start that cannot be read, or lies in the future, counts as an ended trial. The licence is checked first on every sign-in: a valid one ends the trial and nothing is shown. During the trial the sidebar shows the days left (amber, red for the last two days) with a way to the licence screen, which keeps a way back. The days are rechecked every minute, so a trial that ends while the application is open closes it on the licence screen, which then explains that the trial is over and that the data is intact. A licence imported or pasted there opens everything again.

The trial cannot be made proof against a school that deletes its whole data folder, which also deletes its candidates and accounts, or edits the database by hand. What binds a school to the product is its data and its licence, not this check. A development build can shorten the trial with the environment variable `AUTOECOLE_TRIAL_DAYS`; a Release build ignores it.

The first-run wizard, after school identity and the administrator account, asks the school to confirm category B training hours and the candidate document checklist. Both screens open with the proposed defaults in [database-design.md](database-design.md). The administrator can change any figure or document before continuing, and can change them again from Settings.

## 10. Deployment layout

Installation directory, under Program Files:

- `AutoEcoleManager.exe` and its libraries
- Bundled fonts
- Localized resources
- The offline installer does not place the database here

School data, under `C:\ProgramData\AutoEcoleManager\`:

```text
Database\autoecole.db
Documents\Candidates\
Documents\Receipts\
Documents\Generated\
Backups\Automatic\
Backups\Manual\
Logs\
Licence\
```

The installer creates the data directory and tightens its ACL so standard users of that PC use the application, while casual browsing of the profile folder is limited. This is local access control, not encryption of the database.

Uninstall removes binaries and shortcuts. It leaves `ProgramData\AutoEcoleManager` in place unless the operator confirms a separate data-deletion step.

Upgrade takes a verified backup, installs the new binaries, and runs pending migrations. A failed migration stops startup and points to the backup.

Logs are rolling files written by Serilog's file sink. There is no remote sink.

## 11. Backup

A complete backup is a single archive containing the SQLite file (taken with the SQLite backup API, not by copying a live WAL file blindly), the documents tree, school settings, and a manifest with SHA-256 checksums.

Defaults, stored as settings and changeable by an administrator:

| Kind | Copies kept |
| --- | --- |
| Daily automatic | 7 |
| Weekly automatic | 4 |
| Monthly automatic | 12 |
| Manual | Until deleted by a user |

The application warns when the only known successful backup is on the same disk as the database. Restore always creates a backup of the current state first. Restore instructions are a short localized page in the product, not a support website.

Optional backup encryption uses AES with a password the school chooses. The database file itself is not encrypted in the first release.

## 12. Future local network

A later release may put the database on a shared computer and run the same desktop client on several PCs. The intended change is a new data adapter and a file store on that shared computer. Use cases, eligibility, the ledger, and the WPF screens stay.

The MVP avoids extra machinery that would only serve that future version: no message bus, no REST layer, no abstract "cloud" storage, and no second database. GUID primary keys and relative file paths are the two choices made now so that a later copy of the data does not collide.

## 13. What the Mac and Docker can exercise

Docker Desktop on macOS runs Linux containers. The portable test projects (`net8.0` tests over `netstandard2.0` domain, application, and data libraries) run in that container. They cover business rules, migrations, Unicode storage, and resource-key parity.

The WPF application, Arabic layout, printing, the installer, and Windows 7 behaviour need a Windows machine or a Windows virtual machine. Details are in [technology-decisions.md](technology-decisions.md) and [ADR 009](adr/009-macos-and-docker-testing.md).

## 14. Solution shape

```text
src/AutoEcole.Domain/
src/AutoEcole.Application/
src/AutoEcole.Data.Sqlite/
src/AutoEcole.Documents/
src/AutoEcole.Licensing/
src/AutoEcole.Desktop/
src/AutoEcole.LicenceIssuer/
tests/AutoEcole.Domain.Tests/
tests/AutoEcole.Application.Tests/
tests/AutoEcole.Data.Sqlite.Tests/
tests/AutoEcole.Documents.Tests/
```

Domain, application, and data target `netstandard2.0` so the same binaries load in the .NET Framework desktop app and in the cross-platform test host. Desktop targets `net462` and uses WPF ([ADR 001](adr/001-runtime-and-wpf.md)). It is built on Windows.
