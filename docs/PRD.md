PRODUCT REQUIREMENTS DOCUMENT

Algerian Driving School Management Software

Offline-first Windows desktop application for Algerian auto-écoles

PRODUCT DIRECTION

Initial deployment: one computer per driving school

Languages: French and Arabic, selected during setup

Initial licence category: B

Commercial model: paid one-time licence

Core principle: complete offline operation

Prepared from the product decisions confirmed on 22 November 2026.

# Document contents

1.  Product overview and confirmed decisions

2.  Users and permissions

3.  Functional requirements

4.  Languages and localization

5.  Deployment and architecture

6.  Installer requirements

7.  Licensing and commercial model

8.  Backup and data recovery

9.  Security and privacy

10. Non-functional requirements

11. MVP scope and release priorities

12. Acceptance criteria

13. Risks and mitigations

14. Out of scope for MVP

15. Remaining product decisions

# 1. Product overview and confirmed decisions

## 1.1 Vision

Build a reliable, easy-to-use Windows desktop application for managing
the daily operations of an Algerian driving school. The software should
replace paper registers, spreadsheets and manual administrative
processes with a centralized application for candidates, training,
lessons, examinations, payments and school records.

The application must be designed around three non-negotiable
constraints: Windows-first compatibility, complete offline operation,
and installation that a non-technical school owner can complete without
assistance.

## 1.2 Confirmed product decisions

## 1.3 Product goals

Centralize candidate and enrolment records.

Track theoretical and practical training progress.

Manage instructor, vehicle and lesson schedules.

Track examination attempts and results.

Manage student payments and outstanding balances.

Generate printable receipts and administrative documents.

Protect school data through reliable local backups.

Remain fully usable without an internet connection.

# 2. Users and permissions

The initial release supports multiple application accounts on the same
computer. It does not require simultaneous access from multiple
computers.

Permissions must be configurable by an administrator. Application
accounts distinguish users working on the same installation.

# 3. Functional requirements

## 3.1 Dashboard

Priority: P0 --- MVP

Display total and active candidates, candidates with incomplete
documents, today's lessons, upcoming examinations, candidates who
completed training, current-month payments, outstanding student balances
and important reminders. Common actions should be accessible directly
from the dashboard.

## 3.2 Candidate management

Priority: P0 --- MVP

Users must be able to create, edit, search, view and archive candidates.
A candidate profile should contain:

Automatically generated candidate ID; first and last name; optional
Arabic name.

Date of birth, phone number, address, wilaya and commune.

Photograph, registration date, candidate status and notes.

Enrolment history and licence category.

Required documents and their status.

Training progress and lesson history.

Examination history, payment history and outstanding balance.

Attached documents and scanned files.

A candidate may have multiple enrolments over time. Each enrolment must
have its own category, training programme, progress and financial
records.

## 3.3 Licence categories and training programmes

Priority: P0 --- MVP. The first release focuses on Algerian driving
licence category B. The application must nevertheless use a configurable
category model rather than hardcoding category B throughout the
software.

Each training programme should define category name and code, required
theoretical and practical hours, lesson duration, required
administrative documents, examination requirements, programme version
and effective date. Hours and regulatory requirements must be stored as
configuration data.

The system calculates completed and remaining hours automatically. A
candidate must not be marked eligible for examination until all
configured mandatory requirements have been satisfied. Future categories
should be addable without redesigning the candidate, lesson, payment or
examination modules.

## 3.4 Candidate document management

Priority: P0 --- MVP. Document types must be configurable. Initial
examples include identification documentation, medical fitness
documentation, required screening documentation where applicable,
candidate photograph and other documents required by the applicable
programme.

Each document record should include document type, submission status and
date, verification status and date, verifying user, expiry date where
applicable, scanned attachment and comments. Supported statuses:
Missing, Submitted, Under review, Validated, Rejected and Expired.

The system should warn users when an enrolment has incomplete or expired
documents. Regulatory document requirements must be verified against
applicable Algerian regulations before release.

## 3.5 Instructor management

Priority: P0 --- MVP. Instructor profiles include name, phone number,
address, qualifications, categories they can teach, employment status,
availability and notes. Administrators can assign instructors to
lessons. The module should allow future instructor payment and salary
features to reuse instructor records.

## 3.6 Vehicle management

