using System.Globalization;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class CandidateHistoryTests
{
    [Fact]
    public void Creation_changes_archiving_and_restoring_are_kept_with_who_and_what()
    {
        var database = TestSchool.Create(out var userId);
        var editor = new CandidateEditor(new SqliteCandidateStore(database));
        var draft = Draft("O'Brien \"Bob\"", "Amine", "02/01/2000");
        Assert.Empty(editor.Register(draft, userId, "2026-12-15T09:00:00", out var candidateId));

        draft.Phone = "0661 23 45 67";
        draft.ArabicFamilyName = "بن علي";
        Assert.Empty(editor.Update(candidateId, draft, userId, "2026-12-15T10:00:00"));
        Assert.Empty(editor.Update(candidateId, draft, userId, "2026-12-15T10:30:00"));
        editor.Archive(candidateId, userId, "2026-12-15T11:00:00");
        editor.Restore(candidateId, userId, "2026-12-15T12:00:00");

        var history = editor.History(candidateId);
        Assert.Equal(
            new[] { CandidateOperations.Restore, CandidateOperations.Archive, CandidateOperations.Update, CandidateOperations.Create },
            history.Select(entry => entry.Operation));
        Assert.All(history, entry => Assert.Equal("Amina Bensalem", entry.UserName));

        var created = history[3];
        Assert.Equal("B", created.CategoryCode);
        Assert.StartsWith("EN-", created.EnrolmentCode);

        var changes = history[2].Changes;
        Assert.Equal(new[] { CandidateFields.ArabicFamily, CandidateFields.Phone }, changes.Select(change => change.Field));
        Assert.Equal("", changes[0].Before);
        Assert.Equal("بن علي", changes[0].After);
        Assert.Equal("0555000000", changes[1].Before);
        Assert.Equal("0661 23 45 67", changes[1].After);
        Assert.Equal("O'Brien \"Bob\"", new SqliteCandidateStore(database).Load(candidateId).FamilyName);
    }

    [Fact]
    public void A_new_enrolment_is_in_the_history()
    {
        var database = TestSchool.Create(out var userId);
        var store = new SqliteCandidateStore(database);
        var editor = new CandidateEditor(store);
        Assert.Empty(editor.Register(Draft("Benali", "Amine", "02/01/2000"), userId, "2026-12-15T09:00:00", out var candidateId));
        var enrolmentId = store.Load(candidateId).Enrolments[0].Id;
        using (var connection = SqliteSession.Open(database))
        {
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE enrolments SET status = 'passed' WHERE id = $id;";
            command.Parameters.AddWithValue("$id", enrolmentId);
            command.ExecuteNonQuery();
        }

        Assert.Empty(editor.Enrol(candidateId, ReferenceIds.CategoryB.ToString(), userId, "2026-12-16T09:00:00", out _));

        var latest = editor.History(candidateId)[0];
        Assert.Equal(CandidateOperations.Enrol, latest.Operation);
        Assert.Equal("B", latest.CategoryCode);
    }

    [Fact]
    public void The_same_name_is_found_whatever_the_case_accents_and_spaces()
    {
        var database = TestSchool.Create(out var userId);
        var editor = new CandidateEditor(new SqliteCandidateStore(database));
        Assert.Empty(editor.Register(Draft("BENALI", "Hélène", "02/01/2000"), userId, "2026-12-15T09:00:00", out var first));
        Assert.Empty(editor.Register(Draft("Benali", "Karim", "02/01/2000"), userId, "2026-12-15T09:00:00", out _));

        var found = editor.PossibleDuplicates(" benali ", "helene");
        Assert.Equal(first, Assert.Single(found).Id);
        Assert.Equal("B", found[0].CategoryCode);
        Assert.Equal("2000-01-02", found[0].BirthDate);
        Assert.Empty(editor.PossibleDuplicates("Benali", "Hélène", first));
        Assert.Empty(editor.PossibleDuplicates("Benali", ""));
    }

    [Fact]
    public void The_parental_authorization_is_mandatory_until_18()
    {
        var database = TestSchool.Create(out var userId);
        var store = new SqliteCandidateStore(database);
        var editor = new CandidateEditor(store);
        var today = DateTime.Today;
        var minorBirth = today.AddYears(-18).AddDays(1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var adultBirth = today.AddYears(-18).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        Assert.Empty(editor.Register(Draft("Saadi", "Rania", minorBirth), userId, "2026-12-15T09:00:00", out var minor));
        Assert.Empty(editor.Register(Draft("Saadi", "Yanis", adultBirth), userId, "2026-12-15T09:00:00", out var adult));

        bool ParentalMandatory(string candidateId) => store.Load(candidateId).Enrolments[0].Documents
            .Single(document => document.Code == CandidateRules.ParentalAuthorization).Mandatory;
        Assert.True(ParentalMandatory(minor));
        Assert.False(ParentalMandatory(adult));

        var board = new SqliteCandidateBoardStore(database).Rows();
        var minorRow = board.Single(row => row.GivenName == "Rania");
        var adultRow = board.Single(row => row.GivenName == "Yanis");
        Assert.Equal(adultRow.MissingDocuments + 1, minorRow.MissingDocuments);
    }

    [Fact]
    public void A_list_already_deposited_is_found_for_the_edit_warning()
    {
        var sessions = ExamSessionStoreTests.Sessions(out var candidates, out var userId, out var database);
        var sessionId = ExamSessionStoreTests.NewSession(sessions, userId);
        var enrolmentId = ExamSessionStoreTests.Ready(candidates, userId, "Benali", "M");
        Assert.Empty(sessions.Enrol(sessionId, enrolmentId, userId, "2026-12-10", "2026-12-10T09:00:00").Errors);
        var candidateId = new SqliteCandidateBoardStore(database).Rows().Single(row => row.EnrolmentId == enrolmentId).CandidateId;

        var deposited = Assert.Single(candidates.Load(candidateId).DepositedSessions);
        Assert.Equal("2026-12-16", deposited.ExamOn);
        Assert.Equal("2026-12-13", deposited.DepositOn);
    }

    private static CandidateDraft Draft(string family, string given, string birth)
    {
        return new CandidateDraft
        {
            FamilyName = family,
            GivenName = given,
            BirthDate = birth,
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Chlef",
            Sex = Sexes.Female,
            CategoryId = ReferenceIds.CategoryB.ToString()
        };
    }
}
