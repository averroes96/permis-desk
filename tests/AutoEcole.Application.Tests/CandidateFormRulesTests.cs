using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class CandidateFormRulesTests
{
    [Theory]
    [InlineData("15/12/2008", "2026-12-15", 18)]
    [InlineData("16/12/2008", "2026-12-15", 17)]
    [InlineData("2004-01-02", "2026-12-15", 22)]
    [InlineData("29/02/2008", "2026-02-28", 17)]
    public void Age_counts_whole_years(string birth, string today, int expected)
    {
        Assert.Equal(expected, CandidateRules.Age(birth, today));
    }

    [Fact]
    public void Minor_means_under_18_and_a_wrong_date_is_no_age()
    {
        Assert.True(CandidateRules.IsMinor("16/12/2008", "2026-12-15"));
        Assert.False(CandidateRules.IsMinor("15/12/2008", "2026-12-15"));
        Assert.Null(CandidateRules.Age("31/02/2008", "2026-12-15"));
        Assert.False(CandidateRules.IsMinor("", "2026-12-15"));
    }

    [Fact]
    public void Field_errors_name_each_field()
    {
        var errors = CandidateRules.FieldErrors(new CandidateDraft { FamilyName = "Benali", BirthDate = "2/1/2004", Phone = " " }, true);

        Assert.False(errors.ContainsKey(CandidateFields.Family));
        Assert.Equal("candidate.field.required", errors[CandidateFields.Given]);
        Assert.Equal("candidate.field.date", errors[CandidateFields.Birth]);
        Assert.Equal("candidate.field.sex", errors[CandidateFields.Sex]);
        Assert.Equal("candidate.field.required", errors[CandidateFields.Phone]);
        Assert.Equal("candidate.categoryMissing", errors[CandidateFields.Category]);
        Assert.False(CandidateRules.FieldErrors(new CandidateDraft(), false).ContainsKey(CandidateFields.Category));
    }

    [Fact]
    public void Changes_list_only_what_differs()
    {
        var file = new CandidateFile
        {
            FamilyName = "BENALI", GivenName = "Amine", BirthDate = "2004-01-02", Sex = "M", Phone = "0550 00 00 00",
            AddressLine = "Cité 200", Commune = "Chlef", PhotoRelativePath = "Documents/a.jpg"
        };
        var draft = new CandidateDraft
        {
            FamilyName = " BENALI ", GivenName = "Amine", BirthDate = "02/01/2004", Sex = "F", Phone = "0661 23 45 67",
            AddressLine = "Cité 200", Commune = "Chlef", PhotoRelativePath = "Documents/a.jpg"
        };

        var changes = CandidateRules.Changes(file, draft);

        Assert.Equal(new[] { CandidateFields.Sex, CandidateFields.Phone }, changes.Select(change => change.Field));
        Assert.Equal("M", changes[0].Before);
        Assert.Equal("F", changes[0].After);
        Assert.True(CandidateFields.Official(CandidateFields.Sex));
        Assert.False(CandidateFields.Official(CandidateFields.Phone));
    }

    [Fact]
    public void Name_key_ignores_case_accents_and_spacing()
    {
        Assert.Equal("HELENE", CandidateRules.NameKey(" hélène "));
        Assert.Equal("BEN ALI", CandidateRules.NameKey("Ben   Ali"));
    }
}
