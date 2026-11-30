using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    [Migration(1, "Initial school schema")]
    public sealed class InitialSchema : Migration
    {
        public override void Up()
        {
            Execute.Sql(SchemaSql);
        }

        public override void Down()
        {
            Execute.Sql(@"
DROP TRIGGER IF EXISTS financial_transactions_no_delete;
DROP TRIGGER IF EXISTS financial_transactions_no_update;
DROP TRIGGER IF EXISTS financial_transactions_amount_positive;
DROP TRIGGER IF EXISTS audit_events_no_delete;
DROP TRIGGER IF EXISTS audit_events_no_update;
DROP TABLE IF EXISTS receipts;
DROP TABLE IF EXISTS financial_transactions;
DROP TABLE IF EXISTS payment_methods;
DROP TABLE IF EXISTS examinations;
DROP TABLE IF EXISTS lessons;
DROP TABLE IF EXISTS vehicle_categories;
DROP TABLE IF EXISTS vehicles;
DROP TABLE IF EXISTS instructor_availability;
DROP TABLE IF EXISTS instructor_categories;
DROP TABLE IF EXISTS instructors;
DROP TABLE IF EXISTS candidate_documents;
DROP TABLE IF EXISTS enrolments;
DROP TABLE IF EXISTS candidates;
DROP TABLE IF EXISTS programme_exam_requirements;
DROP TABLE IF EXISTS programme_document_requirements;
DROP TABLE IF EXISTS training_programmes;
DROP TABLE IF EXISTS document_types;
DROP TABLE IF EXISTS licence_categories;
DROP TABLE IF EXISTS wilayas;
DROP TABLE IF EXISTS number_sequences;
DROP TABLE IF EXISTS school_settings;
DROP TABLE IF EXISTS licence_records;
DROP TABLE IF EXISTS backup_records;
DROP TABLE IF EXISTS audit_events;
DROP TABLE IF EXISTS users;
DROP TABLE IF EXISTS role_permissions;
DROP TABLE IF EXISTS permissions;
DROP TABLE IF EXISTS roles;
");
        }

        private const string SchemaSql = @"
CREATE TABLE roles (
    id TEXT NOT NULL PRIMARY KEY,
    code TEXT NOT NULL UNIQUE,
    name_fr TEXT NOT NULL,
    name_ar TEXT NOT NULL,
    is_system INTEGER NOT NULL
);

CREATE TABLE permissions (
    id TEXT NOT NULL PRIMARY KEY,
    code TEXT NOT NULL UNIQUE
);

CREATE TABLE role_permissions (
    role_id TEXT NOT NULL,
    permission_id TEXT NOT NULL,
    PRIMARY KEY (role_id, permission_id),
    FOREIGN KEY (role_id) REFERENCES roles(id),
    FOREIGN KEY (permission_id) REFERENCES permissions(id)
);

CREATE TABLE users (
    id TEXT NOT NULL PRIMARY KEY,
    username TEXT NOT NULL UNIQUE,
    display_name TEXT NOT NULL,
    password_hash TEXT NOT NULL,
    password_salt TEXT NOT NULL,
    password_iterations INTEGER NOT NULL,
    role_id TEXT NOT NULL,
    is_active INTEGER NOT NULL,
    created_at TEXT NOT NULL,
    deactivated_at TEXT NULL,
    FOREIGN KEY (role_id) REFERENCES roles(id)
);

CREATE TABLE school_settings (
    key TEXT NOT NULL PRIMARY KEY,
    value TEXT NOT NULL
);

CREATE TABLE number_sequences (
    key TEXT NOT NULL PRIMARY KEY,
    prefix TEXT NOT NULL,
    next_value INTEGER NOT NULL,
    year INTEGER NULL
);

CREATE TABLE wilayas (
    code TEXT NOT NULL PRIMARY KEY,
    name_fr TEXT NOT NULL,
    name_ar TEXT NOT NULL,
    is_active INTEGER NOT NULL
);

CREATE TABLE licence_categories (
    id TEXT NOT NULL PRIMARY KEY,
    code TEXT NOT NULL UNIQUE,
    name_fr TEXT NOT NULL,
    name_ar TEXT NOT NULL,
    is_active INTEGER NOT NULL,
    sort_order INTEGER NOT NULL
);

CREATE TABLE document_types (
    id TEXT NOT NULL PRIMARY KEY,
    code TEXT NOT NULL UNIQUE,
    label_fr TEXT NOT NULL,
    label_ar TEXT NOT NULL,
    has_expiry INTEGER NOT NULL,
    is_active INTEGER NOT NULL
);

CREATE TABLE training_programmes (
    id TEXT NOT NULL PRIMARY KEY,
    category_id TEXT NOT NULL,
    version_label TEXT NOT NULL,
    effective_from TEXT NOT NULL,
    effective_to TEXT NULL,
    theory_minutes_required INTEGER NOT NULL,
    practical_minutes_required INTEGER NOT NULL,
    default_lesson_minutes INTEGER NOT NULL,
    is_current INTEGER NOT NULL,
    defaults_source TEXT NOT NULL,
    notes TEXT NULL,
    FOREIGN KEY (category_id) REFERENCES licence_categories(id)
);

CREATE UNIQUE INDEX ux_training_programmes_one_current
    ON training_programmes(category_id)
    WHERE is_current = 1;

CREATE TABLE programme_document_requirements (
    programme_id TEXT NOT NULL,
    document_type_id TEXT NOT NULL,
    is_mandatory INTEGER NOT NULL,
    PRIMARY KEY (programme_id, document_type_id),
    FOREIGN KEY (programme_id) REFERENCES training_programmes(id),
    FOREIGN KEY (document_type_id) REFERENCES document_types(id)
);

CREATE TABLE programme_exam_requirements (
    programme_id TEXT NOT NULL,
    exam_type TEXT NOT NULL,
    is_mandatory INTEGER NOT NULL,
    theory_minutes_required INTEGER NULL,
    practical_minutes_required INTEGER NULL,
    PRIMARY KEY (programme_id, exam_type),
    FOREIGN KEY (programme_id) REFERENCES training_programmes(id)
);

CREATE TABLE candidates (
    id TEXT NOT NULL PRIMARY KEY,
    public_code TEXT NOT NULL UNIQUE,
    family_name TEXT NOT NULL,
    given_name TEXT NOT NULL,
    arabic_family_name TEXT NULL,
    arabic_given_name TEXT NULL,
    date_of_birth TEXT NOT NULL,
    phone TEXT NOT NULL,
    address_line TEXT NOT NULL,
    wilaya_code TEXT NULL,
    commune TEXT NOT NULL,
    photo_relative_path TEXT NULL,
    status TEXT NOT NULL,
    notes TEXT NULL,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    archived_at TEXT NULL,
    FOREIGN KEY (wilaya_code) REFERENCES wilayas(code)
);

CREATE INDEX ix_candidates_name ON candidates(family_name, given_name);
CREATE INDEX ix_candidates_phone ON candidates(phone);
CREATE INDEX ix_candidates_arabic_name ON candidates(arabic_family_name, arabic_given_name);

CREATE TABLE enrolments (
    id TEXT NOT NULL PRIMARY KEY,
    public_code TEXT NOT NULL UNIQUE,
    candidate_id TEXT NOT NULL,
    category_id TEXT NOT NULL,
    programme_id TEXT NOT NULL,
    registered_on TEXT NOT NULL,
    status TEXT NOT NULL,
    notes TEXT NULL,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    FOREIGN KEY (candidate_id) REFERENCES candidates(id),
    FOREIGN KEY (category_id) REFERENCES licence_categories(id),
    FOREIGN KEY (programme_id) REFERENCES training_programmes(id)
);

CREATE INDEX ix_enrolments_candidate ON enrolments(candidate_id);
CREATE INDEX ix_enrolments_status ON enrolments(status);
CREATE INDEX ix_enrolments_programme ON enrolments(programme_id);

CREATE TABLE candidate_documents (
    id TEXT NOT NULL PRIMARY KEY,
    enrolment_id TEXT NOT NULL,
    document_type_id TEXT NOT NULL,
    status TEXT NOT NULL,
    submitted_on TEXT NULL,
    verified_on TEXT NULL,
    verified_by_user_id TEXT NULL,
    expiry_on TEXT NULL,
    comments TEXT NULL,
    file_relative_path TEXT NULL,
    file_sha256 TEXT NULL,
    updated_at TEXT NOT NULL,
    FOREIGN KEY (enrolment_id) REFERENCES enrolments(id),
    FOREIGN KEY (document_type_id) REFERENCES document_types(id),
    FOREIGN KEY (verified_by_user_id) REFERENCES users(id)
);

CREATE INDEX ix_candidate_documents_status ON candidate_documents(enrolment_id, status);

CREATE TABLE instructors (
    id TEXT NOT NULL PRIMARY KEY,
    family_name TEXT NOT NULL,
    given_name TEXT NOT NULL,
    phone TEXT NOT NULL,
    address_line TEXT NOT NULL,
    qualifications TEXT NOT NULL,
    employment_status TEXT NOT NULL,
    notes TEXT NULL
);

CREATE TABLE instructor_categories (
    instructor_id TEXT NOT NULL,
    category_id TEXT NOT NULL,
    PRIMARY KEY (instructor_id, category_id),
    FOREIGN KEY (instructor_id) REFERENCES instructors(id),
    FOREIGN KEY (category_id) REFERENCES licence_categories(id)
);

CREATE TABLE instructor_availability (
    id TEXT NOT NULL PRIMARY KEY,
    instructor_id TEXT NOT NULL,
    weekday INTEGER NOT NULL,
    starts_at TEXT NOT NULL,
    ends_at TEXT NOT NULL,
    FOREIGN KEY (instructor_id) REFERENCES instructors(id)
);

CREATE TABLE vehicles (
    id TEXT NOT NULL PRIMARY KEY,
    registration_number TEXT NOT NULL UNIQUE,
    brand TEXT NOT NULL,
    model TEXT NOT NULL,
    vehicle_type TEXT NOT NULL,
    transmission TEXT NOT NULL,
    insurance_expires_on TEXT NULL,
    inspection_expires_on TEXT NULL,
    status TEXT NOT NULL,
    notes TEXT NULL
);

CREATE TABLE vehicle_categories (
    vehicle_id TEXT NOT NULL,
    category_id TEXT NOT NULL,
    PRIMARY KEY (vehicle_id, category_id),
    FOREIGN KEY (vehicle_id) REFERENCES vehicles(id),
    FOREIGN KEY (category_id) REFERENCES licence_categories(id)
);

CREATE TABLE lessons (
    id TEXT NOT NULL PRIMARY KEY,
    enrolment_id TEXT NOT NULL,
    instructor_id TEXT NOT NULL,
    vehicle_id TEXT NULL,
    lesson_type TEXT NOT NULL,
    status TEXT NOT NULL,
    starts_at TEXT NOT NULL,
    ends_at TEXT NOT NULL,
    duration_minutes INTEGER NOT NULL,
    counts_toward_hours INTEGER NOT NULL,
    transmission TEXT NULL,
    comments TEXT NULL,
    updated_at TEXT NOT NULL,
    FOREIGN KEY (enrolment_id) REFERENCES enrolments(id),
    FOREIGN KEY (instructor_id) REFERENCES instructors(id),
    FOREIGN KEY (vehicle_id) REFERENCES vehicles(id)
);

CREATE INDEX ix_lessons_enrolment ON lessons(enrolment_id);
CREATE INDEX ix_lessons_instructor ON lessons(instructor_id, starts_at);
CREATE INDEX ix_lessons_vehicle ON lessons(vehicle_id, starts_at);
CREATE INDEX ix_lessons_starts ON lessons(starts_at);

CREATE TABLE examinations (
    id TEXT NOT NULL PRIMARY KEY,
    enrolment_id TEXT NOT NULL,
    category_id TEXT NOT NULL,
    exam_type TEXT NOT NULL,
    exam_on TEXT NOT NULL,
    centre_name TEXT NOT NULL,
    attempt_number INTEGER NOT NULL,
    result TEXT NOT NULL,
    comments TEXT NULL,
    recorded_by_user_id TEXT NOT NULL,
    created_at TEXT NOT NULL,
    UNIQUE (enrolment_id, exam_type, attempt_number),
    FOREIGN KEY (enrolment_id) REFERENCES enrolments(id),
    FOREIGN KEY (category_id) REFERENCES licence_categories(id),
    FOREIGN KEY (recorded_by_user_id) REFERENCES users(id)
);

CREATE INDEX ix_examinations_enrolment ON examinations(enrolment_id, exam_type);

CREATE TABLE payment_methods (
    id TEXT NOT NULL PRIMARY KEY,
    code TEXT NOT NULL UNIQUE,
    label_fr TEXT NOT NULL,
    label_ar TEXT NOT NULL,
    is_active INTEGER NOT NULL
);

CREATE TABLE financial_transactions (
    id TEXT NOT NULL PRIMARY KEY,
    public_code TEXT NOT NULL UNIQUE,
    enrolment_id TEXT NULL,
    kind TEXT NOT NULL,
    charge_code TEXT NULL,
    amount_minor INTEGER NOT NULL,
    effect TEXT NOT NULL,
    currency_code TEXT NOT NULL DEFAULT 'DZD',
    occurred_on TEXT NOT NULL,
    payment_method_id TEXT NULL,
    external_reference TEXT NULL,
    reverses_transaction_id TEXT NULL,
    recorded_by_user_id TEXT NOT NULL,
    notes TEXT NULL,
    created_at TEXT NOT NULL,
    FOREIGN KEY (enrolment_id) REFERENCES enrolments(id),
    FOREIGN KEY (payment_method_id) REFERENCES payment_methods(id),
    FOREIGN KEY (reverses_transaction_id) REFERENCES financial_transactions(id),
    FOREIGN KEY (recorded_by_user_id) REFERENCES users(id)
);

CREATE UNIQUE INDEX ux_financial_transactions_one_reversal
    ON financial_transactions(reverses_transaction_id)
    WHERE reverses_transaction_id IS NOT NULL;

CREATE INDEX ix_financial_transactions_enrolment
    ON financial_transactions(enrolment_id, occurred_on);

CREATE TRIGGER financial_transactions_amount_positive
BEFORE INSERT ON financial_transactions
WHEN NEW.amount_minor <= 0
BEGIN
    SELECT RAISE(ABORT, 'amount_minor must be positive');
END;

CREATE TRIGGER financial_transactions_no_delete
BEFORE DELETE ON financial_transactions
BEGIN
    SELECT RAISE(ABORT, 'financial transactions cannot be deleted');
END;

CREATE TRIGGER financial_transactions_no_update
BEFORE UPDATE ON financial_transactions
BEGIN
    SELECT RAISE(ABORT, 'financial transactions cannot be updated');
END;

CREATE TABLE receipts (
    id TEXT NOT NULL PRIMARY KEY,
    transaction_id TEXT NOT NULL UNIQUE,
    public_number TEXT NOT NULL UNIQUE,
    language TEXT NOT NULL,
    pdf_relative_path TEXT NOT NULL,
    issued_at TEXT NOT NULL,
    issued_by_user_id TEXT NOT NULL,
    FOREIGN KEY (transaction_id) REFERENCES financial_transactions(id),
    FOREIGN KEY (issued_by_user_id) REFERENCES users(id)
);

CREATE TABLE audit_events (
    id TEXT NOT NULL PRIMARY KEY,
    occurred_at TEXT NOT NULL,
    user_id TEXT NULL,
    operation TEXT NOT NULL,
    entity_type TEXT NOT NULL,
    entity_id TEXT NOT NULL,
    summary TEXT NOT NULL,
    FOREIGN KEY (user_id) REFERENCES users(id)
);

CREATE TRIGGER audit_events_no_delete
BEFORE DELETE ON audit_events
BEGIN
    SELECT RAISE(ABORT, 'audit events cannot be deleted');
END;

CREATE TRIGGER audit_events_no_update
BEFORE UPDATE ON audit_events
BEGIN
    SELECT RAISE(ABORT, 'audit events cannot be updated');
END;

CREATE TABLE backup_records (
    id TEXT NOT NULL PRIMARY KEY,
    kind TEXT NOT NULL,
    path TEXT NOT NULL,
    size_bytes INTEGER NOT NULL,
    sha256 TEXT NOT NULL,
    created_at TEXT NOT NULL,
    verified_at TEXT NULL
);

CREATE TABLE licence_records (
    id TEXT NOT NULL PRIMARY KEY,
    licence_id TEXT NOT NULL,
    licensee_name TEXT NOT NULL,
    payload_sha256 TEXT NOT NULL,
    machine_fingerprint TEXT NOT NULL,
    activated_at TEXT NOT NULL,
    status TEXT NOT NULL
);
";
    }
}
