using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class FleetStoreTests
{
    [Fact]
    public void A_vehicle_under_maintenance_is_not_offered_for_a_practical_lesson()
    {
        var editor = Editor();
        var instructor = SaveInstructor(editor, ReferenceIds.CategoryB.ToString());
        var ready = SaveVehicle(editor, "12345-116-16", "available");
        var workshop = SaveVehicle(editor, "67890-116-16", "under_maintenance");

        var offer = editor.OfferPractical(ReferenceIds.CategoryB.ToString());

        Assert.Contains(instructor, offer.InstructorIds);
        Assert.Contains(ready, offer.VehicleIds);
        Assert.DoesNotContain(workshop, offer.VehicleIds);
    }

    [Fact]
    public void A_category_mismatch_is_rejected()
    {
        var editor = Editor();
        var paths = LastPaths;
        AddCategory(paths, "A");
        var categoryA = new SqliteProgrammeStore(paths.DatabaseFile).CurrentProgrammes().Single(programme => programme.CategoryCode == "A").CategoryId;
        var instructor = SaveInstructor(editor, ReferenceIds.CategoryB.ToString());
        var vehicle = SaveVehicle(editor, "12345-116-16", "available");

        var decision = editor.CheckPractical(new AssignmentRequest
        {
            CategoryId = categoryA,
            InstructorId = instructor,
            VehicleId = vehicle,
            Weekday = 0,
            StartsAt = "09:00",
            EndsAt = "10:00",
            LessonDate = "2026-12-07"
        });

        Assert.False(decision.Accepted);
        Assert.Contains("fleet.instructorCategory", decision.Errors);
        Assert.Contains("fleet.vehicleCategory", decision.Errors);
    }

    [Fact]
    public void An_expiry_inside_the_warning_window_is_visible_and_a_lesson_outside_hours_warns()
    {
        var editor = Editor();
        var instructor = SaveInstructor(editor, ReferenceIds.CategoryB.ToString());
        editor.SaveVehicle("", new VehicleDraft
        {
            RegistrationNumber = "12345-116-16",
            Brand = "Renault",
            Model = "Clio",
            VehicleType = "Voiture",
            Transmission = "manual",
            InsuranceExpiresOn = "20/12/2026",
            InspectionExpiresOn = "01/12/2026",
            Status = "available",
            CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() }
        }, out var vehicleId);

        var listed = editor.SaveVehicle(vehicleId, new VehicleDraft
        {
            RegistrationNumber = "12345-116-16",
            Brand = "Renault",
            Model = "Clio",
            VehicleType = "Voiture",
            Transmission = "manual",
            InsuranceExpiresOn = "20/12/2026",
            InspectionExpiresOn = "01/12/2026",
            Status = "available",
            CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() }
        }, out _);
        Assert.Empty(listed);
        var record = new SqliteFleetStore(LastPaths.DatabaseFile).LoadVehicle(vehicleId, new DateTime(2026, 12, 3), 30);
        Assert.True(record.InsuranceWarning);
        Assert.True(record.InspectionWarning);

        var decision = editor.CheckPractical(new AssignmentRequest
        {
            CategoryId = ReferenceIds.CategoryB.ToString(),
            InstructorId = instructor,
            VehicleId = vehicleId,
            Weekday = 0,
            StartsAt = "18:00",
            EndsAt = "19:00",
            LessonDate = "2026-12-07"
        });
        Assert.True(decision.Accepted);
        Assert.Contains("fleet.outsideHours", decision.Warnings);
        Assert.Contains("fleet.insuranceDue", decision.Warnings);
        Assert.Contains("fleet.inspectionExpired", decision.Warnings);
    }

    private static DataPaths LastPaths = null!;

    private static FleetEditor Editor()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m6-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        LastPaths = paths;
        return new FleetEditor(new SqliteFleetStore(paths.DatabaseFile));
    }

    private static string SaveInstructor(FleetEditor editor, string categoryId)
    {
        var errors = editor.SaveInstructor("", new InstructorDraft
        {
            FamilyName = "Kaci",
            GivenName = "Yanis",
            Phone = "0555111222",
            AddressLine = "Rue 2",
            Qualifications = "B",
            EmploymentStatus = "active",
            CategoryIds = new List<string> { categoryId },
            Availability = new List<AvailabilityWindow> { new AvailabilityWindow { Weekday = 0, StartsAt = "08:00", EndsAt = "12:00" } }
        }, out var id);
        Assert.Empty(errors);
        return id;
    }

    private static string SaveVehicle(FleetEditor editor, string registration, string status)
    {
        var errors = editor.SaveVehicle("", new VehicleDraft
        {
            RegistrationNumber = registration,
            Brand = "Renault",
            Model = "Clio",
            VehicleType = "Voiture",
            Transmission = "manual",
            Status = status,
            CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() }
        }, out var id);
        Assert.Empty(errors);
        return id;
    }

    private static void AddCategory(DataPaths paths, string code)
    {
        var programmes = new SqliteProgrammeStore(paths.DatabaseFile);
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
        }, null, "2026-12-03T10:00:00"));
    }
}
