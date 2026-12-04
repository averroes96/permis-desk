using System;
using System.Linq;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class UpgradeStoreTests
{
    [Fact]
    public void Upgrade_from_the_previous_milestone_runs_migrations_and_keeps_rows()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m12-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        var migrator = new SqliteMigrator(paths.DatabaseFile);
        migrator.MigrateUpTo(2);

        var accounts = new SqliteSchoolStore(paths.DatabaseFile);
        var request = new FirstRunRequest
        {
            Language = "fr",
            SchoolName = "École El Amel",
            AddressLine = "12 rue des Frères",
            Wilaya = "Oran",
            Commune = "Oran",
            Phone = "041000000",
            Username = "amina",
            DisplayName = "Amina Bensalem",
            Password = "route-1842",
            ConfirmPassword = "route-1842",
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-m12-backups-" + Guid.NewGuid().ToString("N"))
        };
        accounts.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        var userId = new SignInService(accounts).SignIn(request.Username, request.Password)!.UserId;
        var candidates = new SqliteCandidateStore(paths.DatabaseFile);
        var candidateId = candidates.Register(new CandidateDraft
        {
            FamilyName = "Benali",
            GivenName = "Amine",
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        }, userId, "2026-12-03T09:00:00");
        var enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
        var ledger = new LedgerEditor(new SqliteLedgerStore(paths.DatabaseFile));
        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        var posted = ledger.Post(new LedgerDraft
        {
            EnrolmentId = enrolmentId,
            Kind = LedgerKinds.Payment,
            AmountMinor = 50000,
            OccurredOn = "03/12/2026",
            PaymentMethodId = cash
        }, userId, "2026-12-03T12:00:00");
        Assert.Empty(posted.Errors);

        migrator.MigrateUp();

        using var connection = SqliteSession.Open(paths.DatabaseFile);
        Assert.Equal("3", connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'app.schema_version';"));
        Assert.Equal("Benali", connection.ExecuteScalar<string>("SELECT family_name FROM candidates WHERE id = $id;", new { id = candidateId }));
        Assert.Equal(1, connection.ExecuteScalar<long>("SELECT COUNT(*) FROM enrolments WHERE id = $id;", new { id = enrolmentId }));
        Assert.Equal(50000, connection.ExecuteScalar<long>("SELECT amount_minor FROM financial_transactions;"));
        Assert.Equal("École El Amel", connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'school.name';"));
    }
}
