using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class ProgrammeStoreTests
{
    [Fact]
    public void Confirming_the_proposal_stores_the_default_hours_and_mandatory_documents()
    {
        var editor = Editor(out var paths, out var userId);
        var current = OnlyCurrent(paths);
        var save = Copy(current);
        save.Documents.Single(document => document.Code == "residence_certificate").Mandatory = false;

        Assert.Empty(editor.Save(current.CategoryId, save, userId, "2026-12-02T01:00:00"));

        var saved = OnlyCurrent(paths);
        Assert.Equal(current.ProgrammeId, saved.ProgrammeId);
        Assert.Equal(1800, saved.TheoryMinutes);
        Assert.Equal(1800, saved.PracticalMinutes);
        Assert.Equal(60, saved.LessonMinutes);
        Assert.Equal("school", saved.DefaultsSource);
        Assert.DoesNotContain(saved.Documents.Where(document => document.Mandatory).Select(document => document.Code), code => code == "residence_certificate");
        Assert.Contains(saved.Documents, document => document.Code == "residence_certificate" && !document.Mandatory);
        Assert.Contains(saved.Documents.Where(document => document.Mandatory).Select(document => document.Code), code => code == "national_id_copy");
        Assert.Equal(3, ExamCount(paths, saved.ProgrammeId));
    }

    [Fact]
    public void Clearing_the_hours_is_rejected_and_leaves_the_proposal()
    {
        var editor = Editor(out var paths, out var userId);
        var current = OnlyCurrent(paths);
        var save = Copy(current);
        save.TheoryMinutes = 0;

        var errors = editor.Save(current.CategoryId, save, userId, "2026-12-02T01:00:00");

        Assert.Contains("programme.hoursRequired", errors);
        Assert.Equal("proposed", OnlyCurrent(paths).DefaultsSource);
        Assert.Equal(1800, OnlyCurrent(paths).TheoryMinutes);
    }

    [Fact]
    public void A_second_current_programme_for_the_same_category_is_rejected()
    {
        var paths = MigratedPaths();
        using var connection = SqliteSession.Open(paths.DatabaseFile);
        using var command = connection.CreateCommand();
        command.CommandText = @"
INSERT INTO training_programmes (
    id, category_id, version_label, effective_from,
    theory_minutes_required, practical_minutes_required, default_lesson_minutes,
    is_current, defaults_source
) VALUES (
    'dddddddd-dddd-4ddd-8ddd-dddddddddddd', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1', 'extra', '2026-12-02',
    1200, 1200, 60, 1, 'school'
);";
        var error = Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        Assert.Contains("UNIQUE", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_enrolment_keeps_its_programme_when_a_new_version_is_published()
    {
        var editor = Editor(out var paths, out var userId);
        var original = OnlyCurrent(paths);
        Assert.Empty(editor.Save(original.CategoryId, Copy(original), userId, "2026-12-02T01:00:00"));
        InsertEnrolment(paths, original.ProgrammeId);

        var revised = Copy(OnlyCurrent(paths));
        revised.TheoryMinutes = 2400;
        revised.PracticalMinutes = 1200;
        Assert.Empty(editor.Save(original.CategoryId, revised, userId, "2026-12-03T01:00:00"));

        var current = OnlyCurrent(paths);
        Assert.NotEqual(original.ProgrammeId, current.ProgrammeId);
        Assert.Equal(2400, current.TheoryMinutes);
        Assert.Equal(1200, current.PracticalMinutes);
        using var connection = SqliteSession.Open(paths.DatabaseFile);
        using var enrolment = connection.CreateCommand();
        enrolment.CommandText = "SELECT programme_id FROM enrolments WHERE public_code = 'EN-1';";
        Assert.Equal(original.ProgrammeId, enrolment.ExecuteScalar());
        using var previous = connection.CreateCommand();
        previous.CommandText = "SELECT theory_minutes_required, is_current FROM training_programmes WHERE id = $id;";
        previous.Parameters.AddWithValue("$id", original.ProgrammeId);
        using var reader = previous.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal(1800, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
    }

    [Fact]
    public void Another_category_can_be_added_from_the_saved_figures()
    {
        var editor = Editor(out var paths, out var userId);
        var current = OnlyCurrent(paths);
        var errors = editor.AddCategory(new NewCategory { Code = "A", NameFr = "Catégorie A", NameAr = "الصنف أ" }, Copy(current), userId, "2026-12-02T01:00:00");

        Assert.Empty(errors);
        var programmes = new SqliteProgrammeStore(paths.DatabaseFile).CurrentProgrammes();
        Assert.Equal(2, programmes.Count);
        Assert.Contains(programmes, programme => programme.CategoryCode == "A" && programme.TheoryMinutes == 1800 && programme.DefaultsSource == "school");
        Assert.Contains(programmes, programme => programme.CategoryCode == "B" && programme.ProgrammeId == current.ProgrammeId);
        Assert.Contains("programme.categoryTaken", editor.AddCategory(new NewCategory { Code = "a", NameFr = "Encore", NameAr = "مرة أخرى" }, Copy(current), userId, "2026-12-02T02:00:00"));
    }

    private static ProgrammeEditor Editor(out DataPaths paths, out Guid userId)
    {
        paths = MigratedPaths();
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
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-backup-" + Guid.NewGuid().ToString("N"))
        };
        accounts.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        userId = new SignInService(accounts).SignIn(request.Username, request.Password)!.UserId;
        return new ProgrammeEditor(new SqliteProgrammeStore(paths.DatabaseFile));
    }

    private static ProgrammeView OnlyCurrent(DataPaths paths)
    {
        var programmes = new SqliteProgrammeStore(paths.DatabaseFile).CurrentProgrammes();
        Assert.Single(programmes);
        return programmes[0];
    }

    [Fact]
    public void Prices_are_kept_per_version_and_an_enrolment_owes_the_price_it_enrolled_at()
    {
        var editor = Editor(out var paths, out var userId);
        var original = OnlyCurrent(paths);
        Assert.Equal(1000000, original.TheoryPriceMinor);
        Assert.Equal(2400000, original.PracticalPriceMinor);
        var priced = Copy(original);
        priced.TheoryPriceMinor = 2500000;
        priced.PracticalPriceMinor = 3500000;
        Assert.Empty(editor.Save(original.CategoryId, priced, userId, "2026-12-02T01:00:00"));
        InsertEnrolment(paths, original.ProgrammeId);
        var ledger = new LedgerEditor(new SqliteLedgerStore(paths.DatabaseFile));
        const string enrolmentId = "eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee1";
        Assert.Equal(6000000, ledger.Statement(enrolmentId).ProgrammeMinor);
        Assert.Equal(6000000, ledger.Statement(enrolmentId).BalanceMinor);

        var raised = Copy(OnlyCurrent(paths));
        raised.PracticalPriceMinor = 4000000;
        Assert.Empty(editor.Save(original.CategoryId, raised, userId, "2026-12-03T01:00:00"));
        Assert.NotEqual(original.ProgrammeId, OnlyCurrent(paths).ProgrammeId);
        Assert.Equal(4000000, OnlyCurrent(paths).PracticalPriceMinor);
        Assert.Equal(2500000, OnlyCurrent(paths).TheoryPriceMinor);
        // A price raised later applies to new enrolments; this one keeps the price it enrolled at.
        Assert.Equal(6000000, ledger.Statement(enrolmentId).ProgrammeMinor);

        var negative = Copy(OnlyCurrent(paths));
        negative.TheoryPriceMinor = -1;
        Assert.Contains("programme.priceInvalid", editor.Save(original.CategoryId, negative, userId, "2026-12-04T01:00:00"));
    }

    private static ProgrammeSave Copy(ProgrammeView view)
    {
        return new ProgrammeSave
        {
            TheoryMinutes = view.TheoryMinutes,
            PracticalMinutes = view.PracticalMinutes,
            LessonMinutes = view.LessonMinutes,
            TheoryPriceMinor = view.TheoryPriceMinor,
            PracticalPriceMinor = view.PracticalPriceMinor,
            Documents = view.Documents.Select(document => new DocumentLine
            {
                TypeId = document.TypeId,
                Code = document.Code,
                LabelFr = document.LabelFr,
                LabelAr = document.LabelAr,
                Mandatory = document.Mandatory
            }).ToList()
        };
    }

    private static int ExamCount(DataPaths paths, string programmeId)
    {
        using var connection = SqliteSession.Open(paths.DatabaseFile);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM programme_exam_requirements WHERE programme_id = $id;";
        command.Parameters.AddWithValue("$id", programmeId);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void InsertEnrolment(DataPaths paths, string programmeId)
    {
        using var connection = SqliteSession.Open(paths.DatabaseFile);
        using var command = connection.CreateCommand();
        command.CommandText = @"
INSERT INTO candidates (
    id, public_code, family_name, given_name, date_of_birth, phone, address_line, commune, status, created_at, updated_at
) VALUES (
    'cccccccc-cccc-4ccc-8ccc-ccccccccccc1', 'AE-1', 'Benali', 'Amine', '2000-01-02', '0555000000', 'Rue 1', 'Oran', 'active', '2026-12-02T01:00:00', '2026-12-02T01:00:00'
);
INSERT INTO enrolments (
    id, public_code, candidate_id, category_id, programme_id, registered_on, status, created_at, updated_at
) VALUES (
    'eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee1', 'EN-1', 'cccccccc-cccc-4ccc-8ccc-ccccccccccc1', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1', $programmeId, '2026-12-02', 'active', '2026-12-02T01:00:00', '2026-12-02T01:00:00'
);";
        command.Parameters.AddWithValue("$programmeId", programmeId);
        command.ExecuteNonQuery();
    }

    private static DataPaths MigratedPaths()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m4-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        return paths;
    }
}
