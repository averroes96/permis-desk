# Implementation roadmap

Status: approved on 30 November 2026.

No milestone below starts until the previous one has the deliverable listed here. M0 is a compatibility spike and may start immediately. It does not build product features. Feature code starts at M1, after M0 has a written result. If QuestPDF fails M0, M10 uses a different renderer and the earlier milestones are unchanged.

Portable tests run on macOS, including inside Docker, from M1 onward. See [ADR 009](adr/009-macos-and-docker-testing.md). Windows 7 acceptance is manual on virtual machines.

Test data uses fictional people, fictional phone numbers, and round DZD amounts. It does not copy real school registers.

## M0 — Windows 7 spike

Status: Windows 11 ARM run recorded on 30 November 2026. SQLite and the Arabic PDFs passed there for both process bitnesses. Windows 7 was not run. Implementation continued on the product owner's instruction. Do not describe the product as Windows 7 compatible.

**Features:** none.

**Depends on:** a Windows 7 SP1 32-bit VM and a Windows 7 SP1 64-bit VM, plus a current Windows machine to build.

**Deliverable:** a short spike note in `docs/spikes/m0-windows7.md` with pass or fail for each row, screenshots or log excerpts, and the exact OS build numbers.

| Check | Done when |
| --- | --- |
| Offline .NET Framework 4.8 install | Succeeds with the network adapter disabled, or the missing prerequisite is named |
| WPF window | Arabic `FlowDirection` right-to-left renders mixed Arabic and Latin text |
| SQLite | `Microsoft.Data.Sqlite` 8.0.x reads and writes a file on both bitnesses, with the VC++ redistributable the installer would bundle |
| QuestPDF | An A4 Arabic PDF opens on the same VM with correct joining and direction |
| Installer shell | An Inno Setup page that shows French and Arabic launches on the VM offline |

**Tests:** this spike is the test.

**PRD:** evidence toward AC-01, AC-12, and INS-04. It is not itself the acceptance sign-off.

**Stop rule:** do not write "supports Windows 7" in release notes until this note records a pass. A QuestPDF failure blocks only the PDF library choice.

## M1 — Foundation

Status: implemented on 30 November 2026. Six data tests pass on the development Mac. The WPF shell builds as `AutoEcoleManager.exe` for win-x64 and win-x86. It has not been launched on Windows yet.

**Features:** solution layout from [architecture.md](architecture.md), empty WPF shell that starts on Windows, SQLite file created under a configurable data directory, migration runner, Serilog file log, dependency injection, fictional seed hook for tests.

**Depends on:** M0 result.

**Deliverable:** projects build on Windows. `dotnet test` for the portable projects passes on macOS and in the Linux SDK container.

**Tests:** migration chain on an empty database; foreign keys enabled; delete and update of a ledger row aborted once the ledger table exists; Arabic text round-trips through SQLite.

**PRD:** groundwork for AC-08 and AC-09. No user-facing acceptance yet.

## M2 — Language, shell, accounts

Status: implemented on 30 November 2026. Twelve portable tests pass on the development Mac. The owner ran the wizard, sign-in, language switch, and right-to-left layout on the Windows 11 ARM virtual machine and reported that the flow works. The window is the milestone shell: stacked fields that exercise the account rules. The product layout, navigation, and visual design arrive with the operational screens from M5 onward and the dashboard in M10. AC-02 covers the language behaviour, which this run exercised. Windows 7 remains untested.

**Features:** first-run wizard collecting language, school identity, administrator account, and backup folder; French and Arabic resources; runtime language switch; RTL layout; sign-in; role permissions; idle lock; password hashing.

**Depends on:** M1.

**Deliverable:** a school can be configured and an administrator can sign in, in either language, then switch language.

**Tests:** resource-key parity between `fr` and `ar`; password verifier rejects a wrong password and accepts a right one; a receptionist token lacks `finance.reverse` and `users.manage`; idle-lock policy uses the injected clock.

**PRD:** AC-02.

## M3 — Offline licence