Priority: P0 --- MVP. Vehicle records include registration number, brand
and model, vehicle type, manual/automatic transmission, applicable
licence categories, insurance expiry, technical inspection expiry and
availability status. Statuses are Available, In use, Under maintenance
and Unavailable. Prevent conflicting assignments and provide expiry
reminders.

## 3.7 Lesson scheduling and training

Priority: P0 --- MVP. Support theoretical and practical lessons. Each
lesson includes candidate, instructor, vehicle where applicable, date,
start/end time, duration, lesson type, status and instructor comments.

Lesson statuses: Scheduled, Completed, Cancelled, Candidate absent and
Instructor absent. Prevent conflicting bookings for candidates,
instructors and vehicles. Completed lessons automatically update
candidate training progress. Provide daily and weekly calendar views.

## 3.8 Examination management

Priority: P0 --- MVP. Track theoretical and practical examinations. Each
record includes candidate, licence category, examination type, date,
examination centre, attempt number, result and comments. Results:
Pending, Passed, Failed and Cancelled. Evaluate eligibility using the
applicable training programme and document requirements.

## 3.9 Financial management

Priority: P0 --- MVP. The first release focuses on candidate-related
income and balances. It must support registration fees, training package
charges, additional lesson charges, other candidate charges, partial and
multiple payments, discounts, refunds, outstanding balances and
printable receipts.

Payment methods should be configurable, with cash and bank transfer as
initial options. Each payment includes a unique transaction ID,
candidate and enrolment reference, amount, date, payment method,
optional reference, recording user and notes.

All monetary amounts must be stored and displayed in Algerian dinars
(DZD / DA). Calculate total charges, total paid, remaining balance,
receipts issued and revenue within a selected period. Financial
transactions must not be silently deleted; corrections must use
traceable reversals or adjustments.

### 3.9.1 Future financial expansion

Although employee salaries, instructor payments and operating expenses
are outside the MVP, the financial module must not be designed
exclusively around student payments. Its data model should allow future
transaction types such as student income, instructor payments, employee
salaries, vehicle maintenance, fuel, rent, utilities and other operating
expenses. The first release implements student financial workflows only;
full accounting, payroll and expense management are later-phase
features.

## 3.10 Printing and document generation

Priority: P0 --- MVP. Generate candidate registration forms, candidate
information sheets, payment receipts, candidate payment statements,
training progress reports, lesson attendance sheets, instructor
schedules, vehicle schedules and examination preparation reports.

Requirements: A4 support, print preview, PDF export, school logo and
contact details, French and Arabic templates, correct Arabic
right-to-left rendering and configurable document numbering. Internal
documents must not be presented as official government documents.

## 3.11 Reporting

Priority: P1 --- subsequent release. Provide reports for registrations
by month, candidates by status/category, training progress, examination
results, monthly student revenue, outstanding balances, instructor
activity and vehicle utilisation. Support date filtering and PDF or
spreadsheet export.

## 3.12 Audit history

Priority: P1 --- subsequent release. Record important actions such as
candidate changes, payment reversals, lesson changes, examination result
changes, programme updates, user changes and backup restoration. Each
entry records user, timestamp, operation and affected record.

# 4. Languages and localization

Priority: P0 --- MVP. French and Arabic must be supported from the
initial release.

## 4.1 Setup language selection

During installation or first-run setup, the user chooses Français or
العربية. The selected language becomes the default interface language.
The setup experience must make the choice clear before the first
application launch.

## 4.2 Language settings

Users can change the application language later from Settings without
reinstalling. The interface must support Arabic right-to-left layouts,
French left-to-right layouts, mixed Arabic and Latin text in candidate
records, suitable Unicode fonts and Arabic text in printed documents and
PDFs. Changing the interface language must not alter stored data.

## 4.3 Algerian formats

# 5. Deployment and architecture

## 5.1 MVP deployment model

## 5.2 Future deployment model

Local-network support (Option C) may be introduced in a later version.
The MVP should separate user interface, business logic, data access,
database implementation, document generation and licensing. Business
rules must not be embedded directly in UI screens or tied exclusively to
SQLite-specific operations.

A future LAN version could introduce a central local-network database
service and multiple application clients. This future compatibility goal
must not add unnecessary complexity to the first release.

## 5.3 Proposed technology stack

Final library selection must be validated against Windows 7 SP1, 32-bit
support, offline distribution and redistribution licensing.

