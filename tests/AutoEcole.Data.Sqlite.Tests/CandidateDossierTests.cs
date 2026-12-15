using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class CandidateDossierTests
{
    private const string Today = "2026-12-14";

    [Fact]
    public void A_document_received_on_paper_waits_for_its_check_with_its_date()
    {
        var editor = Fixture(out var store, out var userId, out var candidateId, out var enrolmentId);
        var photos = Document(store, candidateId, enrolmentId, "identity_photos");

        editor.MarkReceived(photos.Id, userId, "2026-12-14T09:00:00");

        var after = Document(store, candidateId, enrolmentId, "identity_photos");
        Assert.Equal(DocumentStatuses.Submitted, after.Status);
        Assert.Equal(Today, after.SubmittedOn);
        Assert.Equal("", after.FileRelativePath);
    }

    [Fact]
    public void Validating_a_medical_certificate_needs_a_validity_date_still_to_come()
    {
        var editor = Fixture(out var store, out var userId, out var candidateId, out var enrolmentId);
        var medical = Document(store, candidateId, enrolmentId, "medical_certificate");
        Assert.True(medical.HasExpiry);
        editor.AttachFile(medical.Id, "Documents/Candidates/x/medical.pdf", "abc", "2026-12-11T10:00:00");

        Assert.Equal(new[] { "candidate.expiryRequired" }, editor.ReviewDocument(medical.Id, true, true, "", "", userId, Today, "2026-12-14T09:00:00"));
        Assert.Equal(new[] { "candidate.expiryDate" }, editor.ReviewDocument(medical.Id, true, true, "2027-12-10", "", userId, Today, "2026-12-14T09:00:00"));
        Assert.Equal(new[] { "candidate.expiryPast" }, editor.ReviewDocument(medical.Id, true, true, "01/12/2026", "", userId, Today, "2026-12-14T09:00:00"));
        Assert.Empty(editor.ReviewDocument(medical.Id, true, true, "10/12/2027", "", userId, Today, "2026-12-14T09:00:00"));

        var after = Document(store, candidateId, enrolmentId, "medical_certificate");
        Assert.Equal(DocumentStatuses.Validated, after.Status);
        Assert.Equal("2027-12-10", after.ExpiryOn);
        Assert.Equal("2026-12-11", after.SubmittedOn);
    }

    [Fact]
    public void A_refused_document_keeps_its_reason_until_a_new_scan_replaces_it()
    {
        var editor = Fixture(out var store, out var userId, out var candidateId, out var enrolmentId);
        var birth = Document(store, candidateId, enrolmentId, "birth_certificate");
        editor.AttachFile(birth.Id, "Documents/Candidates/x/birth.pdf", "abc", "2026-12-11T10:00:00");

        Assert.Equal(new[] { "candidate.reasonRequired" }, editor.ReviewDocument(birth.Id, false, false, "", " ", userId, Today, "2026-12-14T09:00:00"));
        Assert.Empty(editor.ReviewDocument(birth.Id, false, false, "", "Illisible", userId, Today, "2026-12-14T09:00:00"));
        var refused = Document(store, candidateId, enrolmentId, "birth_certificate");
        Assert.Equal(DocumentStatuses.Rejected, refused.Status);
        Assert.Equal("Illisible", refused.Comments);

        editor.AttachFile(birth.Id, "Documents/Candidates/x/birth-2.pdf", "def", "2026-12-15T10:00:00");
        var again = Document(store, candidateId, enrolmentId, "birth_certificate");
        Assert.Equal(DocumentStatuses.Submitted, again.Status);
        Assert.Equal("", again.Comments);
        Assert.Equal("2026-12-15", again.SubmittedOn);
    }

    [Fact]
    public void Replacing_the_scan_of_a_validated_document_sends_it_back_to_the_check()
    {
        var editor = Fixture(out var store, out var userId, out var candidateId, out var enrolmentId);
        var residence = Document(store, candidateId, enrolmentId, "residence_certificate");
        editor.AttachFile(residence.Id, "Documents/Candidates/x/residence.pdf", "abc", "2026-12-11T10:00:00");
        Assert.Empty(editor.ReviewDocument(residence.Id, true, residence.HasExpiry, "", "", userId, Today, "2026-12-14T09:00:00"));

        editor.AttachFile(residence.Id, "Documents/Candidates/x/residence-2.pdf", "def", "2026-12-16T10:00:00");

        Assert.Equal(DocumentStatuses.Submitted, Document(store, candidateId, enrolmentId, "residence_certificate").Status);
    }

    [Fact]
    public void A_second_open_enrolment_in_the_same_category_is_refused()
    {
        var editor = Fixture(out var store, out var userId, out var candidateId, out var enrolmentId);
        var category = store.Load(candidateId).Enrolments[0].CategoryId;

        Assert.Equal(new[] { "candidate.categoryMissing" }, editor.Enrol(candidateId, "", userId, "2026-12-14T09:00:00", out _));
        Assert.Equal(new[] { "candidate.enrolmentOpen" }, editor.Enrol(candidateId, category, userId, "2026-12-14T09:00:00", out var none));
        Assert.Equal("", none);
    }

    private static CandidateEditor Fixture(out SqliteCandidateStore store, out Guid userId, out string candidateId, out string enrolmentId)
    {
        var database = TestSchool.Create(out userId);
        var candidates = new SqliteCandidateStore(database);
        store = candidates;
        enrolmentId = ExamStoreTests.Enrol(candidates, userId);
        var enrolment = enrolmentId;
        candidateId = candidates.Search("").Select(summary => summary.Id).First(id => candidates.Load(id).Enrolments.Any(item => item.Id == enrolment));
        return new CandidateEditor(store);
    }

    private static EnrolmentDocument Document(SqliteCandidateStore store, string candidateId, string enrolmentId, string code)
    {
        return store.Load(candidateId).Enrolments.Single(enrolment => enrolment.Id == enrolmentId).Documents.Single(document => document.Code == code);
    }
}
