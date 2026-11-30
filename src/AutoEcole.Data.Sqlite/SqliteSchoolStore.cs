using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteSchoolStore : IUserAccountStore, ISchoolSettingsStore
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
       u.password_iterations AS PasswordIterations, r.code AS RoleCode, u.is_active AS IsActive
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
                    IsActive = row.IsActive != 0
                };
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

        private static IEnumerable<object> SettingsOf(FirstRunRequest request)
        {
            yield return Pair("school.name", request.SchoolName.Trim());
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
        }
    }
}