Status: implemented on 30 November 2026. Eighteen portable tests pass on the development Mac, including a signed file, a tampered file, a file for another machine, an unknown format version, a second file that replaces the first, and a check that the verifier references no network client. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The desktop embeds the development public key from `tests/keys`. The matching private key is the test key used by `AutoEcole.LicenceIssuer`. The production private key is not in the repository. On 2 December 2026 the owner imported that signed file on the Windows 11 ARM virtual machine and the app accepted it. Windows 7 remains untested.

**Features:** signed licence file, verifier in the desktop app, vendor issuer tool, machine fingerprint, activation screen, licence record. Operational modules stay closed until verification succeeds.

**Depends on:** M2, because the wizard must have a place to import the file. Development builds use a test public key checked into `tests/` only. The production private key is never committed.

**Deliverable:** a file produced by the issuer activates a build offline. A tampered file is rejected. A file bound to another fingerprint is rejected.

**Tests:** signature success and failure; payload version the app does not understand is rejected; no code path opens a socket. The socket rule is reviewed by inspection of the licensing project plus a test that the verifier API has no network client.

**PRD:** AC-10.

## M4 — Categories and programmes

Status: implemented on 2 December 2026. The data tests cover the proposed 1800/1800 minute defaults, an unchecked document leaving the mandatory set, a rejected empty hour total, the database refusing a second current programme for one category, an enrolment that keeps its original programme after a new version is published, and a second category added without a code change. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The confirmation screen has not been clicked through on Windows. Windows 7 remains untested.

**Features:** category list, programme versions, required minutes, document requirements, exam requirements. The first-run wizard gains a confirmation step that opens with 30 hours of theory, 30 hours of practice, a 60-minute lesson, and the document checklist in [database-design.md](database-design.md). The administrator can edit every value, then save. Settings edits the same data later. A later change creates a new programme version and does not rewrite existing enrolments. Another category can be added without a code change.

**Depends on:** M2. Independent of M3 for the domain tests. The shipped app still requires a licence before this screen, from M3.

**Deliverable:** a new school finishes setup with a current category B programme, using the proposed defaults or the school's own figures.

**Tests:** saving the proposed defaults stores 1800 and 1800 minutes and the mandatory document rows; unchecking a document removes it from the mandatory set; clearing the hours is rejected; a second current programme for the same category is rejected; an enrolment keeps its original programme version after the school publishes a new one.

**PRD:** section 3.3. Supports AC-04 and AC-05 later.

## M5 — Candidates, enrolments, documents

Status: implemented on 2 December 2026. The data tests cover search by Arabic name and public code, two enrolments with separate document rows, a copied file that stays on the original enrolment when the copy is rejected, and an archived candidate whose ledger row remains. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The candidate screen has not been clicked through on Windows. Windows 7 remains untested.

**Features:** create, edit, search, view, archive candidates; Latin and Arabic names; photo; many enrolments; document checklist; attachment files; statuses from Missing through Expired.

**Depends on:** M4.

**Deliverable:** the AC-03 scenario is possible in the UI.

**Tests:** two enrolments on one candidate keep separate document rows; search finds Arabic names and public codes; archiving a candidate keeps the ledger tables intact; a copied document on a new enrolment does not change the previous enrolment when it is rejected.

**PRD:** AC-03. Section 3.2 and 3.4.

## M6 — Instructors and vehicles

Status: implemented on 3 December 2026. The data tests cover a vehicle in `under_maintenance` left out of the practical offer, a category mismatch rejected for both the instructor and the vehicle, and insurance and inspection dates inside the warning window. Availability outside the recorded window is a warning and still accepts the assignment. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The instructor and vehicle screens have not been clicked through on Windows. Windows 7 remains untested.

**Features:** instructor profile, categories taught, weekly availability warnings, vehicle profile, transmission, insurance and inspection dates, status, conflict-free assignment groundwork.

**Depends on:** M4. Can be built in parallel with M5 by a second person, merging before M7.

**Deliverable:** an instructor and a vehicle can be saved and listed. Expiry inside the warning window appears on the vehicle screen.

**Tests:** a vehicle marked `under_maintenance` is not offered for a new practical lesson; category mismatch is rejected.

**PRD:** sections 3.5 and 3.6.

## M7 — Lessons and progress