## 5.4 Data storage

All application data must be stored outside the installation directory.
Suggested structure:

C:`\Program `{=tex}Files`\AutoEcoleManager`{=tex}\
Application files Executables Libraries

C:`\ProgramData`{=tex}`\AutoEcoleManager`{=tex}\
Database`\database`{=tex}.db Documents`\Candidates`{=tex}\
Documents`\Receipts`{=tex}\
Backups`\Automatic`{=tex}\
Backups`\Manual`{=tex}\
Logs\

The application must use transactional database operations, protect
against accidental data corruption and support schema migrations between
application versions.

# 6. Installer requirements

Priority: P0 --- mandatory. The product is distributed as a complete
offline installer named AutoEcoleManager-Setup.exe. The package must
include all application dependencies and must never require downloading
components during installation.

## 6.1 Installation workflow

User launches the installer.

Installer checks Windows version and architecture.

Installer checks prerequisites and available disk space.

Installer installs bundled prerequisites where needed.

User accepts the licence agreement.

User chooses the installation directory or accepts the default.

Installer installs the application.

Installer creates Start Menu and desktop shortcuts.

Application launches into the first-run configuration wizard.

## 6.2 First-run wizard

Collect installation language (French or Arabic), driving school name
and logo, address/wilaya/commune, phone number, optional email,
administrator account, initial licence category B, backup configuration
and licence activation information. The wizard must be usable by a
non-technical person.

## 6.3 Installer requirements checklist

## 6.4 Upgrade and uninstall behavior

Before upgrades, the installer must create a verified backup. Database
migrations must be versioned and recoverable. Uninstallation removes
application binaries while preserving user data by default. Complete
data removal requires explicit confirmation.

# 7. Licensing and commercial model

## 7.1 Licensing requirements

No monthly or annual subscription.

No recurring internet verification.

No mandatory online account.

No cloud dependency.

Licence status must be verifiable locally.

Normal use must remain possible without internet access.

Licensing instructions must be available in French and Arabic.

## 7.2 Proposed offline activation

A recommended approach is a signed licence or activation file that can
be transferred using USB: customer purchases a licence; vendor issues a
licence file; customer imports it into the installed application;
application verifies it locally and records licence status. There must
be no recurring online activation requirement.

## 7.3 Licensing decisions still required

Proposed starting policy: one perpetual licence authorizes one
installation on one computer, with a vendor-assisted offline transfer
process for hardware replacement. This is a recommendation, not a
confirmed commercial rule.

# 8. Backup and data recovery

Priority: P0 --- mandatory. Provide manual and automatic backups to a
local folder, USB flash drive or external hard disk.

A complete backup includes the database, candidate attachments,
photographs, generated documents where applicable, application
configuration, user information and training programme information.

Verify backup integrity and display backup date and size.

Allow restoration without internet access.

Create a backup before restoring.

Warn when backups exist only on the current computer.

Provide simple restoration instructions.

# 9. Security and privacy

The application must protect personal and financial information.
Requirements:

Local authentication and role-based access permissions.

Secure password hashing; no plaintext password storage.

Session locking after configurable inactivity.

Restricted access to application data directories.

Traceable financial corrections.

Audit logging for important operations.

Optional encryption for backups and sensitive stored data.

The product must comply with applicable Algerian personal-data
protection requirements. A legal review should be completed before
commercial release. No candidate data, usage telemetry or analytics may
be transmitted externally without explicit user consent and a separately
defined optional feature.

# 10. Non-functional requirements

Performance targets must be measured on documented reference hardware.

# 11. MVP scope and release priorities

## 11.1 Phase 1 --- MVP

Offline Windows installer and Windows 7 SP1 compatibility.

First-run configuration and French/Arabic localization.

One-computer deployment and offline licence activation.

User authentication and permissions.

Candidate management and category B configuration.

Candidate document tracking.

Instructor and vehicle management.

Lesson scheduling and training progress.

Examination tracking.

Student financial management and payment receipts.

Printable documents and PDF generation.

Backup and restoration.

## 11.2 Phase 2 --- Daily use

Replace the milestone shell with the screens a receptionist uses all day. French and Arabic, including right-to-left layout, apply to every redesigned screen. The data, rules, and offline behaviour from Phase 1 stay as they are.

A navigation bar that stays visible.

A day desk: today's lessons, payments still due, incomplete files, and exams coming up.

