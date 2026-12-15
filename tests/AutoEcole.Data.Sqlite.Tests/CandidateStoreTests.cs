using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class CandidateStoreTests
{
    [Fact]
    public void Birth_place_is_saved_and_can_be_cleared()
    {
        var store = NewStore(out var userId);
        var draft = Draft();
        draft.BirthPlace = " Chlef ";
        var id = store.Register(draft, userId, "2026-12-02T02:00:00");
        Assert.Equal("Chlef", store.Load(id).BirthPlace);

        draft.BirthPlace = "";
        store.Update(id, draft, CandidateRules.Changes(store.Load(id), draft), userId, "2026-12-02T03:00:00");
        Assert.Equal("", store.Load(id).BirthPlace);
    }

    [Fact]
    public void Search_finds_an_Arabic_name_and_the_public_code()
    {
        var store = NewStore(out var userId);
        var id = store.Register(Draft(), userId, "2026-12-02T02:00:00");

        var byArabic = store.Search("بن علي");
        var byCode = store.Search(store.Load(id).PublicCode);

        Assert.Single(byArabic);
        Assert.Equal(id, byArabic[0].Id);
        Assert.Single(byCode);
        Assert.StartsWith("AE-", byCode[0].PublicCode);
    }

    [Fact]
    public void Two_enrolments_keep_separate_document_rows()
    {
        var store = NewStore(out var userId);
        var paths = LastPaths;
        AddCategory(paths, userId, "A");
        var candidateId = store.Register(Draft(), userId, "2026-12-02T02:00:00");
        var categoryA = new SqliteProgrammeStore(paths.DatabaseFile).CurrentProgrammes().Single(programme => programme.CategoryCode == "A").CategoryId;
        store.Enrol(candidateId, categoryA, userId, "2026-12-02T03:00:00");

        var file = store.Load(candidateId);
        Assert.Equal(2, file.Enrolments.Count);
        Assert.All(file.Enrolments, enrolment => Assert.Equal("2026-12-02", enrolment.RegisteredOn));
        Assert.Equal("", file.BirthPlace);
        var firstDocuments = file.Enrolments[0].Documents.Select(document => document.Id).ToList();
        var secondDocuments = file.Enrolments[1].Documents.Select(document => document.Id).ToList();
        Assert.NotEmpty(firstDocuments);
        Assert.Equal(firstDocuments.Count, secondDocuments.Count);
        Assert.Empty(firstDocuments.Intersect(secondDocuments));
    }

    [Fact]
    public void Rejecting_a_copied_document_leaves_the_original_enrolment_unchanged()
    {
        var store = NewStore(out var userId);
        var paths = LastPaths;
        AddCategory(paths, userId, "A");
        var candidateId = store.Register(Draft(), userId, "2026-12-02T02:00:00");
        var categoryA = new SqliteProgrammeStore(paths.DatabaseFile).CurrentProgrammes().Single(programme => programme.CategoryCode == "A").CategoryId;
        var secondEnrolment = store.Enrol(candidateId, categoryA, userId, "2026-12-02T03:00:00");
        var original = store.Load(candidateId).Enrolments.Single(enrolment => enrolment.Id != secondEnrolment);
        var source = original.Documents.Single(document => document.Code == "national_id_copy");
        store.AttachFile(source.Id, "Documents/Candidates/id.pdf", "abc123", "2026-12-02T02:10:00");
        store.SetDocumentStatus(source.Id, DocumentStatuses.Validated, "", userId, "2026-12-02T02:11:00");
        store.CopyFile(source.Id, secondEnrolment, "2026-12-02T03:10:00");
        var copied = store.Load(candidateId).Enrolments.Single(enrolment => enrolment.Id == secondEnrolment)
            .Documents.Single(document => document.Code == "national_id_copy");
        store.SetDocumentStatus(copied.Id, DocumentStatuses.Rejected, "", userId, "2026-12-02T03:20:00");

        var after = store.Load(candidateId);
        var kept = after.Enrolments.Single(enrolment => enrolment.Id == original.Id).Documents.Single(document => document.Code == "national_id_copy");
        var changed = after.Enrolments.Single(enrolment => enrolment.Id == secondEnrolment).Documents.Single(document => document.Code == "national_id_copy");
        Assert.Equal(DocumentStatuses.Validated, kept.Status);
        Assert.Equal("Documents/Candidates/id.pdf", kept.FileRelativePath);
        Assert.Equal(DocumentStatuses.Rejected, changed.Status);
        Assert.Equal(kept.FileRelativePath, changed.FileRelativePath);
        Assert.NotEqual(kept.Id, changed.Id);
    }

    [Fact]
    public void Archiving_a_candidate_keeps_the_ledger_row()
    {
        var store = NewStore(out var userId);
        var candidateId = store.Register(Draft(), userId, "2026-12-02T02:00:00");
        var enrolmentId = store.Load(candidateId).Enrolments[0].Id;
        using (var connection = SqliteSession.Open(LastPaths.DatabaseFile))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = @"
INSERT INTO financial_transactions (
    id, public_code, enrolment_id, kind, charge_code, amount_minor, effect, currency_code, occurred_on, recorded_by_user_id, created_at
) VALUES (
    'dddddddd-dddd-4ddd-8ddd-ddddddddddd9', 'TR-CAND-1', $enrolmentId, 'charge', 'registration_fee', 150000, 'increase_balance', 'DZD', '2026-12-02',
    $userId, '2026-12-02T02:05:00'
);";
            command.Parameters.AddWithValue("$enrolmentId", enrolmentId);
            command.Parameters.AddWithValue("$userId", userId.ToString());
            command.ExecuteNonQuery();
        }

        store.Archive(candidateId, userId, "2026-12-02T04:00:00");

        Assert.Empty(store.Search("Benali"));
        var archived = store.Load(candidateId);
        Assert.Equal("archived", archived.Status);
        Assert.Single(archived.Enrolments);
        using var read = SqliteSession.Open(LastPaths.DatabaseFile);
        using var query = read.CreateCommand();
        query.CommandText = "SELECT amount_minor, enrolment_id FROM financial_transactions WHERE public_code = 'TR-CAND-1';";
        using var reader = query.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal(150000, reader.GetInt64(0));
        Assert.Equal(enrolmentId, reader.GetString(1));
    }

    private static DataPaths LastPaths = null!;

    private static SqliteCandidateStore NewStore(out Guid userId)
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m5-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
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
        LastPaths = paths;
        return new SqliteCandidateStore(paths.DatabaseFile);
    }

    private static void AddCategory(DataPaths paths, Guid userId, string code)
    {
        var programmes = new SqliteProgrammeStore(paths.DatabaseFile);
        var current = programmes.CurrentProgrammes().Single(programme => programme.CategoryCode == "B");
        new ProgrammeEditor(programmes).AddCategory(new NewCategory { Code = code, NameFr = "Catégorie " + code, NameAr = "صنف " + code }, new ProgrammeSave
        {
            TheoryMinutes = current.TheoryMinutes,
            PracticalMinutes = current.PracticalMinutes,
            LessonMinutes = current.LessonMinutes,
            Documents = current.Documents.Select(document => new DocumentLine
            {
                TypeId = document.TypeId,
                Code = document.Code,
                LabelFr = document.LabelFr,
                LabelAr = document.LabelAr,
                Mandatory = document.Mandatory
            }).ToList()
        }, userId, "2026-12-02T01:30:00");
    }

    private static CandidateDraft Draft()
    {
        return new CandidateDraft
        {
            FamilyName = "Benali",
            GivenName = "Amine",
            ArabicFamilyName = "بن علي",
            ArabicGivenName = "أمين",
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        };
    }
}