Status: implemented on 3 December 2026. The data tests cover a rejected overlap for the candidate, the instructor, and the vehicle; a cancelled lesson that leaves the slot free and adds no minutes; an absent lesson that adds no minutes; and a completed practical lesson that adds its own minutes while theory minutes stay out of the practical total. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The lesson screen has not been clicked through on Windows. Windows 7 remains untested.

**Features:** theoretical and practical lessons, day and week views, statuses, overlap prevention, automatic completed minutes.

**Depends on:** M5 and M6.

**Deliverable:** completing a practical lesson increases the enrolment's practical minutes.

**Tests:** overlap on candidate, instructor, and vehicle; cancelled lessons do not block and do not add minutes; absent lessons do not add minutes; theory minutes do not satisfy the practical total.

**PRD:** AC-04. Section 3.7.

## M8 — Examinations

Status: implemented on 3 December 2026. The data tests cover a pending exam refused for missing minutes, for a mandatory document that is not validated, and for an expired document. Each refusal leaves the examinations table empty. A passed theory attempt does not make the practical exam eligible. The practical exam becomes eligible when its own requirement asks for the theory minutes already completed and for no practical minutes. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The examination screen has not been clicked through on Windows. Windows 7 remains untested.

**Features:** theory and practical attempts, centre, attempt number, results. Eligibility service is the only way to create a pending attempt.

**Depends on:** M5 and M7. Uses programme rules from M4.

**Deliverable:** an incomplete enrolment cannot be given a pending examination. A complete one can.

**Tests:** missing minutes blocked; mandatory document not validated blocked; expired document blocked; failed check writes nothing; a passed theory attempt does not by itself mark the practical exam eligible unless that requirement says so.

**PRD:** AC-05. Section 3.8.

## M9 — Student ledger

Status: implemented on 3 December 2026. The data tests cover the balance after a charge, a discount, two partial payments and a refund; a reversal that puts the same centime amount back and a second reversal of that row refused; SQL delete and update aborted by the triggers; and the reserved kinds `salary`, `instructor_payment`, and `expense` refused with nothing written. Saved rows use currency `DZD`. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The payments screen has not been clicked through on Windows. Windows 7 remains untested. Receipts are M10.

**Features:** registration fee, package charge, extra lesson, other charge, discount, partial payments, several payments, refund, reversal, balance, payment methods.

**Depends on:** M5. Can start before M8 and must finish before M10 receipts.

**Deliverable:** the AC-06 scenario: several partial payments and a correct remaining balance.

**Tests:** balance formula; reversal of a payment increases the balance by the same centime amount; second reversal of the same row is rejected; SQL delete and update fail; future kinds `salary`, `instructor_payment`, and `expense` are rejected by the service; currency is DZD.

**PRD:** AC-06. Section 3.9. The immutability rule is also a security requirement.

## M10 — Dashboard, print, and PDF

Status: implemented on 3 December 2026. The data tests match a hand-built dashboard fixture and a receipt whose amount, remaining balance, and Arabic candidate name are on the document. A separate test writes an Arabic A4 PDF with QuestPDF 2026.9.2 and checks that the file is a PDF with the Noto Naskh Arabic font embedded. That file was not opened on Windows in this pass. Template captions exist in French and Arabic. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The dashboard and the print preview have not been clicked through on Windows. Windows 7 remains untested, and this pass does not treat the PDF library as proven there.

