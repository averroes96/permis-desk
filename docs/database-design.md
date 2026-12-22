# Database design

Status: approved on 30 November 2026. The first migration creates this schema. Later changes are new migrations. Applied migrations are not edited.

Updated on 14 December 2026 for migrations 4 and 5: exam phases, exam sessions, the delegation file, and the candidate's sex and place of birth. Updated on 15 December 2026 for migrations 6 and 7: sessions reopened before their exam day, and the parental authorization mandatory under 18. Section 11 lists every migration.

The engine is SQLite. Types below are the logical types. SQLite stores them as INTEGER, TEXT, or BLOB. Boolean values are INTEGER 0 or 1. Instants and civil date-times are ISO-8601 text in school-local time (`YYYY-MM-DDTHH:MM:SS`). Calendar dates are `YYYY-MM-DD`. Money is an INTEGER count of centimes.

Primary keys are GUID text (`xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`). Human-facing numbers are separate columns generated from `number_sequences`.

Foreign keys are declared and enforced with `PRAGMA foreign_keys = ON`.

## 1. Relationship overview

```mermaid
erDiagram
  candidates ||--o{ enrolments : has
  licence_categories ||--o{ training_programmes : versions
  training_programmes ||--o{ enrolments : binds
  enrolments ||--o{ candidate_documents : requires
  enrolments ||--o{ lessons : schedules
  enrolments ||--o{ examinations : attempts
  enrolments ||--o{ financial_transactions : ledger
  instructors ||--o{ lessons : teaches
  vehicles ||--o{ lessons : assigned
  users ||--o{ financial_transactions : records
  financial_transactions ||--o| receipts : may_issue
  financial_transactions ||--o| financial_transactions : reverses
  licence_categories ||--o{ exam_sessions : examines
  exam_sessions ||--|{ exam_session_lists : splits_into
  exam_session_lists ||--o{ examinations : lists
```

A candidate has many enrolments over time. Each enrolment has its own programme version, documents, lessons, examinations, and ledger.

An exam session is one exam day at one centre for one category. Its candidates are split into numbered lists, as on the official Model 01. An examination booked through a session points at its list.

## 2. Identity and access

### users

| Column | Notes |
| --- | --- |
| id | PK |
| username | Unique, used at sign-in |
| display_name | |
| password_hash | PBKDF2-HMAC-SHA256 |
| password_salt | |
| password_iterations | |
| role_id | FK roles |
| is_active | |
| created_at | |
| deactivated_at | Nullable |
| must_change_password | 1 when the manager created the account or set its password: the person chooses their own at the next sign-in, which clears it (migration 8) |
| instructor_id | Nullable FK instructors. Links a Moniteur account to its instructor record, so its planning shows only its own lessons. Cleared when the role changes to another one (migration 8) |

### roles

| Column | Notes |
| --- | --- |
| id | PK |
| code | `owner`, `receptionist`, `instructor`, `accountant` |
| name_fr, name_ar | |
| is_system | System roles can have their permissions edited, except the lock-out guard in the architecture document |

### permissions

| Column | Notes |
| --- | --- |
| id | PK |
| code | Stable token such as `candidates.write`, `finance.reverse`, `backup.restore` |

Seeded permissions, and the roles that hold them:

| Code | What it allows | owner | receptionist | instructor | accountant |
| --- | --- | --- | --- | --- | --- |
| `candidates.read` | Candidates screen and files | ✓ | ✓ | ✓ | ✓ (migration 8) |
| `candidates.write` | Create, edit, archive a candidate; delegation file | ✓ | ✓ | | |
| `documents.write` | Attach, receive, validate a candidate's documents | ✓ | ✓ | | |
| `schedule.write` | Book and move lessons | ✓ | ✓ | | |
| `lessons.record` | Status and comments of a lesson | ✓ | | ✓ | |
| `exams.manage` | Exam sessions, enrolment on a list, results, withdrawal (migration 8) | ✓ | ✓ | | |
| `phase.override` | Move a candidate's phase by hand (migration 8) | ✓ | | | |
| `finance.read` | Caisse, balances, receipts, statements | ✓ | ✓ | | ✓ |
| `finance.write` | Payments and charges | ✓ | ✓ | | ✓ |
| `finance.reverse` | Reversing a ledger line | ✓ | | | ✓ |
| `programmes.manage`, `users.manage`, `settings.manage`, `backup.create`, `backup.restore` | Paramètres | ✓ | | | |

