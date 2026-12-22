using AutoEcole.Application;
using AutoEcole.Documents;
using Xunit;

namespace AutoEcole.Documents.Tests;

public class OfficialFormsPdfTests
{
    private static string Font()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "spikes", "m0-windows7", "fonts", "NotoNaskhArabic-Regular.ttf"));
    }

    private static string NewPath(string name)
    {
        return Path.Combine(Path.GetTempPath(), "autoecole-" + name + "-" + Guid.NewGuid().ToString("N") + ".pdf");
    }

    private static void AssertPdf(string path, int pages)
    {
        var bytes = File.ReadAllBytes(path);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        var text = System.Text.Encoding.ASCII.GetString(bytes);
        Assert.Contains("Noto", text);
        Assert.Equal(pages, System.Text.RegularExpressions.Regex.Matches(text, @"/Type\s*/Page[^s]").Count);
    }

    [Fact]
    public void Model_01_prints_one_page_per_list()
    {
        var session = new ExamSessionRecord
        {
            CategoryCode = "B",
            CentreName = "الشلف",
            ExamOn = "2026-12-16",
            DepositOn = "2026-12-13",
            InspectorName = "",
            MaxPerList = 15
        };
        for (var list = 1; list <= 2; list++)
        {
            var entries = new List<ExamSessionEntry>();
            for (var position = 1; position <= (list == 1 ? 15 : 3); position++)
            {
                entries.Add(new ExamSessionEntry
                {
                    Position = position,
                    DelegationFileNumber = "15" + position.ToString("000") + "/26",
                    ArabicFamilyName = "سعدي",
                    ArabicGivenName = "رانيا",
                    BirthDate = "2005-03-11",
                    Sex = position % 2 == 0 ? Sexes.Female : Sexes.Male,
                    ExamType = ExamTypes.All[position % 3],
                    Result = ExamResults.Pending,
                    LastExamOn = position % 3 == 0 ? "" : "2026-11-25"
                });
            }

            session.Lists.Add(new ExamSessionList { ListNumber = list, Entries = entries });
        }

        var path = NewPath("modele01");
        OfficialFormsPdf.WriteExamList(OfficialForms.ExamList(session, new SchoolHeading { Wilaya = "Chlef" }), Font(), path);

        AssertPdf(path, 2);
    }

    [Fact]
    public void Annex_04_prints_on_one_page()
    {
        var form = OfficialForms.TrainingCard(
            new SchoolHeading { Name = "مدرسة الأمل", Wilaya = "Chlef" },
            new CandidateFile { ArabicFamilyName = "مباركي", ArabicGivenName = "إلياس", BirthDate = "2004-02-02", AddressLine = "حي 200 مسكن", Commune = "الشلف" },
            new EnrolmentRecord { Id = "e1", RegisteredOn = "2026-07-12", DelegationFileNumber = "12215/26", DelegationFiledOn = "2026-07-20" },
            new[] { new LessonRecord { EnrolmentId = "e1", StartsAt = "2026-08-03T10:00", LessonType = LessonTypes.Practical, Status = LessonStatuses.Completed, DurationMinutes = 60, InstructorFamilyName = "منصوري", InstructorGivenName = "كريم" } },
            new[] { new ExamRecord { ExamType = ExamTypes.Manoeuvres, ExamOn = "2026-10-21", Result = ExamResults.Passed } });

        var path = NewPath("annexe04");
        OfficialFormsPdf.WriteTrainingCard(form, Font(), path);

        AssertPdf(path, 1);
    }

    [Fact]
    public void Annex_04_left_empty_for_handwriting_still_prints_on_one_page()
    {
        var form = OfficialForms.TrainingCard(
            new SchoolHeading { Name = "مدرسة الأمل", Wilaya = "Chlef" },
            new CandidateFile { ArabicFamilyName = "مباركي", ArabicGivenName = "إلياس", BirthDate = "2004-02-02", AddressLine = "حي 200 مسكن", Commune = "الشلف", CreatedOn = "2026-07-01" },
            new EnrolmentRecord { Id = "e1", RegisteredOn = "2026-07-12", SchoolRegisteredOn = "2026-06-28", DelegationFileNumber = "12215/26", DelegationFiledOn = "2026-07-20" },
            new LessonRecord[0], new ExamRecord[0], fillHistory: false);

        var path = NewPath("annexe04-blank");
        OfficialFormsPdf.WriteTrainingCard(form, Font(), path);

        AssertPdf(path, 1);
    }
}
