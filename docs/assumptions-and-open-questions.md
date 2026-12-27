# Assumptions and open questions

Status: 30 November 2026. Technical recommendations in the architecture set are approved. Items in section 2 are still open. Items in section 3 must be checked by someone who can confirm the regulation. This document does not invent those rules.

## 1. Approved technical decisions

These were accepted for the first release:

- .NET Framework and WPF: 4.8 wherever Windows accepts it, 4.6.2 on the first two versions of Windows 10 (ADR 001). The UI is built on Windows. Portable tests run on macOS and in Linux Docker. Docker is not a host for the desktop application or for the Windows 7 spike.
- QuestPDF is the PDF adapter if, and only if, the M0 Windows 7 spike passes. The revenue-based QuestPDF licence is accepted.
- Installers are produced for x86 and x64. The x86 package is the one file that also runs on 64-bit Windows.
- Money is an integer number of centimes. The ledger is append-only, including a database trigger.
- Primary keys are GUIDs. Human-facing codes are separate.
- Candidate documents belong to the enrolment.
- The first release writes a minimal audit log for financial reversals, user and permission changes, programme publication, backup restore, and licence changes. A full audit browser waits.
- The database file is not encrypted. The data directory gets a restricted ACL. A backup archive can be AES-encrypted with a school-chosen password.
- Excel import is out of the first release.
- A school that has not imported a licence can use the whole application for a free trial of 7 days from its first use. After that, without a valid licence file, only the licence screen is available. The school's data is kept and comes back as soon as a licence is activated.
- One perpetual licence is bound to one computer. The vendor issues a replacement file when the computer is replaced. The protocol supports that replacement. Price and how often a transfer is allowed are still commercial questions in section 2.
- Category B is seed data, not a hard-coded rule. Setup proposes 30 hours of theory, 30 hours of practice, and a 60-minute lesson. The administrator confirms or edits those values. The same screen proposes a document checklist the school can edit. Settings can change both later.
- Accountant is a real role in the first release.
- Backup retention defaults are 7 daily, 4 weekly, and 12 monthly copies, plus manual copies kept until deleted.
- Idle lock defaults to 15 minutes.
- The installed product name is AutoEcoleManager. Data lives in `C:\ProgramData\AutoEcoleManager\`.

## 2. Open product decisions

These do not block M0 or M1. They should be closed before the first paying school is installed.

| # | Question | Working behaviour until it is closed |
| --- | --- | --- |
| 1 | Is a licence transfer free, and how many times may a school request one? | The software accepts a new vendor-signed file and marks the previous local record replaced. It does not phone home to count transfers. |
| 2 | Which application versions does a purchased licence entitle the school to install? | The verifier checks the product id and a payload version it understands. It does not yet encode an entitlement window. |
| 3 | Is technical support included, and for how long? | No support timer is enforced in the software. |
| 4 | Should the first-run wizard hide every category except B? | The wizard configures category B and leaves other categories for Settings. |
| 5 | Reference PCs for the startup and search targets. | Numbers are not claimed until measured. |
| 6 | School logo file types and maximum size. | PNG and JPEG, size limit to be set when the wizard is built, rejected above that limit. |

## 3. Regulatory and legal items that are not decided

Nothing in this list is implemented as if it were already known.

| Topic | What the software does until a source is confirmed |
| --- | --- |
| Required theoretical and practical hours for category B, and for any other category | Closed as a product rule. Hours belong to the school. Setup proposes 30 and 30 hours from the 3 March 2024 national training programme, and the administrator saves the values the school will use. Eligibility uses the saved programme, including after the school changes it. |
| Mandatory administrative documents | Closed as a product rule. The school owns the checklist. Setup proposes the file described in section 7, with every line removable. |
| Examination eligibility rules beyond "configured minutes and configured documents" | The engine enforces the school's saved programme only. |
| Official wilaya and commune list, including any new wilayas | Wilaya rows are reference data and may be empty at first. Commune is free text. |
| Algerian personal-data obligations, retention, and the legal basis for storing identity documents and medical documents | The application stores what the school enters, locally, with access control and backup. It does not claim compliance. A legal review is required before commercial release. |
| How long a school must keep financial records | The ledger has no purge function. |
| Whether a receipt must carry specific fiscal wording | Receipts are labeled internal school receipts. No fiscal claim is printed. |
| Telephone numbering rules | The phone field is text. A light shape check can be added later. It is not described as a legal validation. |

The application does not decide whether a school's hours or checklist match a regulation. It applies the values the administrator saved. The proposed defaults are a starting point, documented in section 7, so a school can accept them or replace them during setup.

## 4. Working assumptions about the domain

- One installation serves one driving school. Branch offices are out of scope.
- Several people share that computer through separate accounts. They do not use the application at the same time from two computers.
- School-local time is Africa/Algiers (UTC+1, no daylight saving). Stored lesson times are civil local times.
- The currency is the Algerian dinar. Display uses `DA`. Stored currency code is `DZD`. Two decimal places are stored even when cash payments are usually whole dinars, so a later tariff in centimes does not need a migration.
- A practical lesson has a vehicle. A theoretical lesson does not.
- Completed lessons count toward hours. Cancelled lessons and absences do not.
- A candidate may hold enrolments for different categories over time, and more than one historical enrolment for the same category. Only one active enrolment per candidate and category is allowed.
- Instructor availability is a warning. Overlapping bookings are an error.
- Internal printouts must not be presented as permits, licences, or government certificates.
- No candidate data, telemetry, or crash dump is sent off the computer.

## 5. Known product tensions, and how they were closed

| Tension | Resolution |
| --- | --- |
| Section 9 asks for audit logging, section 3.12 marks audit history as a later release | Write the security-sensitive events now. Ship the browser later. |
| The dashboard is P0 and reports are P1 | The dashboard shows the operational figures. PDF and spreadsheet report exports wait. |
| The accountant role is called optional, while student finance is mandatory | The role ships, because the permission table already exists. |
| Backup retention in the PRD is "suggested" | Adopted as editable defaults. |
| The PRD's data-access suggestion includes Entity Framework 6 | Repositories and Dapper are used instead. See [ADR 002](adr/002-sqlite-repository-boundary.md). |

## 7. Proposed category B defaults

These values are what setup displays. They become the school's rules only after the administrator saves the screen.

The hour figures come from the national driving-training programme fixed by the Interior Ministry's arrêté of 3 March 2024, published in Journal officiel n° 40. Article 3 sets 30 hours of theory and 30 hours of practice for categories A, B, and F. Article 6 allows at most 20 percent of the practical minimum on a simulator for those categories. Secondary write-ups of that arrêté describe the same figures. Older pages still say 25 hours of theory. The software proposes the 2024 figures and lets the school type something else.

The lesson length of 60 minutes is a scheduling default so that 30 hours is 30 lessons. The arrêté does not set the length of one lesson.

The document list mixes three sources, and the setup screen says so in a short note:

- The school file published by driving schools: residence certificate, national identity card, blood-group card, birth-certificate extract, medical certificate, identity photos, sworn statement, and sometimes a parental authorization.
- The Interior Ministry page for depositing the licence at the daïra: residence fiche, medical certificate, identity photos, blood-group card, application form, and tax stamp. The form and the stamp are not tracked as school documents.
- Law 26-09 of 12 May 2026, which replaces the 2001 road law and says the candidate provides a medical fitness certificate and negative drug-screening analyses. The drug-screening line is offered unchecked.

"Residence permit" in this product means the Algerian certificat or fiche de résidence. It does not mean a foreigner's residence card.

## 8. Risks still owned by the spike or by a person

| Risk | Owner |
| --- | --- |
| QuestPDF native binary fails to load on Windows 7 | M0. The 32-bit one does from version 2026.6.1 on, so the version is held at 2026.6.0 ([ADR 005](adr/005-document-generation-and-win7-spike.md)); a PDF made on Windows 7 is still owed. Fallback is a different `IDocumentRenderer`. |
| .NET Framework 4.8 offline installer refuses a clean Windows 7 SP1 image | M0 names the prerequisite. The installer must detect it offline. |
| Windows 7 no longer receives security patches | Stated in the installer and in the school-facing setup guide. |
| Arabic print quality on a specific school printer | Checked during M10 on at least one physical A4 printer, not only a PDF reader. |
| A school that wants different hours or documents from the proposed list | The administrator changes them in setup or in Settings. No release gate blocks on this. |
| Personal-data obligations for identity and medical files | Still a legal review before the first sale. The software stores the files locally and does not claim compliance. |
| QuestPDF paid tier if publisher revenue exceeds 1,000,000 USD | Product owner. The adapter limits the code change. |