### role_permissions

Composite primary key `(role_id, permission_id)`.

There is no per-user permission override in the first release, and no screen yet to edit a role's permissions: they are the seed above.

## 3. School settings and sequences

### school_settings

One row per key.

| Column | Notes |
| --- | --- |
| key | PK. See the list below |
| value | Text |

Keys in use:

| Key | Meaning |
| --- | --- |
| `school.name`, `school.address_line`, `school.commune`, `school.phone`, `school.email`, `school.logo_path` | School profile from the setup wizard |
| `school.wilaya` | Free text, as typed in the wizard: a French name, a number, or an Arabic name. The official forms print it in Arabic through `Wilayas.Arabic` in `OfficialForms.cs`, which recognises the 58 wilayas by French name or number and keeps anything else as typed |
| `ui.language`, `ui.idle_lock_minutes` | Interface language and idle lock delay |
| `backup.folder`, `backup.daily_retention`, `backup.weekly_retention`, `backup.monthly_retention` | Backup target and retention |
| `docs.receipt_prefix` | Prefix of receipt numbers |
| `exam.max_per_list` | Rows per exam session list (Model 01). Default 15, added by migration 4 |
| `school.approval_number` | The ministry approval number (Paramètres › L'école). Printed under the school name on receipts and the account statement when set |
| `exam.default_centre` | The exam centre a new session starts with (Paramètres › Examens). Empty means the centre of the session shown |
| `backup.failed_at`, `backup.failure` | When the last backup failed and why (`backup.failure.folder` or `backup.failure.other`). Both empty once a backup works again. The home screen and Paramètres › Sauvegarde show them |
| `exam.require_paid` | `1` when every exam needs the account settled first. The circulation exam always does, whatever this says: no licence without full payment. Absent means `0` |
| `forms.training_card_from_app` | `0` when the school writes the Annex 04 history by hand: the lessons, exams and instructor are then printed empty (Paramètres › Examens). Absent or `1` means the app fills them |
| `app.schema_version` | The last migration applied, kept in step by each migration since migration 3 |

### number_sequences

| Column | Notes |
| --- | --- |
| key | PK. `candidate`, `enrolment`, `receipt`, `transaction` |
| prefix | |
| next_value | INTEGER |
| year | Reset policy is per key. Candidate codes include the year. |

Candidate public codes look like `AE-2026-000123`. The prefix is a setting. The year and the counter are data.

### wilayas

Created by the first migration and still empty. No code reads or writes it. The Arabic wilaya names the official forms need come from the `Wilayas` class in the application layer, not from this table.

| Column | Notes |
| --- | --- |
| code | PK, text |
| name_fr, name_ar | |
| is_active | |

Commune is free text on the candidate and on the school profile in the first release. The wilaya is free text on the school profile (`school.wilaya`).

## 4. Programmes

### licence_categories

| Column | Notes |
| --- | --- |
| id | PK |
| code | Unique. Seed row `B` |
| name_fr, name_ar | |
| is_active | |
| sort_order | |

No table, check constraint, or query treats `B` as the only category.

### training_programmes

A category has many versions. An enrolment points at one version and keeps that pointer if a newer version is published later.

| Column | Notes |
| --- | --- |
| id | PK |
| category_id | FK |
| version_label | For example `2026-01` |
| effective_from | Date |
| effective_to | Nullable |
| theory_minutes_required | INTEGER. Proposed default for category B: 1800 (30 hours). The setup screen shows this figure and saves whatever the administrator confirms. |
| practical_minutes_required | INTEGER. Proposed default for category B: 1800 (30 hours), same confirmation step. |
| default_lesson_minutes | INTEGER. Proposed default: 60. The 2024 programme states hourly volume, not the length of one booking. |
| theory_price_minor | INTEGER, centimes. Starts at 1 000 000 (10 000 DA) for every programme; 0 means no price. The price of the theory part (migration 9). |
| practical_price_minor | INTEGER, centimes. Starts at 2 400 000 (24 000 DA). The price of the practical part. Together with the theory price, what every enrolment of this version owes (see `enrolment_balances`). |
| is_current | At most one current row per category |
| defaults_source | `proposed` until the administrator saves the setup screen, then `school`. Later edits stay `school`. |
| notes | |

### programme_document_requirements

| Column | Notes |
| --- | --- |
| programme_id | FK |
| document_type_id | FK |
| is_mandatory | |

Primary key `(programme_id, document_type_id)`.

### programme_exam_requirements

| Column | Notes |
| --- | --- |
| programme_id | FK |
| exam_type | `code`, `manoeuvres` or `circulation`. Each programme has one row per type |
| is_mandatory | |
| theory_minutes_required | Nullable. Theory minutes needed before this exam. NULL means no theory-hour requirement |
| practical_minutes_required | Nullable. Same for practical minutes |

Primary key `(programme_id, exam_type)`.

Hours gate an exam only through these two columns. The programme totals in `training_programmes` are shown as progress but no longer block an exam on their own. Schools in Algeria book exams by phase, not by counted hours, so the default is no hour requirement. Migration 4 copied the programme totals into the requirement rows of programmes the school had confirmed (`defaults_source = 'school'`), so a school that relied on the hour rule keeps it.

### document_types

| Column | Notes |
| --- | --- |
| id | PK |
| code | Unique |
| label_fr, label_ar | Schools may add rows |
| has_expiry | |
| is_active | |

Setup proposes the checklist below for a category B enrolment file. The administrator unchecks, renames, or adds lines before the programme is saved. Settings can change the list later. A new programme version keeps the checklist that was in force for enrolments already opened.

Proposed as mandatory for the school file:

| Code | French label | Arabic label | Why it is on the list |
| --- | --- | --- | --- |
| residence_certificate | Certificat de résidence | شهادة الإقامة | Usual school file. This is the commune residence certificate (fiche or certificat de résidence), not a foreign residence permit. |
| national_id_copy | Copie de la carte nationale d'identité | نسخة من بطاقة التعريف الوطني | Usual school file. |
| blood_group_card | Copie de la carte de groupe sanguin | نسخة من بطاقة فصيلة الدم | Usual school file, and also listed by the Interior Ministry for the licence application. |
| birth_certificate | Extrait de naissance | شهادة الميلاد | Usual school file. |
| medical_certificate | Certificat médical d'aptitude à la conduite | شهادة طبية | Usual school file, and listed by the Interior Ministry. |
| identity_photos | Photos d'identité | صور شمسية | Schools and the licence application both ask for photos. The number of prints is a note the school edits. One school publishes 7; the Interior Ministry page shows 2 for the licence deposit. |
| sworn_statement | Déclaration sur l'honneur | تصريح شرفي | Usual school file. |

Proposed as available, and not mandatory, until the school turns them on:

| Code | French label | Arabic label | Why it is optional |
| --- | --- | --- | --- |
| parental_authorization | Autorisation parentale | تصريح أبوي | Optional in the programme, but mandatory for a candidate under 18 whatever the programme says (migration 7, see `candidate_document_requirements`). |
| drug_screening | Analyses de dépistage | تحاليل الكشف عن المخدرات | Law 26-09 of 12 May 2026 says a candidate must present negative drug-screening analyses. Schools do not all collect this the same way yet, so the line is present and unchecked. |

A tax stamp and the daïra application form are part of the government deposit, not of the school's training file. They are not seeded as candidate documents.

The March 2024 programme allows a category B school to place up to 20 percent of the practical hours (6 hours out of the proposed 30) on a simulator, with the rest on a real vehicle. The first release keeps one practical-hour total. The school decides whether a simulator session is recorded as a practical lesson that counts. A separate simulator quota is not a first-release rule.

## 5. People and enrolments

### candidates

| Column | Notes |
| --- | --- |
| id | PK |
| public_code | Unique |
| family_name, given_name | |
| arabic_family_name, arabic_given_name | Nullable |
| date_of_birth | |
| birth_place | Nullable text, added by migration 5. Printed on the Annex 04 training card after the birth date |
| sex | Nullable. `M` or `F`, added by migration 4. Model 01 counts candidates examined and passed by sex |
| phone | Text. Validation is a product rule, not a legal format |
| address_line | |
| wilaya_code | Nullable FK wilayas. Never written: no screen asks for it |
| commune | Text |
| photo_relative_path | Nullable |
| status | `active` or `archived` |
| notes | |
| created_at, updated_at, archived_at | |

Archiving hides the person from the default list. It does not delete enrolments or money.

### enrolments

| Column | Notes |
| --- | --- |
| id | PK |
| public_code | Unique |
| candidate_id | FK |
| category_id | FK, copied from the programme for direct filtering |
| programme_id | FK training_programmes |
| registered_on | Date |
| status | `draft`, `active`, `training_complete`, `exam_ready`, `passed`, `closed`, `suspended`, `archived` |
| phase | `code`, `manoeuvres`, `circulation` or `licensed`. Not null, default `code`. Added by migration 4 |
| delegation_file_number | Nullable. The number the delegation gives the candidate's file (رقم التسجيل), printed on Model 01 and Annex 04 |
| delegation_filed_on | Nullable date the file was deposited at the delegation |
| school_registered_on | Nullable date (yyyy-MM-dd), added by migration 12. The "registered at the school" date printed on Annex 04, typed by the manager. Empty means the day the candidate's file was created (`candidates.created_at`). `registered_on` is unrelated and unchanged |
| notes | |
| created_at, updated_at | |

`exam_ready` is set when an exam is booked, alone or on a session list, after the eligibility check passes. `passed` is set when the phase reaches `licensed`; moving the phase back from `licensed` returns the status to `active`. A second `active` enrolment for the same candidate and category is rejected by the application service. Historical enrolments in terminal statuses stay.

#### Phases

The Algerian licence is three exams taken in order: code (highway code, theory), manoeuvres (marche arrière), then circulation (marche avant, on the road). `phase` is the exam the candidate is preparing.

```mermaid
stateDiagram-v2
  [*] --> code
  code --> manoeuvres : code passed
  manoeuvres --> circulation : manoeuvres passed
  circulation --> licensed : circulation passed
```

- Only the exam of the current phase can be booked or recorded as passed. Eligibility refuses any other type with `exam.phase`.
- A pass moves the phase on, in the same transaction that records the result.
- A fail or an absence keeps the phase. The candidate retakes the same exam.
- Staff can also set the phase by hand, for exams passed before the school used the application. That writes an `enrolment.phase` audit event with the old and new phase.
- Migration 4 set the phase of existing enrolments from the exams they had already passed.

### candidate_documents

Documents belong to the enrolment, because the requirement set belongs to the programme version. When a receptionist opens a new enrolment, the application may copy a previous file reference into a new document row. The rows stay independent.

| Column | Notes |
| --- | --- |
| id | PK |
| enrolment_id | FK |
| document_type_id | FK |
| status | `missing`, `submitted`, `under_review`, `validated`, `rejected`, `expired` |
| submitted_on | Nullable |
| verified_on | Nullable |
| verified_by_user_id | Nullable FK users |
| expiry_on | Nullable |
| comments | |
| file_relative_path | Nullable |
| file_sha256 | Nullable |
| updated_at | |

A daily check inside the application marks a validated document `expired` when `expiry_on` is before today. Eligibility treats `expired` as not satisfied.

#### enrolment_prices

The price of one candidate's course, when it differs from its programme's. Added by migration 11. Rows are never updated or deleted (triggers), like the ledger: the latest row is the price in force, and a receipt that is printed again looks for the price at the time it was issued.

| Column | Notes |
| --- | --- |
| id | PK |
| enrolment_id | FK enrolments |
| price_minor | The course price from this moment, in centimes, above zero |
| previous_minor | The price before this change, to show "from → to" |
| is_custom | 1 for a price agreed with the candidate, 0 when the programme's own price was put back |
| note | Why, when the person said |
| set_by_user_id | FK users |
| created_at | `YYYY-MM-DDTHH:MM:SS`; ties are ordered by rowid |

A price can change as often as needed while the enrolment is open (draft, active, training_complete, exam_ready or suspended, for an active candidate) and its phase is not `licensed`. A new price must be above what the candidate has already paid, once extra charges and discounts are counted: `paid_minor + discount_minor - extra_minor`. That keeps a balance above zero; the application refuses the change otherwise, and the store checks it again inside the transaction. Each change also writes an `enrolment.price` audit event (`entity_type = 'enrolment'`) with `{"from":3400000,"to":3000000,"custom":true,"note":"…"}`.

#### enrolment_balances (view)

What each enrolment owes, read by every balance in the application (the Caisse, the candidate file, the board, the home screen, receipts, statements, the exam rules). Added by migration 10.

| Column | Notes |
| --- | --- |
| enrolment_id | |
| programme_minor | The price of the course owed from the enrolment: the latest row of `enrolment_prices` when a price was agreed with the candidate (migration 11), else the theory plus practical price of the programme version the enrolment points at, which is the price when it enrolled. A later change of the programme's price applies to new enrolments |
| standard_minor | The programme's own price, whatever was agreed with this candidate (migration 11) |
| is_custom | 1 when the latest row of `enrolment_prices` is a price agreed with the candidate, 0 when the programme's price is in force (migration 11) |
| extra_minor | Charges other than the programme's parts, net of their reversals |
| discount_minor | Discounts, net of their reversals |
| paid_minor | Payments less refunds, net of their reversals |
| balance_minor | `programme_minor + extra_minor - discount_minor - paid_minor` |

A balance is owed from the enrolment's `registered_on`; after 30 days unpaid it is late on the home screen and in the Caisse. The licence exam and the move to "licensed" need it at zero or below.

#### candidate_document_requirements (view)

Whether each document row is mandatory, in one place. Added by migration 7.

| Column | Notes |
| --- | --- |
| document_id | candidate_documents.id |
| enrolment_id | |
| is_mandatory | `1` when the programme says so, or when the document is `parental_authorization` and the candidate is under 18 today (`date_of_birth > date('now', 'localtime', '-18 years')`) |

Every query that counts missing documents reads this view: the candidate file, the board, exam eligibility, the home screen and the office report. The parental authorization stops blocking on the candidate's 18th birthday without any write.

## 6. Instructors and vehicles

### instructors

| Column | Notes |
| --- | --- |
| id | PK |
| family_name, given_name | |
| phone, address_line | |
| qualifications | Text |
| employment_status | `active`, `inactive` |
| notes | |

### instructor_categories

Primary key `(instructor_id, category_id)`.

### instructor_availability

Optional weekly windows. A lesson outside a window produces a warning. It does not block. Double-booking does block.

| Column | Notes |
| --- | --- |
| id | PK |
| instructor_id | FK |
| weekday | 0 Monday through 6 Sunday |
| starts_at | Time |
| ends_at | Time |

### vehicles

| Column | Notes |
| --- | --- |
| id | PK |
| registration_number | Unique |
| brand, model | |
| vehicle_type | Text, school-defined |
| transmission | `manual` or `automatic` |
| insurance_expires_on | Nullable |
| inspection_expires_on | Nullable |
| status | `available`, `in_use`, `under_maintenance`, `unavailable` |
| notes | |

The dashboard and scheduling screen warn when insurance or inspection expires within 30 days or is already past. The 30-day window is a setting.

### vehicle_categories

Primary key `(vehicle_id, category_id)`.

A practical lesson's vehicle must be allowed for the enrolment's category, and its transmission is recorded on the lesson so a later change to the vehicle does not rewrite history.

## 7. Lessons and examinations

### lessons

| Column | Notes |
| --- | --- |
| id | PK |
| enrolment_id | FK |
| instructor_id | FK |
| vehicle_id | Nullable. Required by the application when `lesson_type` is `practical` |
| lesson_type | `theory` or `practical` |
| status | `scheduled`, `completed`, `cancelled`, `candidate_absent`, `instructor_absent` |
| starts_at, ends_at | School-local date-time. `ends_at` is exclusive for overlap tests |
| duration_minutes | Stored so a later edit of the clock times is an explicit change |
| counts_toward_hours | 1 only when status is `completed` |
| transmission | Nullable copy for practical lessons |
| comments | |
| updated_at | |

Overlap rule, enforced in the application service inside the same transaction that inserts or updates: two lessons conflict when their intervals overlap and they share an enrolment, an instructor, or a non-null vehicle, and both statuses are `scheduled` or `completed`. Cancelled and absent lessons do not occupy the slot.

Completed minutes for an enrolment are the sum of `duration_minutes` of rows with `counts_toward_hours = 1`, split by `lesson_type`.

### examinations

| Column | Notes |
| --- | --- |
| id | PK |
| enrolment_id | FK |
| category_id | FK |
| exam_type | `code`, `manoeuvres` or `circulation`. Migration 4 renamed `theory` to `code` and `practical` to `circulation` |
| exam_on | Date |
| centre_name | Text |
| attempt_number | INTEGER, unique per `(enrolment_id, exam_type, attempt_number)` |
| result | `pending`, `passed`, `failed`, `absent`, `cancelled` |
| comments | |
| recorded_by_user_id | FK |
| created_at | |
| session_list_id | Nullable FK exam_session_lists. Set when the exam was booked through a session. Added by migration 4 |
| list_position | Nullable INTEGER, the row on that list (Model 01 numbering) |

Creating a `pending` or `passed` attempt runs the eligibility service. It refuses an exam that is not the enrolment's current phase, missing or expired mandatory documents, and missing hours when the requirement row sets some. A failed eligibility check aborts the insert. `cancelled` attempts do not consume eligibility and do not count as a failed result. `absent` keeps the phase like a fail; Model 01 counts it as not examined.

A `pending` examination that is on a session list can be withdrawn: the row is deleted. Any other examination row is kept.

### exam_sessions

One exam day at one centre for one licence category. Added by migration 4.

| Column | Notes |
| --- | --- |
| id | PK |
| category_id | FK licence_categories |
| centre_name | Text |
| deposit_on | Nullable date the list was deposited at the delegation |
| exam_on | Date |
| inspector_name | Nullable. Printed on Model 01 |
| status | `draft` (no deposit date), `deposited`, `completed` (no pending exam left). Kept up to date by the store when the session is saved and when a result is recorded |
| notes | |
| created_by_user_id | FK users |
| created_at, updated_at | |

### exam_session_lists

The numbered lists of a session, one per vehicle on the official Model 01. Added by migration 4.

| Column | Notes |
| --- | --- |
| id | PK |
| session_id | FK exam_sessions |
| list_number | INTEGER, unique per session |
| vehicle_id | Nullable FK vehicles. Not set by the application yet |
| instructor_id | Nullable FK instructors. Not set by the application yet |

Enrolling a candidate in a session runs in one transaction. It checks that the session is not completed, that the category matches, that the candidate is not already on it, and that the exam is eligible. Then it puts the candidate on the first list with room, or opens the next list. A list holds at most `exam.max_per_list` candidates. The examination is inserted as `pending` with the next attempt number and its list position.

## 8. Ledger

Student finance is a ledger. The first release writes only student-related kinds. The table is wider on purpose.

### payment_methods

| Column | Notes |
| --- | --- |
| id | PK |
| code | Seed `cash`, `bank_transfer` |
| label_fr, label_ar | |
| is_active | |

### financial_transactions

| Column | Notes |
| --- | --- |
| id | PK |
| public_code | Unique |
| enrolment_id | Nullable FK. Required for every kind the first release can write |
| kind | `charge`, `discount`, `payment`, `refund`, `reversal`. Reserved for later, and rejected by the application until that phase: `instructor_payment`, `salary`, `expense` |
| charge_code | Nullable. Offered: `extra_lesson`, `registration_fee`, `other`. Older lines may carry `theory_training`, `practical_training` or `training_package`: the programme price already counts them, so `enrolment_balances` leaves them (and their reversals) out |
| amount_minor | INTEGER, strictly greater than 0. Centimes. 1 DZD = 100 centimes |
| effect | `increase_balance` or `decrease_balance` |
| currency_code | `DZD` |
| occurred_on | Date |
| payment_method_id | Nullable FK, required for `payment` and `refund` |
| external_reference | Nullable |
| reverses_transaction_id | Nullable FK to this table |
| recorded_by_user_id | FK |
| notes | |
| created_at | |

Effects of the implemented kinds:

| Kind | Effect on amount owed |
| --- | --- |
| charge | increase_balance |
| discount | decrease_balance |
| payment | decrease_balance |
| refund | increase_balance |
| reversal | the opposite effect of the row it reverses, same amount |

Outstanding balance for an enrolment is the sum of signed amounts: `increase_balance` adds, `decrease_balance` subtracts. It is not stored as a mutable column.

A reversal points at one prior row, and each row can be reversed only once. The application inserts the reversal in the same transaction that records why. It does not update the original amount.

SQLite triggers, created in the first migration:

- `BEFORE DELETE` on `financial_transactions` raises `ABORT`.
- `BEFORE UPDATE` on `financial_transactions` raises `ABORT`.

Receipts and audit rows are separate inserts, so the ledger row never needs a later update.

### receipts

| Column | Notes |
| --- | --- |
| id | PK |
| transaction_id | FK, unique. Only `payment` and `refund` rows get receipts |
| public_number | Unique, from `number_sequences` |
| language | `fr` or `ar`, the language of the first print. A reprint keeps the number but uses the language asked for; a print in the other language is written beside the first file (`REC-12-ar.pdf`) |
| pdf_relative_path | |
| issued_at | |
| issued_by_user_id | FK |

A replacement receipt after a reversal is a new payment or refund row and a new receipt. The old PDF file stays on disk.

## 9. Audit, backup metadata, licence

### audit_events

Written in the first release for financial reversals, user and role changes, programme publication, backup restore, and licence activation. Since migration 4 it also records phases set by hand (`enrolment.phase`). A general audit browser is a later release. The table is created now.

Since 15 December 2026 it also holds the candidate's history, shown in the "Modifier le candidat" panel. These rows have `entity_type = 'candidate'` and `entity_id` = the candidate id:

| operation | summary |
| --- | --- |
| `candidate.create` | `{"enrolment":"EN-0099","category":"B"}`, the enrolment opened with the file |
| `candidate.update` | `{"changes":[{"field":"phone","before":"…","after":"…"}]}`, one entry per field changed; dates are `YYYY-MM-DD`, a photo change has empty values. Nothing is written when nothing changed |
| `candidate.enrol` | `{"enrolment":"EN-0120","category":"A"}`, a later enrolment |
| `candidate.archive`, `candidate.restore` | `{}` |

Candidates created before that date have no rows until their next change.

Paramètres writes these too:

| operation | entity_type | summary |
| --- | --- | --- |
| `school.update` | `school` | `{}`, the school's details or receipt prefix saved |
| `user.create` | `user` | `{"username":"nadia","role":"receptionist"}` |
| `user.password` | `user` | `{}`, a new password set by the manager (provisional); `{"own":true}`, the person chose their own |
| `user.instructor` | `user` | `{"instructor":"<id>"}`, or `null` when unlinked |
| `user.role` | `user` | `{"from":"receptionist","to":"owner"}` |
| `user.activate`, `user.deactivate` | `user` | `{}` |

The school always keeps one active `owner`: the last one cannot be deactivated or given another role, and nobody deactivates their own account.

The receipt prefix edited in Paramètres › L'école is `number_sequences.prefix` for the `receipt` key, the one receipt numbers are built from. The older `docs.receipt_prefix` setting is not read.

| Column | Notes |
| --- | --- |
| id | PK |
| occurred_at | |
| user_id | Nullable FK, null only for system actions such as the expiry sweep |
| operation | Text token |
| entity_type | |
| entity_id | Text |
| summary | JSON text. No secrets, no password hashes |

`BEFORE DELETE` and `BEFORE UPDATE` on `audit_events` raise `ABORT`.

### backup_records

| Column | Notes |
| --- | --- |
| id | PK |
| kind | `automatic_daily`, `automatic_weekly`, `automatic_monthly`, `manual`, `pre_restore`, `pre_upgrade` |
| path | |
| size_bytes | |
| sha256 | |
| created_at | |
| verified_at | Nullable until the checksum is confirmed |

### licence_records

| Column | Notes |
| --- | --- |
| id | PK |
| licence_id | From the signed payload |
| licensee_name | |
| payload_sha256 | |
| machine_fingerprint | |
| activated_at | |
| status | `active`, `replaced` |

The signed file also remains on disk under `Licence\`. The table is a local record of what was accepted. Verification always re-checks the file signature.

## 10. Indexes

- `candidates(public_code)`, `candidates(family_name, given_name)`, `candidates(phone)`, `candidates(arabic_family_name, arabic_given_name)`
- `enrolments(candidate_id)`, `enrolments(status)`, `enrolments(programme_id)`
- `lessons(enrolment_id)`, `lessons(instructor_id, starts_at)`, `lessons(vehicle_id, starts_at)`, `lessons(starts_at)`
- `examinations(enrolment_id, exam_type)`, `examinations(session_list_id, list_position)`
- `exam_sessions(exam_on)`; `exam_session_lists(session_id, list_number)` is unique
- `financial_transactions(enrolment_id, occurred_on)`
- `candidate_documents(enrolment_id, status)`

Search at 10,000 candidates is a measured target, not something these indexes guarantee by themselves. The measurement is part of the Windows test pass.

## 11. Migration policy

Migrations are FluentMigrator classes in `src/AutoEcole.Data.Sqlite/Migrations`:

| Version | Class | What it does |
| --- | --- | --- |
| 1 | `InitialSchema` | Creates the schema in sections 2 to 9 |
| 2 | `SeedReferenceData` | Roles, permissions, payment methods, category B, the proposed 30-hour / 30-hour programme, and the document checklist in section 4. Setup copies those proposals into the school's current programme when the administrator confirms the screen |
| 3 | `SchemaVersion` | Adds the `app.schema_version` setting. School rows are left in place |
| 4 | `ExamPhasesAndSessions` | Exam phases, the delegation file, `candidates.sex`, exam sessions and their lists; converts existing exams and requirements to the three exam types and sets each enrolment's phase; adds `exam.max_per_list` |
| 5 | `CandidateBirthPlace` | Adds `candidates.birth_place` |
| 6 | `ReopenFutureSessions` | Data only: sessions marked `completed` whose exam day is still ahead go back to `draft` or `deposited` |
| 7 | `ParentalAuthorizationUnder18` | Creates the `candidate_document_requirements` view |
| 8 | `RolesEnforced` | Adds `users.must_change_password` and `users.instructor_id`; adds the `exams.manage` and `phase.override` permissions; gives the Comptable `candidates.read` |
| 9 | `ProgrammePrices` | Adds `training_programmes.theory_price_minor` and `practical_price_minor` |
| 10 | `ProgrammeBalances` | Creates the `enrolment_balances` view |
| 11 | `CoursePrices` | Creates `enrolment_prices` (append-only) and replaces the `enrolment_balances` view with one that reads the agreed price |
| 12 | `SchoolRegistrationDate` | Adds `enrolments.school_registered_on`, the Annex 04 registration date |

- Migrations 3 to 12 also set `app.schema_version`.
- Each migration has a `Down` that reverses it.
- Migrations 4 to 12 only add columns, tables and a view, or change data, so SQLite never has to rebuild a table.
- The `wilayas` table stays empty. No seed is planned while the official forms take wilaya names from code.
- A migration that has been applied in any shared build is immutable.
- Upgrade runs migrations after the pre-upgrade backup.
- Tests apply the full chain to an empty file on every run.

## 12. Files outside the database

The database stores relative paths. Bytes live under `Documents\`. Orphan files are reported by the backup verifier when a path is missing. The application does not silently delete a file that is still referenced, and it does not delete a ledger-related PDF when a receipt is reversed.
