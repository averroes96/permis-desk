using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class OfficialFormsTests
{
    private static ExamSessionEntry Entry(int position, string sex, string type, string result, string lastExamOn = "")
    {
        return new ExamSessionEntry
        {
            Position = position,
            DelegationFileNumber = "1540" + position + "/26",
            FamilyName = "Benali",
            GivenName = "Amine",
            ArabicFamilyName = position == 1 ? "بن علي" : "",
            ArabicGivenName = position == 1 ? "أمين" : "",
            BirthDate = "2004-01-02",
            Sex = sex,
            ExamType = type,
            Result = result,
            LastExamOn = lastExamOn
        };
    }

    private static ExamSessionRecord Session(params ExamSessionEntry[] entries)
    {
        return new ExamSessionRecord
        {
            CategoryCode = "B",
            CentreName = "الشلف",
            ExamOn = "2026-12-16",
            DepositOn = "2026-12-13",
            MaxPerList = 15,
            Lists = new List<ExamSessionList> { new ExamSessionList { ListNumber = 1, Entries = entries.ToList() } }
        };
    }

    [Fact]
    public void Model_01_fills_one_page_per_list_with_every_slot_numbered()
    {
        var form = OfficialForms.ExamList(
            Session(Entry(2, Sexes.Female, ExamTypes.Manoeuvres, ExamResults.Pending, "2026-11-25"), Entry(1, Sexes.Male, ExamTypes.Code, ExamResults.Pending)),
            new SchoolHeading { Wilaya = "Chlef" });

        Assert.Equal("الشلف", form.Wilaya);
        Assert.Equal("2026/12/13", form.DepositDate);
        Assert.Equal("2026/12/16", form.ExamDate);
        var page = Assert.Single(form.Pages);
        Assert.Equal("المركبة الأولى", page.SideLabel);
        Assert.Equal(15, page.Rows.Count);
        Assert.Equal("01", page.Rows[0].Number);
        Assert.Equal("بن علي أمين", page.Rows[0].Name);
        Assert.Equal("2004/01/02", page.Rows[0].BirthDate);
        Assert.Equal("قانون المرور", page.Rows[0].Exam);
        Assert.Equal(OfficialForms.FirstAttempt, page.Rows[0].LastExam);
        Assert.Equal("", page.Rows[0].Result);
        Assert.Equal("Benali Amine", page.Rows[1].Name);
        Assert.Equal("2026/11/25", page.Rows[1].LastExam);
        Assert.Equal("15", page.Rows[14].Number);
        Assert.Equal("", page.Rows[14].Name);
    }

    [Fact]
    public void Model_01_leaves_the_passed_columns_to_the_inspector_until_results_exist()
    {
        var before = OfficialForms.ExamList(
            Session(Entry(1, Sexes.Male, ExamTypes.Code, ExamResults.Pending), Entry(2, Sexes.Female, ExamTypes.Code, ExamResults.Pending)),
            new SchoolHeading()).Pages[0].Tally;
        Assert.Equal(new[] { "قانون المرور", "مناورات", "سياقة", "مجموع" }, before.Select(row => row.Label));
        Assert.Equal("01", before[0].ExaminedMen);
        Assert.Equal("01", before[0].ExaminedWomen);
        Assert.Equal("", before[0].PassedMen);
        Assert.True(before[3].IsTotal);

        var after = OfficialForms.ExamList(
            Session(Entry(1, Sexes.Male, ExamTypes.Code, ExamResults.Passed), Entry(2, Sexes.Female, ExamTypes.Code, ExamResults.Absent)),
            new SchoolHeading()).Pages[0];
        Assert.Equal("01", after.Tally[0].PassedMen);
        Assert.Equal("00", after.Tally[0].ExaminedWomen);
        Assert.Equal("ناجح", after.Rows[0].Result);
        Assert.Equal("غائب", after.Rows[1].Result);
    }

    [Fact]
    public void Annex_04_lists_practical_lessons_by_kind_and_the_practical_exams()
    {
        var enrolment = new EnrolmentRecord { Id = "e1", RegisteredOn = "2026-07-12", DelegationFileNumber = "12215/26", DelegationFiledOn = "2026-07-20" };
        var file = new CandidateFile { FamilyName = "Mebarki", GivenName = "Ilyes", ArabicFamilyName = "مباركي", ArabicGivenName = "إلياس", BirthDate = "2004-02-02", BirthPlace = "Chlef", AddressLine = "Cité 200 logements", Commune = "Chlef" };
        LessonRecord Lesson(string day, string type = LessonTypes.Practical, string status = LessonStatuses.Completed, string instructor = "Mansouri") =>
            new LessonRecord { EnrolmentId = "e1", StartsAt = day + "T10:00", LessonType = type, Status = status, DurationMinutes = 60, InstructorFamilyName = instructor, InstructorGivenName = "Karim" };
        var lessons = new[]
        {
            Lesson("2026-08-03"),
            Lesson("2026-08-10"),
            Lesson("2026-08-12", LessonTypes.Theory),
            Lesson("2026-08-17", status: LessonStatuses.Cancelled),
            Lesson("2026-10-26", instructor: "Haddad")
        };
        var exams = new[]
        {
            new ExamRecord { ExamType = ExamTypes.Code, ExamOn = "2026-07-30", Result = ExamResults.Passed },
            new ExamRecord { ExamType = ExamTypes.Manoeuvres, ExamOn = "2026-10-21", Result = ExamResults.Passed },
            new ExamRecord { ExamType = ExamTypes.Circulation, ExamOn = "2026-12-16", Result = ExamResults.Pending }
        };

        var form = OfficialForms.TrainingCard(new SchoolHeading { Name = "الأمل", Wilaya = "02" }, file, enrolment, lessons, exams);

        Assert.Equal("الأمل — ولاية الشلف", form.School);
        Assert.Equal("مباركي إلياس", form.Name);
        Assert.Equal("2004/02/02 بالشلف", form.BirthDate);
        Assert.Equal("Cité 200 logements، Chlef", form.Address);
        Assert.Equal("2026/07/12", form.RegisteredOn);
        Assert.Equal("2026/07/20", form.DelegationFiledOn);
        Assert.Equal("12215/26", form.DelegationNumber);
        Assert.Equal(TrainingCardForm.MinimumRows, form.Rows.Count);
        Assert.Equal("مناورات — حصة 1 (ساعة)", form.Rows[0].Session);
        Assert.Equal("مناورات — حصة 2 (ساعة)", form.Rows[1].Session);
        Assert.Equal("امتحان المناورات", form.Rows[2].Session);
        Assert.Equal("ناجح", form.Rows[2].Remark);
        Assert.Equal("سياقة — حصة 1 (ساعة)", form.Rows[3].Session);
        Assert.Equal("2026/12/16", form.Rows[4].Date);
        Assert.Equal("", form.Rows[4].Remark);
        Assert.Equal("", form.Rows[5].Date);
        Assert.Equal("Mansouri Karim", form.Instructor);
    }

    [Fact]
    public void Annex_04_history_stays_empty_when_the_school_writes_it_by_hand()
    {
        var enrolment = new EnrolmentRecord { Id = "e1", RegisteredOn = "2026-07-12", DelegationFileNumber = "12215/26", DelegationFiledOn = "2026-07-20" };
        var file = new CandidateFile { FamilyName = "Mebarki", GivenName = "Ilyes", ArabicFamilyName = "مباركي", ArabicGivenName = "إلياس", BirthDate = "2004-02-02", AddressLine = "Cité 200 logements", Commune = "Chlef" };
        var lessons = new[] { new LessonRecord { EnrolmentId = "e1", StartsAt = "2026-08-03T10:00", LessonType = LessonTypes.Practical, Status = LessonStatuses.Completed, DurationMinutes = 60, InstructorFamilyName = "Mansouri", InstructorGivenName = "Karim" } };
        var exams = new[] { new ExamRecord { ExamType = ExamTypes.Manoeuvres, ExamOn = "2026-10-21", Result = ExamResults.Passed } };
        var school = new SchoolHeading { Name = "الأمل", Wilaya = "02" };

        var filled = OfficialForms.TrainingCard(school, file, enrolment, lessons, exams);
        var blank = OfficialForms.TrainingCard(school, file, enrolment, lessons, exams, fillHistory: false);

        Assert.Equal("مناورات — حصة 1 (ساعة)", filled.Rows[0].Session);
        Assert.Equal("Mansouri Karim", filled.Instructor);

        // The table and the instructor are left for handwriting; the identity and the dates are still filled.
        Assert.Equal(TrainingCardForm.MinimumRows, blank.Rows.Count);
        Assert.All(blank.Rows, row => Assert.Equal("", row.Date + row.Session + row.Remark));
        Assert.Equal("", blank.Instructor);
        Assert.Equal(filled.Name, blank.Name);
        Assert.Equal(filled.Address, blank.Address);
        Assert.Equal(filled.RegisteredOn, blank.RegisteredOn);
        Assert.Equal("2026/07/20", blank.DelegationFiledOn);
        Assert.Equal("12215/26", blank.DelegationNumber);
    }

    [Fact]
    public void Annex_04_registration_date_is_the_typed_one_else_the_file_creation_day_else_the_enrolment_day()
    {
        var file = new CandidateFile { CreatedOn = "2026-06-30" };
        Assert.Equal("2026/07/05", OfficialForms.FormDate(OfficialForms.SchoolRegisteredOn(file, new EnrolmentRecord { SchoolRegisteredOn = "2026-07-05", RegisteredOn = "2026-07-12" })));
        Assert.Equal("2026/06/30", OfficialForms.FormDate(OfficialForms.SchoolRegisteredOn(file, new EnrolmentRecord { RegisteredOn = "2026-07-12" })));
        Assert.Equal("2026/07/12", OfficialForms.FormDate(OfficialForms.SchoolRegisteredOn(new CandidateFile(), new EnrolmentRecord { RegisteredOn = "2026-07-12" })));
    }

    [Theory]
    [InlineData("2004-02-02", "", "2004/02/02")]
    [InlineData("2004-02-02", "وهران", "2004/02/02 بوهران")]
    [InlineData("2004-02-02", "31", "2004/02/02 بوهران")]
    [InlineData("2004-02-02", "Marseille", "2004/02/02 — Marseille")]
    public void Birth_line_reads_like_the_paper_form(string date, string place, string printed)
    {
        Assert.Equal(printed, OfficialForms.BirthLine(date, place));
    }

    [Theory]
    [InlineData("Chlef", "الشلف")]
    [InlineData(" chlef ", "الشلف")]
    [InlineData("2", "الشلف")]
    [InlineData("Aïn-Témouchent", "عين تموشنت")]
    [InlineData("Algiers", "الجزائر")]
    [InlineData("58", "المنيعة")]
    [InlineData("الشلف", "الشلف")]
    [InlineData("Somewhere", "Somewhere")]
    [InlineData("", "")]
    public void Wilayas_print_in_Arabic(string typed, string printed)
    {
        Assert.Equal(printed, Wilayas.Arabic(typed));
    }
}
