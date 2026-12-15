using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class LessonStoreTests
{
    [Fact]
    public void Overlapping_lessons_are_rejected_for_the_candidate_the_instructor_and_the_vehicle()
    {
        var editor = Editor(out var candidates, out var fleet, out var userId);
        var categoryA = AddCategory("A");
        var first = candidates.Register(Person("Benali", "Amine"), userId, "2026-12-07T08:00:00");
        var enrolmentB = candidates.Load(first).Enrolments[0].Id;
        var enrolmentA = candidates.Enrol(first, categoryA, userId, "2026-12-07T08:01:00");
        var second = candidates.Register(Person("Cherif", "Lina"), userId, "2026-12-07T08:02:00");
        var otherEnrolment = candidates.Load(second).Enrolments[0].Id;
        var instructorB = Instructor(fleet, "Kaci", ReferenceIds.CategoryB.ToString());
        var instructorBoth = Instructor(fleet, "Saidi", ReferenceIds.CategoryB.ToString(), categoryA);
        var vehicleB = Vehicle(fleet, "11111-116-16", ReferenceIds.CategoryB.ToString());
        var vehicleBoth = Vehicle(fleet, "22222-116-16", ReferenceIds.CategoryB.ToString(), categoryA);

        var booked = Save(editor, enrolmentB, instructorB, vehicleB, "09:00", "10:00", LessonStatuses.Scheduled);
        Assert.Empty(booked.Errors);

        var sameCandidate = Save(editor, enrolmentA, instructorBoth, vehicleBoth, "09:00", "10:00", LessonStatuses.Scheduled);
        Assert.Contains("lesson.overlapCandidate", sameCandidate.Errors);

        var sameInstructor = Save(editor, otherEnrolment, instructorB, vehicleBoth, "09:00", "10:00", LessonStatuses.Scheduled);
        Assert.Contains("lesson.overlapInstructor", sameInstructor.Errors);

        var sameVehicle = Save(editor, otherEnrolment, instructorBoth, vehicleB, "09:00", "10:00", LessonStatuses.Scheduled);
        Assert.Contains("lesson.overlapVehicle", sameVehicle.Errors);

        var adjacent = Save(editor, enrolmentB, instructorB, vehicleB, "10:00", "11:00", LessonStatuses.Scheduled);
        Assert.Empty(adjacent.Errors);
    }

    [Fact]
    public void A_cancelled_lesson_does_not_block_the_slot_or_add_minutes()
    {
        var editor = Editor(out var candidates, out var fleet, out var userId);
        var candidateId = candidates.Register(Person("Benali", "Amine"), userId, "2026-12-07T08:00:00");
        var enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
        var instructor = Instructor(fleet, "Kaci", ReferenceIds.CategoryB.ToString());
        var vehicle = Vehicle(fleet, "11111-116-16", ReferenceIds.CategoryB.ToString());

        var cancelled = Save(editor, enrolmentId, instructor, vehicle, "09:00", "10:00", LessonStatuses.Cancelled);
        Assert.Empty(cancelled.Errors);
        Assert.Equal(0, editor.Progress(enrolmentId).PracticalMinutes);

        var replacement = Save(editor, enrolmentId, instructor, vehicle, "09:00", "10:00", LessonStatuses.Completed);
        Assert.Empty(replacement.Errors);
        Assert.Equal(60, editor.Progress(enrolmentId).PracticalMinutes);
    }

    [Fact]
    public void An_absent_lesson_does_not_add_minutes_or_block_the_slot()
    {
        var editor = Editor(out var candidates, out var fleet, out var userId);
        var candidateId = candidates.Register(Person("Benali", "Amine"), userId, "2026-12-07T08:00:00");
        var enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
        var instructor = Instructor(fleet, "Kaci", ReferenceIds.CategoryB.ToString());
        var vehicle = Vehicle(fleet, "11111-116-16", ReferenceIds.CategoryB.ToString());

        Assert.Empty(Save(editor, enrolmentId, instructor, vehicle, "09:00", "10:00", LessonStatuses.CandidateAbsent).Errors);
        Assert.Empty(Save(editor, enrolmentId, instructor, vehicle, "10:00", "11:00", LessonStatuses.InstructorAbsent).Errors);
        Assert.Equal(0, editor.Progress(enrolmentId).PracticalMinutes);
        Assert.Equal(0, editor.Progress(enrolmentId).TheoryMinutes);

        var replacement = Save(editor, enrolmentId, instructor, vehicle, "09:00", "10:00", LessonStatuses.Scheduled);
        Assert.Empty(replacement.Errors);
    }

    [Fact]
    public void Completing_a_practical_lesson_adds_its_minutes_and_theory_does_not_satisfy_the_practical_total()
    {
        var editor = Editor(out var candidates, out var fleet, out var userId);
        var candidateId = candidates.Register(Person("Benali", "Amine"), userId, "2026-12-07T08:00:00");
        var enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
        var instructor = Instructor(fleet, "Kaci", ReferenceIds.CategoryB.ToString());
        var vehicle = Vehicle(fleet, "11111-116-16", ReferenceIds.CategoryB.ToString());

        var practical = Save(editor, enrolmentId, instructor, vehicle, "09:00", "10:00", LessonStatuses.Completed);
        Assert.Empty(practical.Errors);
        var theory = editor.Save("", new LessonDraft
        {
            EnrolmentId = enrolmentId,
            InstructorId = instructor,
            LessonType = LessonTypes.Theory,
            Status = LessonStatuses.Completed,
            LessonDate = "07/12/2026",
            StartsAt = "10:00",
            EndsAt = "11:00"
        }, "2026-12-07T12:00:00");
        Assert.Empty(theory.Errors);

        var progress = editor.Progress(enrolmentId);
        Assert.Equal(60, progress.PracticalMinutes);
        Assert.Equal(60, progress.TheoryMinutes);
        Assert.Equal(1800, progress.PracticalRequired);
        Assert.False(progress.PracticalRequirementMet);
        Assert.Equal("manual", editor.Open(practical.Id).Transmission);
        Assert.Equal("", editor.Open(theory.Id).VehicleId);

        var day = editor.Lessons(new DateTime(2026, 12, 7), false);
        Assert.Equal(2, day.Count);
        Assert.Empty(editor.Lessons(new DateTime(2026, 12, 8), false));
    }

    [Fact]
    public void Practice_due_lists_candidates_in_a_practical_phase_with_nothing_booked_ahead()
    {
        var editor = Editor(out var candidates, out var fleet, out var userId);
        var exams = new ExamEditor(new SqliteExamStore(LastPaths.DatabaseFile));
        var instructor = Instructor(fleet, "Kaci", ReferenceIds.CategoryB.ToString());
        var vehicle = Vehicle(fleet, "11111-116-16", ReferenceIds.CategoryB.ToString());
        string Enrol(string family, string phase)
        {
            var candidateId = candidates.Register(Person(family, "Amine"), userId, "2026-12-07T08:00:00");
            var enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
            if (phase != Phases.Code)
            {
                Assert.Empty(exams.SetPhase(enrolmentId, phase, userId, "2026-12-07T08:00:00"));
            }

            return enrolmentId;
        }

        var practised = Enrol("Benali", Phases.Manoeuvres);
        Enrol("Cherif", Phases.Circulation);
        Enrol("Hamidi", Phases.Code);
        var booked = Enrol("Rahmani", Phases.Manoeuvres);
        Assert.Empty(Save(editor, practised, instructor, vehicle, "09:00", "10:00", LessonStatuses.Completed).Errors);
        Assert.Empty(Save(editor, booked, instructor, vehicle, "11:00", "12:00", LessonStatuses.Scheduled).Errors);

        var due = editor.PracticeDue(new DateTime(2026, 12, 7, 10, 30, 0));

        Assert.Equal(new[] { "Cherif", "Benali" }, due.Select(row => row.FamilyName));
        Assert.Equal("", due[0].LastPracticalOn);
        Assert.Equal("2026-12-07", due[1].LastPracticalOn);
        Assert.Equal(60, due[1].PracticalMinutes);
        Assert.Equal(due[1].PracticalRequired > 0 ? due[1].PracticalRequired - 60 : (int?)null, due[1].RemainingMinutes);
    }

    private static DataPaths LastPaths = null!;

    private static LessonEditor Editor(out SqliteCandidateStore candidates, out FleetEditor fleet, out Guid userId)
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m7-" + Guid.NewGuid().ToString("N")));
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
        candidates = new SqliteCandidateStore(paths.DatabaseFile);
        var fleetStore = new SqliteFleetStore(paths.DatabaseFile);
        fleet = new FleetEditor(fleetStore);
        return new LessonEditor(new SqliteLessonStore(paths.DatabaseFile), fleetStore);
    }

    private static string AddCategory(string code)
    {
        var programmes = new SqliteProgrammeStore(LastPaths.DatabaseFile);
        var current = programmes.CurrentProgrammes().Single(programme => programme.CategoryCode == "B");
        Assert.Empty(new ProgrammeEditor(programmes).AddCategory(new NewCategory { Code = code, NameFr = "Catégorie " + code, NameAr = "صنف " + code }, new ProgrammeSave
        {
            TheoryMinutes = 1800,
            PracticalMinutes = 1800,
            LessonMinutes = 60,
            Documents = current.Documents.Select(document => new DocumentLine
            {
                TypeId = document.TypeId,
                Code = document.Code,
                LabelFr = document.LabelFr,
                LabelAr = document.LabelAr,
                Mandatory = document.Mandatory
            }).ToList()
        }, null, "2026-12-07T07:00:00"));
        return programmes.CurrentProgrammes().Single(programme => programme.CategoryCode == code).CategoryId;
    }

    private static CandidateDraft Person(string family, string given)
    {
        return new CandidateDraft
        {
            FamilyName = family,
            GivenName = given,
            ArabicFamilyName = family,
            ArabicGivenName = given,
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        };
    }

    private static string Instructor(FleetEditor fleet, string family, params string[] categories)
    {
        var errors = fleet.SaveInstructor("", new InstructorDraft
        {
            FamilyName = family,
            GivenName = "Yanis",
            Phone = "0555111222",
            AddressLine = "Rue 2",
            Qualifications = "B",
            EmploymentStatus = "active",
            CategoryIds = categories.ToList(),
            Availability = new List<AvailabilityWindow> { new AvailabilityWindow { Weekday = 0, StartsAt = "08:00", EndsAt = "12:00" } }
        }, out var id);
        Assert.Empty(errors);
        return id;
    }

    private static string Vehicle(FleetEditor fleet, string registration, params string[] categories)
    {
        var errors = fleet.SaveVehicle("", new VehicleDraft
        {
            RegistrationNumber = registration,
            Brand = "Renault",
            Model = "Clio",
            VehicleType = "Voiture",
            Transmission = "manual",
            Status = "available",
            CategoryIds = categories.ToList()
        }, out var id);
        Assert.Empty(errors);
        return id;
    }

    private static LessonSaveResult Save(LessonEditor editor, string enrolmentId, string instructorId, string vehicleId, string starts, string ends, string status)
    {
        return editor.Save("", new LessonDraft
        {
            EnrolmentId = enrolmentId,
            InstructorId = instructorId,
            VehicleId = vehicleId,
            LessonType = LessonTypes.Practical,
            Status = status,
            LessonDate = "07/12/2026",
            StartsAt = starts,
            EndsAt = ends
        }, "2026-12-07T12:00:00");
    }
}
