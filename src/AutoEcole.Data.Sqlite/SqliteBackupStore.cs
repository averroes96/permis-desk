using System;
using System.Collections.Generic;
using System.IO;
using AutoEcole.Application;
using Dapper;
using Microsoft.Data.Sqlite;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteBackupStore : IBackupStore
    {
        private readonly string _databaseFile;

        public SqliteBackupStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public void SnapshotDatabase(string destinationFile)
        {
            var directory = Path.GetDirectoryName(destinationFile);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (File.Exists(destinationFile))
            {
                File.Delete(destinationFile);
            }

            // No pooling: a pooled connection keeps the copy open after this method, and Windows then refuses
            // to delete the staging folder, which failed every backup there (Mac and Linux allow it).
            var sourceBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = _databaseFile,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };
            var destinationBuilder = new SqliteConnectionStringBuilder { DataSource = destinationFile, Pooling = false };
            using (var source = new SqliteConnection(sourceBuilder.ConnectionString))
            using (var destination = new SqliteConnection(destinationBuilder.ConnectionString))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }
        }

        public void PrepareForReplace()
        {
            SqliteConnection.ClearAllPools();
        }

        public string Setting(string key)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.QuerySingleOrDefault<string>(
                    "SELECT value FROM school_settings WHERE key = $key;",
                    new { key }) ?? "";
            }
        }

        public void SetSetting(string key, string value)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
INSERT INTO school_settings (key, value) VALUES ($key, $value)
ON CONFLICT(key) DO UPDATE SET value = excluded.value;", new { key, value });
            }
        }

        public IReadOnlyList<BackupRow> Records()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<BackupRow>(@"
SELECT id AS Id, kind AS Kind, path AS Path, size_bytes AS SizeBytes, sha256 AS Sha256,
       created_at AS CreatedAt, verified_at AS VerifiedAt
FROM backup_records
ORDER BY created_at DESC;").AsList();
            }
        }

        public void Insert(BackupRow row)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
INSERT INTO backup_records (id, kind, path, size_bytes, sha256, created_at, verified_at)
VALUES ($Id, $Kind, $Path, $SizeBytes, $Sha256, $CreatedAt, $VerifiedAt);", row);
            }
        }

        public void Delete(string id)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute("DELETE FROM backup_records WHERE id = $id;", new { id });
            }
        }

        public void WriteAudit(string userId, string entityId, string summary, string createdAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $createdAt, $userId, 'backup.restore', 'backup_record', $entityId, $summary);",
                    new
                    {
                        id = Guid.NewGuid().ToString(),
                        createdAt,
                        userId = string.IsNullOrEmpty(userId) ? null : userId,
                        entityId,
                        summary
                    });
            }
        }
    }
}
