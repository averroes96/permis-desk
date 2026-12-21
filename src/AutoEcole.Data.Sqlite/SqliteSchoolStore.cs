using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteSchoolStore : IUserAccountStore, ISchoolSettingsStore, ISchoolProfileStore, IUserAdminStore, ITrialStore
    {
        private readonly string _databaseFile;

        public SqliteSchoolStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public bool Any()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.ExecuteScalar<long>("SELECT COUNT(*) FROM users;") > 0;
            }
        }

        public bool UsernameExists(string username)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.ExecuteScalar<long>(
                    "SELECT COUNT(*) FROM users WHERE username = $username COLLATE NOCASE;",
                    new { username }) > 0;
            }
        }

        public StoredUser? FindByUsername(string username)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var row = connection.QuerySingleOrDefault<UserRow>(@"
SELECT u.id AS Id, u.username AS Username, u.display_name AS DisplayName,
       u.password_hash AS PasswordHash, u.password_salt AS PasswordSalt,
       u.password_iterations AS PasswordIterations, r.code AS RoleCode, u.is_active AS IsActive,
       u.must_change_password AS MustChangePassword, u.instructor_id AS InstructorId
FROM users u
JOIN roles r ON r.id = u.role_id
WHERE u.username = $username COLLATE NOCASE;", new { username });
                if (row == null)
                {
                    return null;
                }

                return new StoredUser
                {
                    Id = Guid.Parse(row.Id),
                    Username = row.Username,
                    DisplayName = row.DisplayName,
                    PasswordHash = row.PasswordHash,
                    PasswordSalt = row.PasswordSalt,
                    PasswordIterations = row.PasswordIterations,
                    RoleCode = row.RoleCode,
                    IsActive = row.IsActive != 0,
                    MustChangePassword = row.MustChangePassword != 0,
                    InstructorId = string.IsNullOrEmpty(row.InstructorId) ? (Guid?)null : Guid.Parse(row.InstructorId)
                };
            }
        }

        public void SetOwnPassword(Guid userId, PasswordHash password, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
UPDATE users SET password_hash = $hash, password_salt = $salt, password_iterations = $iterations, must_change_password = 0 WHERE id = $id;",
                    new { hash = password.Hash, salt = password.Salt, iterations = password.Iterations, id = userId.ToString() }, transaction);
                Audit(connection, transaction, userId, "user.password", "user", userId.ToString(), "{\"own\":true}", savedAt);
                transaction.Commit();
            }
        }

        public void AddOwner(string username, string displayName, PasswordHash password)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
INSERT INTO users (
    id, username, display_name, password_hash, password_salt, password_iterations, role_id, is_active, created_at
) VALUES (
    $id, $username, $displayName, $hash, $salt, $iterations, $roleId, 1, $createdAt
);", new
                {
                    id = Guid.NewGuid().ToString(),
                    username,
                    displayName,
                    hash = password.Hash,
                    salt = password.Salt,
                    iterations = password.Iterations,
                    roleId = ReferenceIds.RoleOwner.ToString(),
                    createdAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                });
            }
        }

        public IReadOnlyCollection<string> PermissionsForRoleCode(string roleCode)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<string>(@"
SELECT p.code
FROM permissions p
JOIN role_permissions rp ON rp.permission_id = p.id
JOIN roles r ON r.id = rp.role_id
WHERE r.code = $roleCode
ORDER BY p.code;", new { roleCode }).ToList();
            }
        }

        public string? Get(string key)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.QuerySingleOrDefault<string>(
                    "SELECT value FROM school_settings WHERE key = $key;",
                    new { key });
            }
        }

        public void Set(string key, string value)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
INSERT INTO school_settings (key, value) VALUES ($key, $value)
ON CONFLICT(key) DO UPDATE SET value = excluded.value;", new { key, value });
            }
        }

        public void SaveFirstRun(FirstRunRequest request, PasswordHash password)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