List and detail for candidates, lessons, exams, payments, instructors, vehicles, documents, and backup.

The programme settings reachable without hunting through a row of buttons.

## 11.3 Phase 3 --- Business management

Advanced financial reports.

Expense management.

Instructor payments and employee salaries.

Advanced audit history.

Spreadsheet import and export.

Enhanced reporting.

More licence categories.

Improved scheduling.

## 11.4 Phase 4 --- Expansion

Local-network multi-computer deployment.

Multiple driving school branches.

Advanced accounting.

Optional online backup.

Optional mobile companion application.

Optional notification integrations.

Optional online features must never become prerequisites for normal
offline usage.

# 12. Acceptance criteria

AC-01 --- Installation without internet: Install and launch the
application on a Windows 7 SP1 computer with no internet connection.

AC-02 --- Setup language: Choose French or Arabic during setup; verify
the interface uses the selected language. Change the language later
without reinstalling.

AC-03 --- Candidate registration: Create a category B candidate, attach
documents and retrieve the record through search.

AC-04 --- Training progress: Complete a practical lesson and verify that
the candidate's completed training hours update automatically.

AC-05 --- Examination eligibility: Attempt to mark an incomplete
candidate eligible for an examination. The application must prevent this
when mandatory requirements are outstanding.

AC-06 --- Payments: Record multiple partial payments and verify the
remaining balance.

AC-07 --- Receipt generation: Generate and print a receipt in French or
Arabic without internet access.

AC-08 --- Backup and restoration: Back up application data, restore it
and verify candidates, enrolments, payments, lessons and attachments.

AC-09 --- Upgrade: Install an updated application version and verify
existing records remain intact.

AC-10 --- Licence activation: Activate a purchased licence without
internet and verify that normal use does not require recurring online
verification.

AC-11 --- Offline functionality: Disconnect the network and verify all
MVP features remain accessible.

AC-12 --- Arabic documents: Generate PDFs containing Arabic names and
text and verify correct rendering and text direction.

# 13. Risks and mitigations

# 14. Out of scope for MVP

Multi-computer LAN access.

Cloud synchronization.

Online government portal integration.

Online examination registration.

Online payment gateways.

Employee payroll.

Full accounting system.

Operating expense management.

Student mobile application.

Mandatory online licence verification.

SMS gateway integration.

Automatic government document issuance.

# 15. Remaining product decisions

These decisions should be resolved before the detailed technical
specification and implementation plan are finalized.

| Version \| 1.1 \|

| --- \| --- \|

| Status \| Draft --- product scope defined; detailed specifications
  pending \|

| How to read this PRD P0 means required for the first release. P1 means
  a subsequent release. Technical choices are recommendations until
  validated during implementation planning. \|

| --- \|

| Area \| Decision \|

| --- \| --- \|

| Initial deployment \| One computer per driving school (local-only). \|

| Future deployment \| Local-network multi-computer support may be added
  later. \|

| Operating system \| Windows 7 SP1 and later. \|

| Languages \| French and Arabic; selected during setup and changeable
  later. \|

| Initial licence category \| Category B. \|

| Financial scope \| Student fees, payments, balances and receipts in
  the MVP. \|

| Future financial scope \| Employee salaries, instructor payments and
  operating expenses. \|

| Distribution \| Paid one-time licence. \|

| Internet dependency \| None for installation, activation or normal
  use. \|

| Role \| Main permissions \|

| --- \| --- \|

| Owner / Administrator \| Full access, configuration, user management
  and financial operations. \|

| Receptionist \| Candidate registration, documents, scheduling and
  payments. \|

| Instructor \| Assigned schedules, lesson records and candidate
  progress. \|

| Accountant \| Financial records and reports; optional in the MVP. \|

| Item \| Format \|

| --- \| --- \|

| Currency \| DZD / DA \|

| Date \| DD/MM/YYYY \|

| Time \| 24-hour \|

| Address \| Wilaya and commune \|

| Paper \| A4 \|

| Telephone \| Algerian formats \|

| Confirmed decision --- Option A One computer per driving school. All
  data and operations are local to that computer. The MVP does not
  require a central server, local network, cloud services, internet
  authentication or simultaneous multi-computer access. \|

| --- \|

| Component \| Initial recommendation \|

| --- \| --- \|

| Language \| C# \|

| Runtime \| .NET Framework 4.8 \|

