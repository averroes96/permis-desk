using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// What enforcing the roles needs. An account created or reset by the manager must choose its own password at the next
    /// sign-in. A Moniteur account can be linked to its instructor record, so its planning shows its own lessons. Two
    /// permissions are added: exams.manage (sessions, enrolment, results; manager and Accueil) and phase.override (moving a
    /// phase by hand; manager only). The Comptable can read candidates, which its cash work needs.
    /// </summary>
    [Migration(8, "Roles enforced")]
    public sealed class RolesEnforced : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
ALTER TABLE users ADD COLUMN must_change_password INTEGER NOT NULL DEFAULT 0;
ALTER TABLE users ADD COLUMN instructor_id TEXT NULL REFERENCES instructors(id);

INSERT INTO permissions (id, code) VALUES
('10000000-0000-4000-8000-000000000014', 'exams.manage'),
('10000000-0000-4000-8000-000000000015', 'phase.override');

INSERT INTO role_permissions (role_id, permission_id) VALUES
('11111111-1111-4111-8111-111111111111', '10000000-0000-4000-8000-000000000014'),
('11111111-1111-4111-8111-111111111111', '10000000-0000-4000-8000-000000000015'),
('22222222-2222-4222-8222-222222222222', '10000000-0000-4000-8000-000000000014'),
('44444444-4444-4444-8444-444444444444', '10000000-0000-4000-8000-000000000001');

UPDATE school_settings SET value = '8' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
DELETE FROM role_permissions WHERE permission_id IN ('10000000-0000-4000-8000-000000000014', '10000000-0000-4000-8000-000000000015');
DELETE FROM role_permissions WHERE role_id = '44444444-4444-4444-8444-444444444444' AND permission_id = '10000000-0000-4000-8000-000000000001';
DELETE FROM permissions WHERE id IN ('10000000-0000-4000-8000-000000000014', '10000000-0000-4000-8000-000000000015');
ALTER TABLE users DROP COLUMN instructor_id;
ALTER TABLE users DROP COLUMN must_change_password;
UPDATE school_settings SET value = '7' WHERE key = 'app.schema_version';
");
        }
    }
}