INSERT INTO users (
    id, username, display_name, password_hash, password_salt, password_iterations, role_id, is_active, created_at
) VALUES (
    $id, $username, $displayName, $hash, $salt, $iterations, $roleId, 1, $createdAt
);", new
                {
                    id = Guid.NewGuid().ToString(),
                    username = request.Username.Trim(),
                    displayName = request.DisplayName.Trim(),
                    hash = password.Hash,
                    salt = password.Salt,
                    iterations = password.Iterations,
                    roleId = ReferenceIds.RoleOwner.ToString(),
                    createdAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                }, transaction);

                foreach (var setting in SettingsOf(request))
                {
                    connection.Execute(@"
INSERT INTO school_settings (key, value) VALUES ($key, $value)
ON CONFLICT(key) DO UPDATE SET value = excluded.value;", setting, transaction);
                }

                transaction.Commit();
            }
        }

        public bool IsFirstRun()
        {
            return !Any() || string.IsNullOrWhiteSpace(Get("school.name"));
        }

        public int IdleMinutes()
        {
            var raw = Get("ui.idle_lock_minutes");
            return int.TryParse(raw, out var minutes) && minutes > 0 ? minutes : 15;
        }

        public SchoolProfile LoadProfile()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var rows = connection.Query<SettingRow>("SELECT key AS Key, value AS Value FROM school_settings;").ToDictionary(row => row.Key, row => row.Value);
                string Read(string key)
                {
                    return rows.TryGetValue(key, out var value) ? value ?? "" : "";
                }

                var sequence = connection.QuerySingleOrDefault<SequenceRow>("SELECT prefix AS Prefix, next_value AS NextValue FROM number_sequences WHERE key = 'receipt';");
                return new SchoolProfile
                {
                    Name = Read("school.name"),
                    ApprovalNumber = Read("school.approval_number"),
                    AddressLine = Read("school.address_line"),
                    Commune = Read("school.commune"),
                    Wilaya = Read("school.wilaya"),
                    Phone = Read("school.phone"),
                    Email = Read("school.email"),
                    LogoRelativePath = Read("school.logo_path"),
                    ReceiptPrefix = sequence?.Prefix ?? "REC",
                    NextReceiptNumber = sequence?.NextValue ?? 1,
                    IdleLockMinutes = int.TryParse(Read("ui.idle_lock_minutes"), out var minutes) && minutes > 0 ? minutes : 15
                };
            }
        }

        public void SaveProfile(SchoolProfile profile, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                foreach (var setting in new[]
                {
                    Pair("school.name", profile.Name.Trim()),
                    Pair("school.approval_number", (profile.ApprovalNumber ?? "").Trim()),
                    Pair("school.address_line", profile.AddressLine.Trim()),
                    Pair("school.commune", profile.Commune.Trim()),
                    Pair("school.wilaya", profile.Wilaya.Trim()),
                    Pair("school.phone", profile.Phone.Trim()),
                    Pair("school.email", (profile.Email ?? "").Trim()),
                    Pair("school.logo_path", profile.LogoRelativePath ?? ""),
                    Pair("ui.idle_lock_minutes", profile.IdleLockMinutes.ToString(CultureInfo.InvariantCulture))
                })
                {
                    connection.Execute(@"
INSERT INTO school_settings (key, value) VALUES ($key, $value)
ON CONFLICT(key) DO UPDATE SET value = excluded.value;", setting, transaction);
                }

                connection.Execute("UPDATE number_sequences SET prefix = $prefix WHERE key = 'receipt';", new { prefix = profile.ReceiptPrefix.Trim() }, transaction);
                Audit(connection, transaction, userId, "school.update", "school", "school", "{}", savedAt);
                transaction.Commit();
            }
        }

        public IReadOnlyList<UserAccount> Users()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<AccountRow>(@"
SELECT u.id AS Id, u.username AS Username, u.display_name AS DisplayName, r.code AS RoleCode, u.is_active AS IsActive,
       u.must_change_password AS MustChangePassword, u.instructor_id AS InstructorId
FROM users u JOIN roles r ON r.id = u.role_id
ORDER BY u.is_active DESC, u.display_name;").Select(row => new UserAccount
                {
                    Id = Guid.Parse(row.Id),
                    Username = row.Username,
                    DisplayName = row.DisplayName,
                    RoleCode = row.RoleCode,
                    IsActive = row.IsActive != 0,
                    MustChangePassword = row.MustChangePassword != 0,
                    InstructorId = string.IsNullOrEmpty(row.InstructorId) ? (Guid?)null : Guid.Parse(row.InstructorId)
                }).ToList();
            }
        }

        public Guid AddUser(string username, string displayName, string roleCode, PasswordHash password, Guid byUserId, string savedAt)
        {
            var id = Guid.NewGuid();
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
INSERT INTO users (
    id, username, display_name, password_hash, password_salt, password_iterations, role_id, is_active, created_at, must_change_password
) VALUES (
    $id, $username, $displayName, $hash, $salt, $iterations, (SELECT id FROM roles WHERE code = $roleCode), 1, $savedAt, 1
);", new
                {
                    id = id.ToString(),
                    username,
                    displayName,
                    hash = password.Hash,
                    salt = password.Salt,
                    iterations = password.Iterations,
                    roleCode,
                    savedAt
                }, transaction);
                Audit(connection, transaction, byUserId, "user.create", "user", id.ToString(),
                    JsonSerializer.Serialize(new { username, role = roleCode }), savedAt);
                transaction.Commit();
            }

            return id;
        }

        public void SetPassword(Guid userId, PasswordHash password, Guid byUserId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
UPDATE users SET password_hash = $hash, password_salt = $salt, password_iterations = $iterations,
       must_change_password = CASE WHEN $id = $byUserId THEN 0 ELSE 1 END
WHERE id = $id;",
                    new { hash = password.Hash, salt = password.Salt, iterations = password.Iterations, id = userId.ToString(), byUserId = byUserId.ToString() }, transaction);
                Audit(connection, transaction, byUserId, "user.password", "user", userId.ToString(), "{}", savedAt);
                transaction.Commit();
            }
        }

        public void SetActive(Guid userId, bool active, Guid byUserId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
UPDATE users SET is_active = $active, deactivated_at = CASE WHEN $active = 1 THEN NULL ELSE $savedAt END WHERE id = $id;",
                    new { active = active ? 1 : 0, savedAt, id = userId.ToString() }, transaction);
                Audit(connection, transaction, byUserId, active ? "user.activate" : "user.deactivate", "user", userId.ToString(), "{}", savedAt);
                transaction.Commit();
            }
        }

        public void SetRole(Guid userId, string roleCode, Guid byUserId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var before = connection.ExecuteScalar<string>("SELECT r.code FROM users u JOIN roles r ON r.id = u.role_id WHERE u.id = $id;", new { id = userId.ToString() }, transaction) ?? "";
                connection.Execute(@"
UPDATE users SET role_id = (SELECT id FROM roles WHERE code = $roleCode),
       instructor_id = CASE WHEN $roleCode = 'instructor' THEN instructor_id ELSE NULL END
WHERE id = $id;",
                    new { roleCode, id = userId.ToString() }, transaction);
                Audit(connection, transaction, byUserId, "user.role", "user", userId.ToString(),
                    JsonSerializer.Serialize(new { from = before, to = roleCode }), savedAt);
                transaction.Commit();
            }
        }

        public void SetInstructor(Guid userId, Guid? instructorId, Guid byUserId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute("UPDATE users SET instructor_id = $instructorId WHERE id = $id;",
                    new { instructorId = instructorId?.ToString(), id = userId.ToString() }, transaction);
                Audit(connection, transaction, byUserId, "user.instructor", "user", userId.ToString(),
                    JsonSerializer.Serialize(new { instructor = instructorId?.ToString() }), savedAt);
                transaction.Commit();
            }
        }

        private static void Audit(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, Guid userId, string operation, string entityType, string entityId, string summary, string savedAt)
        {
            connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $savedAt, $userId, $operation, $entityType, $entityId, $summary);", new
            {
                id = Guid.NewGuid().ToString(),
                savedAt,
                userId = userId.ToString(),
                operation,
                entityType,
                entityId,
                summary
            }, transaction);
        }

        private static IEnumerable<object> SettingsOf(FirstRunRequest request)
        {
            yield return Pair("school.name", request.SchoolName.Trim());
            yield return Pair("school.approval_number", (request.ApprovalNumber ?? "").Trim());
            yield return Pair("school.address_line", request.AddressLine.Trim());
            yield return Pair("school.wilaya", request.Wilaya.Trim());
            yield return Pair("school.commune", request.Commune.Trim());
            yield return Pair("school.phone", request.Phone.Trim());
            yield return Pair("school.email", request.Email == null ? "" : request.Email.Trim());
            yield return Pair("school.logo_path", request.LogoRelativePath ?? "");
            yield return Pair("backup.folder", request.BackupFolder.Trim());
            yield return Pair("ui.language", request.Language);
        }

        private static object Pair(string key, string value)
        {
            return new { key, value };
        }

        private sealed class SettingRow
        {
            public string Key { get; set; } = "";

            public string? Value { get; set; }
        }

        private sealed class SequenceRow
        {
            public string Prefix { get; set; } = "";

            public long NextValue { get; set; }
        }

        private sealed class AccountRow
        {
            public string Id { get; set; } = "";

            public string Username { get; set; } = "";

            public string DisplayName { get; set; } = "";

            public string RoleCode { get; set; } = "";

            public long IsActive { get; set; }

            public long MustChangePassword { get; set; }

            public string? InstructorId { get; set; }
        }

        private sealed class UserRow
        {
            public string Id { get; set; } = "";

            public string Username { get; set; } = "";

            public string DisplayName { get; set; } = "";

            public string PasswordHash { get; set; } = "";

            public string PasswordSalt { get; set; } = "";

            public int PasswordIterations { get; set; }

            public string RoleCode { get; set; } = "";

            public long IsActive { get; set; }

            public long MustChangePassword { get; set; }

            public string? InstructorId { get; set; }
        }
    }
}