| Desktop UI \| Windows Forms or WPF \|

| Database \| SQLite \|

| Data access \| Entity Framework 6 or compatible alternative \|

| Installer \| Windows offline installer/bootstrapper \|

| PDF generation \| Local PDF library \|

| Reporting \| Local report generation \|

| ID \| Requirement \| Priority \|

| --- \| --- \| --- \|

| INS-01 \| Single offline installation package \| MUST \|

| INS-02 \| Bundle all required dependencies \| MUST \|

| INS-03 \| Detect Windows version and architecture \| MUST \|

| INS-04 \| Support Windows 7 SP1, 32-bit and 64-bit \| MUST \|

| INS-05 \| Install without internet \| MUST \|

| INS-06 \| French and Arabic setup experience \| MUST \|

| INS-07 \| Create Start Menu and desktop shortcuts \| MUST \|

| INS-08 \| Support application upgrades \| MUST \|

| INS-09 \| Preserve user data during upgrades \| MUST \|

| INS-10 \| Preserve data during normal uninstallation \| MUST \|

| INS-11 \| Provide repair functionality \| SHOULD \|

| INS-12 \| Generate installation logs \| SHOULD \|

| INS-13 \| Support silent installation \| SHOULD \|

| INS-14 \| Detect insufficient disk space \| MUST \|

| Confirmed commercial direction Paid one-time licence. The application
  is not intended to require a monthly or annual subscription. \|

| --- \|

| Decision \| Status \|

| --- \| --- \|

| Does one licence cover one computer or the entire driving school? \|
  Open \|

| Can a licence be transferred when the computer is replaced? \| Open \|

| Are minor and major application upgrades included? \| Open \|

| Is there a trial or demonstration edition? \| Decided: a free trial of 7 days from first use, then the licence screen only. See architecture.md section 9. \|

| Is technical support included, and for how long? \| Open \|

| Backup type \| Suggested retention \|

| --- \| --- \|

| Daily backups \| 7 copies \|

| Weekly backups \| 4 copies \|

| Monthly backups \| 12 copies \|

| Manual backups \| Until manually deleted \|

| Requirement \| Target \|

| --- \| --- \|

| Core offline availability \| 100% \|

| Installation \| Fully offline \|

| Startup \| Under 5 seconds on reference hardware \|

| Candidate search \| Under 2 seconds for 10,000 records \|

| Typical database operations \| Under 2 seconds \|

| Windows compatibility \| Windows 7 SP1 through Windows 11 \|

| Languages \| French and Arabic \|

| Printing \| Local printer support \|

| PDF generation \| Fully offline \|

| Backup and recovery \| Fully offline \|

| Updates \| Offline installation packages \|

| Internet dependency \| None for normal operation \|

| Risk \| Impact \| Mitigation \|

| --- \| --- \| --- \|

| Windows 7 compatibility \| High \| Dedicated 32-bit and 64-bit
  testing. \|

| Windows 7 security lifecycle \| High \| Clearly document legacy OS
  risks. \|

| Database corruption \| High \| Transactions and verified backups. \|

| Accidental data loss \| High \| Safe upgrade and uninstall behavior.
  \|

| Regulatory changes \| High \| Configurable, versioned programmes. \|

| Incorrect examination eligibility \| High \| Centralized validation
  rules. \|

| Arabic PDF rendering \| Medium \| Dedicated font and RTL tests. \|

| Future LAN migration \| Medium \| Separate business logic and storage
  layers. \|

| Licence transfer disputes \| Medium \| Define clear activation and
  transfer policies. \|

| \# \| Question \| Current status \|

| --- \| --- \| --- \|

| 1 \| Licence scope: one licence per computer or one licence per
  driving school? \| Open \|

| 2 \| Upgrade entitlement: all future versions or a defined set of
  updates? \| Open \|

| 3 \| Licence transfer: what happens when a customer replaces their
  computer? \| Open \|

| 4 \| First-run setup: enable category B by default and keep other
  categories hidden until configured? \| Open \|

| 5 \| Data import: should the MVP support importing candidate records
  from Excel files? \| Open \|

| Recommended next step Prepare a technical specification covering the
  database schema and relationships, module boundaries, screen-by-screen
  workflows, offline licence activation and installer architecture. This
  will turn the PRD into an implementation-ready blueprint. \|

| --- \|