**Features:** dashboard counts from the PRD (active candidates, incomplete documents, today's lessons, upcoming exams, training completed, month payments, outstanding balances, reminders). All P0 printables. Preview, print, PDF, school logo and contact block, French and Arabic, internal-document notice, configurable numbers.

**Depends on:** M7, M8, M9, and a passing QuestPDF result from M0. If M0 failed, this milestone starts with the replacement renderer instead.

**Deliverable:** a receipt in the selected language, including an Arabic candidate name, exported to PDF and shown in print preview with the network disabled.

**Tests:** document model contains the right totals; Arabic render test on Windows opens the PDF; resource strings for both languages exist for every template caption; dashboard queries match hand-computed fixtures.

**PRD:** AC-07, AC-12. Sections 3.1 and 3.10.

## M11 — Backup and restore

Status: implemented on 4 December 2026. A test backs up a school, deletes the data directory, restores, and finds the same candidate, enrolment, payment, lesson, photo, and receipt file. A checksum mismatch is refused. An incomplete archive is refused and the pre-restore copy is put back. Retention deletes the oldest daily file and leaves the manual file. An encrypted archive rejects the wrong password. `AutoEcoleManager.exe` builds for win-x64 and win-x86. The backup screen has not been clicked through on Windows. Windows 7 remains untested.

**Features:** manual and scheduled backups to a local folder or a drive letter, retention defaults, checksum, restore with a pre-restore backup, warning when backups are only on the system disk, localized short instructions. Optional password-encrypted archive.

**Depends on:** M5 at minimum, and M9 so the restore fixture includes payments. Practically after M10 so generated PDFs are in the archive too.

**Deliverable:** backup, delete the data directory in a test, restore, and see the same candidates, enrolments, payments, lessons, and attachments.

**Tests:** checksum mismatch is refused; restore rolls back to the pre-restore backup if the archive is incomplete; retention deletes the oldest automatic file and never deletes manual backups.

**PRD:** AC-08. Section 8.

## M12 — Installer, upgrade, offline acceptance

Status: not signed off, 4 December 2026. The Inno Setup script, a migration from the previous schema that keeps the candidate, enrolment, and payment, and both Windows program builds were checked on the Mac. Inno Setup is not installed here, so the setup executables were not compiled or run. The acceptance sheet is `docs/acceptance-m12.md`. Its Windows 7 and Windows 11 rows are not run. This does not mark AC-01, AC-09, AC-11, or INS-01 through INS-14 as met, and it does not say the program supports Windows 7.

**Features:** `AutoEcoleManager-Setup.exe` for x86 and x64, shortcuts, silent install, install log, repair, upgrade with pre-upgrade backup, uninstall that keeps data unless a second confirmation deletes it.

**Depends on:** M2 through M11.

**Deliverable:** the acceptance sheet for AC-01 through AC-12 executed on Windows 7 SP1 32-bit, Windows 7 SP1 64-bit, and one current Windows 11 machine, with the network disconnected. Performance numbers on the chosen reference PCs are attached.

**Tests:** upgrade from the previous milestone's database file runs migrations and preserves rows; uninstall leaves ProgramData; silent install on a VM that already has .NET Framework 4.8 does not reinstall it.

**PRD:** AC-01, AC-09, AC-11, INS-01 through INS-14.

## Later releases, not scheduled here

Phase 2 in the PRD is the daily interface. Started 6 December 2026: after sign-in the window keeps a navigation bar, the home screen is a day desk (today's lessons, incomplete files, coming exams, money still due), and candidates open as a list beside the form. Lessons open the same way: the day or the week stays on the left, and the lesson being edited stays on the right. Payments open with the enrolments and what each one still owes on the left, and the statement plus the new entry on the right. Exams open with the candidates on the left, and that candidate's attempts and the exam being edited on the right. Instructors open with the list on the left and the instructor, categories, and hours on the right. Vehicles open with the fleet on the left and the vehicle, its dates, and its categories on the right. Documents open with the kinds on the left and the candidate, the date, or the payment on the right. Backup opens with the archives on the left and the folder, the password, and the actions on the right. French and Arabic, including right-to-left layout, follow the window direction. The programme settings stay a single column, because they edit one category at a time. Those screens have not been clicked on Windows.

Phase 3: exportable reports, spreadsheet import and export, expenses, instructor payments, salaries, a full audit browser, more confirmed licence categories, richer scheduling.

Phase 4: local-network database, multiple branches, broader accounting, optional online backup, optional mobile companion. Optional online features stay optional.

## Traceability

| Criterion | Milestone |
| --- | --- |
| AC-01 Installation without internet | M0 evidence, M12 sign-off |
| AC-02 Setup language | M2 |
| AC-03 Candidate registration | M5 |
| AC-04 Training progress | M7 |
| AC-05 Examination eligibility | M8 |
| AC-06 Payments | M9 |
| AC-07 Receipt generation | M10 |
| AC-08 Backup and restoration | M11 |
| AC-09 Upgrade | M12 |
| AC-10 Licence activation | M3 |
| AC-11 Offline functionality | M12, covering the whole MVP |
| AC-12 Arabic documents | M0 gate, M10 sign-off |
