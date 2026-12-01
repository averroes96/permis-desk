using System;
using System.Text;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteLicenceStore : ILicenceRecordStore
    {
        private readonly string _databaseFile;

        public SqliteLicenceStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public string? ActiveLicenceId()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.QuerySingleOrDefault<string>(
                    "SELECT licence_id FROM licence_records WHERE status = 'active' ORDER BY activated_at DESC LIMIT 1;");
            }
        }

        public void Activate(AcceptedLicence licence, Guid userId, string activatedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(
                    "UPDATE licence_records SET status = 'replaced' WHERE status = 'active';",
                    transaction: transaction);
                var id = Guid.NewGuid().ToString();
                connection.Execute(@"
INSERT INTO licence_records (
    id, licence_id, licensee_name, payload_sha256, machine_fingerprint, activated_at, status
) VALUES (
    $id, $licenceId, $licenseeName, $payloadSha256, $fingerprint, $activatedAt, 'active'
);", new
                {
                    id,
                    licenceId = licence.LicenceId,
                    licenseeName = licence.LicenseeName,
                    payloadSha256 = licence.PayloadSha256,
                    fingerprint = licence.MachineFingerprint,
                    activatedAt
                }, transaction);
                connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $occurredAt, $userId, 'licence.activate', 'licence', $entityId, $summary);", new
                {
                    id = Guid.NewGuid().ToString(),
                    occurredAt = activatedAt,
                    userId = userId.ToString(),
                    entityId = licence.LicenceId,
                    summary = Summary(licence)
                }, transaction);
                transaction.Commit();
            }
        }

        private static string Summary(AcceptedLicence licence)
        {
            var builder = new StringBuilder();
            builder.Append("{\"licenceId\":");
            builder.Append(Quote(licence.LicenceId));
            builder.Append(",\"licenseeName\":");
            builder.Append(Quote(licence.LicenseeName));
            builder.Append("}");
            return builder.ToString();
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
