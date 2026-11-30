using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    [Migration(2, "Reference roles, category B proposal, and payment methods")]
    public sealed class SeedReferenceData : Migration
    {
        public override void Up()
        {
            Execute.Sql(SeedSql);
        }

        public override void Down()
        {
            Execute.Sql(@"
DELETE FROM programme_exam_requirements;
DELETE FROM programme_document_requirements;
DELETE FROM training_programmes;
DELETE FROM document_types;
DELETE FROM licence_categories;
DELETE FROM payment_methods;
DELETE FROM role_permissions;
DELETE FROM permissions;
DELETE FROM roles;
DELETE FROM number_sequences;
DELETE FROM school_settings;
");
        }

        private const string SeedSql = @"
INSERT INTO roles (id, code, name_fr, name_ar, is_system) VALUES
('11111111-1111-4111-8111-111111111111', 'owner', 'Responsable', 'المسؤول', 1),
('22222222-2222-4222-8222-222222222222', 'receptionist', 'Accueil', 'الاستقبال', 1),
('33333333-3333-4333-8333-333333333333', 'instructor', 'Moniteur', 'المدرب', 1),
('44444444-4444-4444-8444-444444444444', 'accountant', 'Comptable', 'المحاسب', 1);

INSERT INTO permissions (id, code) VALUES
('10000000-0000-4000-8000-000000000001', 'candidates.read'),
('10000000-0000-4000-8000-000000000002', 'candidates.write'),
('10000000-0000-4000-8000-000000000003', 'documents.write'),
('10000000-0000-4000-8000-000000000004', 'schedule.write'),
('10000000-0000-4000-8000-000000000005', 'lessons.record'),
('10000000-0000-4000-8000-000000000006', 'finance.read'),
('10000000-0000-4000-8000-000000000007', 'finance.write'),
('10000000-0000-4000-8000-000000000008', 'finance.reverse'),
('10000000-0000-4000-8000-000000000009', 'programmes.manage'),
('10000000-0000-4000-8000-000000000010', 'users.manage'),
('10000000-0000-4000-8000-000000000011', 'settings.manage'),
('10000000-0000-4000-8000-000000000012', 'backup.create'),
('10000000-0000-4000-8000-000000000013', 'backup.restore');

INSERT INTO role_permissions (role_id, permission_id)
SELECT '11111111-1111-4111-8111-111111111111', id FROM permissions;

INSERT INTO role_permissions (role_id, permission_id)
SELECT '22222222-2222-4222-8222-222222222222', id FROM permissions
WHERE code IN ('candidates.read', 'candidates.write', 'documents.write', 'schedule.write', 'finance.read', 'finance.write');

INSERT INTO role_permissions (role_id, permission_id)
SELECT '33333333-3333-4333-8333-333333333333', id FROM permissions
WHERE code IN ('candidates.read', 'lessons.record');

INSERT INTO role_permissions (role_id, permission_id)
SELECT '44444444-4444-4444-8444-444444444444', id FROM permissions
WHERE code IN ('finance.read', 'finance.write', 'finance.reverse');

INSERT INTO school_settings (key, value) VALUES
('ui.idle_lock_minutes', '15'),
('backup.daily_retention', '7'),
('backup.weekly_retention', '4'),
('backup.monthly_retention', '12'),
('docs.receipt_prefix', 'REC');

INSERT INTO number_sequences (key, prefix, next_value, year) VALUES
('candidate', 'AE', 1, NULL),
('enrolment', 'EN', 1, NULL),
('receipt', 'REC', 1, NULL),
('transaction', 'TR', 1, NULL);

INSERT INTO licence_categories (id, code, name_fr, name_ar, is_active, sort_order) VALUES
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1', 'B', 'Catégorie B', 'الصنف ب', 1, 1);

INSERT INTO training_programmes (
    id, category_id, version_label, effective_from, effective_to,
    theory_minutes_required, practical_minutes_required, default_lesson_minutes,
    is_current, defaults_source, notes
) VALUES (
    'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2',
    'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1',
    '2024-03',
    '2024-03-03',
    NULL,
    1800,
    1800,
    60,
    1,
    'proposed',
    NULL
);

INSERT INTO document_types (id, code, label_fr, label_ar, has_expiry, is_active) VALUES
('c1000000-0000-4000-8000-000000000001', 'residence_certificate', 'Certificat de résidence', 'شهادة الإقامة', 0, 1),
('c1000000-0000-4000-8000-000000000002', 'national_id_copy', 'Copie de la carte nationale d''identité', 'نسخة من بطاقة التعريف الوطني', 0, 1),
('c1000000-0000-4000-8000-000000000003', 'blood_group_card', 'Copie de la carte de groupe sanguin', 'نسخة من بطاقة فصيلة الدم', 0, 1),
('c1000000-0000-4000-8000-000000000004', 'birth_certificate', 'Extrait de naissance', 'شهادة الميلاد', 0, 1),
('c1000000-0000-4000-8000-000000000005', 'medical_certificate', 'Certificat médical d''aptitude à la conduite', 'شهادة طبية', 1, 1),
('c1000000-0000-4000-8000-000000000006', 'identity_photos', 'Photos d''identité', 'صور شمسية', 0, 1),
('c1000000-0000-4000-8000-000000000007', 'sworn_statement', 'Déclaration sur l''honneur', 'تصريح شرفي', 0, 1),
('c1000000-0000-4000-8000-000000000008', 'parental_authorization', 'Autorisation parentale', 'تصريح أبوي', 0, 1),
('c1000000-0000-4000-8000-000000000009', 'drug_screening', 'Analyses de dépistage', 'تحاليل الكشف عن المخدرات', 0, 1);

INSERT INTO programme_document_requirements (programme_id, document_type_id, is_mandatory)
SELECT 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2', id, 1 FROM document_types
WHERE code IN (
    'residence_certificate', 'national_id_copy', 'blood_group_card', 'birth_certificate',
    'medical_certificate', 'identity_photos', 'sworn_statement'
);

INSERT INTO programme_document_requirements (programme_id, document_type_id, is_mandatory)
SELECT 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2', id, 0 FROM document_types
WHERE code IN ('parental_authorization', 'drug_screening');

INSERT INTO programme_exam_requirements (programme_id, exam_type, is_mandatory, theory_minutes_required, practical_minutes_required) VALUES
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2', 'theory', 1, NULL, NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2', 'practical', 1, NULL, NULL);

INSERT INTO payment_methods (id, code, label_fr, label_ar, is_active) VALUES
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb1', 'cash', 'Espèces', 'نقدا', 1),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb2', 'bank_transfer', 'Virement', 'تحويل بنكي', 1);
";
    }
}
