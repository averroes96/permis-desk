using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    public sealed class AvailabilityWindow
    {
        public int Weekday { get; set; }

        public string StartsAt { get; set; } = "";

        public string EndsAt { get; set; } = "";
    }

    public sealed class InstructorDraft
    {
        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Qualifications { get; set; } = "";

        public string EmploymentStatus { get; set; } = "active";

        public string Notes { get; set; } = "";

        public List<string> CategoryIds { get; set; } = new List<string>();

        public List<AvailabilityWindow> Availability { get; set; } = new List<AvailabilityWindow>();
    }

    public sealed class InstructorRecord
    {
        public string Id { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Qualifications { get; set; } = "";

        public string EmploymentStatus { get; set; } = "";

        public string Notes { get; set; } = "";

        public List<string> CategoryIds { get; set; } = new List<string>();

        public List<AvailabilityWindow> Availability { get; set; } = new List<AvailabilityWindow>();
    }

    public sealed class VehicleDraft
    {
        public string RegistrationNumber { get; set; } = "";

        public string Brand { get; set; } = "";

        public string Model { get; set; } = "";

        public string VehicleType { get; set; } = "";

        public string Transmission { get; set; } = "manual";

        public string InsuranceExpiresOn { get; set; } = "";

        public string InspectionExpiresOn { get; set; } = "";

        public string Status { get; set; } = "available";

        public string Notes { get; set; } = "";

        public List<string> CategoryIds { get; set; } = new List<string>();
    }

    public sealed class VehicleRecord
    {
        public string Id { get; set; } = "";

        public string RegistrationNumber { get; set; } = "";

        public string Brand { get; set; } = "";

        public string Model { get; set; } = "";

        public string VehicleType { get; set; } = "";

        public string Transmission { get; set; } = "";

        public string InsuranceExpiresOn { get; set; } = "";

        public string InspectionExpiresOn { get; set; } = "";

        public string Status { get; set; } = "";

        public string Notes { get; set; } = "";

        public List<string> CategoryIds { get; set; } = new List<string>();

        public bool InsuranceWarning { get; set; }

        public bool InspectionWarning { get; set; }
    }

    public sealed class PracticalOffer
    {
        public List<string> InstructorIds { get; set; } = new List<string>();

        public List<string> VehicleIds { get; set; } = new List<string>();
    }

    public sealed class AssignmentRequest
    {
        public string CategoryId { get; set; } = "";

        public string InstructorId { get; set; } = "";

        public string VehicleId { get; set; } = "";

        public int Weekday { get; set; }

        public string StartsAt { get; set; } = "";

        public string EndsAt { get; set; } = "";

        public string LessonDate { get; set; } = "";
    }

    public sealed class AssignmentDecision
    {
        public bool Accepted { get; set; }

        public List<string> Errors { get; set; } = new List<string>();

        public List<string> Warnings { get; set; } = new List<string>();
    }

    public interface IFleetStore
    {
        IReadOnlyList<InstructorRecord> Instructors();

        InstructorRecord LoadInstructor(string id);

        string SaveInstructor(string id, InstructorDraft draft);

        IReadOnlyList<VehicleRecord> Vehicles(DateTime today, int warningDays);

        VehicleRecord LoadVehicle(string id, DateTime today, int warningDays);

        string SaveVehicle(string id, VehicleDraft draft);

        int ExpiryWarningDays();
    }

    public static class FleetRules
    {
        public static IReadOnlyList<string> ValidateInstructor(InstructorDraft draft)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(draft.FamilyName) || string.IsNullOrWhiteSpace(draft.GivenName) || string.IsNullOrWhiteSpace(draft.Phone) || string.IsNullOrWhiteSpace(draft.AddressLine))
            {
                errors.Add("fleet.required");
            }

            if (draft.EmploymentStatus != "active" && draft.EmploymentStatus != "inactive")
            {
                errors.Add("fleet.status");
            }

            if (draft.CategoryIds.Count == 0 || draft.CategoryIds.Any(string.IsNullOrWhiteSpace))
            {
                errors.Add("fleet.categoryRequired");
            }

            if (draft.Availability.Any(window => !TimeFits(window.StartsAt, window.EndsAt) || window.Weekday < 0 || window.Weekday > 6))
            {
                errors.Add("fleet.availability");
            }

            return errors.Distinct().ToList();
        }

        public static IReadOnlyList<string> ValidateVehicle(VehicleDraft draft)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(draft.RegistrationNumber) || string.IsNullOrWhiteSpace(draft.Brand) || string.IsNullOrWhiteSpace(draft.Model) || string.IsNullOrWhiteSpace(draft.VehicleType))
            {
                errors.Add("fleet.required");
            }

            if (draft.Transmission != "manual" && draft.Transmission != "automatic")
            {
                errors.Add("fleet.transmission");
            }

            if (draft.Status != "available" && draft.Status != "in_use" && draft.Status != "under_maintenance" && draft.Status != "unavailable")
            {
                errors.Add("fleet.status");
            }

            if (!OptionalDate(draft.InsuranceExpiresOn) || !OptionalDate(draft.InspectionExpiresOn))
            {
                errors.Add("fleet.date");
            }

            if (draft.CategoryIds.Count == 0)
            {
                errors.Add("fleet.categoryRequired");
            }

            return errors.Distinct().ToList();
        }

        public static bool TimeFits(string startsAt, string endsAt)
        {
            return Minutes(startsAt) is int start && Minutes(endsAt) is int end && end > start;
        }

        public static int? Minutes(string value)
        {
            if (!DateTime.TryParseExact((value ?? "").Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            return time.Hour * 60 + time.Minute;
        }

        public static bool OptionalDate(string value)
        {
            return string.IsNullOrWhiteSpace(value) || DateTime.TryParseExact(value.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        }

        public static string ToIsoDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "";
            }

            return DateTime.ParseExact(value.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string ToDisplayDate(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso))
            {
                return "";
            }

            return DateTime.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }
    }

    public sealed class FleetEditor
    {
        private readonly IFleetStore _store;

        public FleetEditor(IFleetStore store)
        {
            _store = store;
        }

        public IReadOnlyList<InstructorRecord> Instructors()
        {
            return _store.Instructors();
        }

        public InstructorRecord OpenInstructor(string id)
        {
            return _store.LoadInstructor(id);
        }

        public IReadOnlyList<VehicleRecord> Vehicles()
        {
            return _store.Vehicles(DateTime.Today, _store.ExpiryWarningDays());
        }

        public VehicleRecord OpenVehicle(string id)
        {
            return _store.LoadVehicle(id, DateTime.Today, _store.ExpiryWarningDays());
        }

        public IReadOnlyList<string> SaveInstructor(string id, InstructorDraft draft, out string savedId)
        {
            savedId = "";
            var errors = FleetRules.ValidateInstructor(draft).ToList();
            if (errors.Count > 0)
            {
                return errors;
            }

            savedId = _store.SaveInstructor(id, draft);
            return errors;
        }

        public IReadOnlyList<string> SaveVehicle(string id, VehicleDraft draft, out string savedId)
        {
            savedId = "";
            var errors = FleetRules.ValidateVehicle(draft).ToList();
            if (errors.Count > 0)
            {
                return errors;
            }

            try
            {
                savedId = _store.SaveVehicle(id, draft);
            }
            catch (InvalidOperationException exception) when (exception.Message == "fleet.registrationTaken")
            {
                errors.Add("fleet.registrationTaken");
            }

            return errors;
        }

        public PracticalOffer OfferPractical(string categoryId)
        {
            var offer = new PracticalOffer();
            offer.InstructorIds.AddRange(_store.Instructors()
                .Where(instructor => instructor.EmploymentStatus == "active" && instructor.CategoryIds.Contains(categoryId))
                .Select(instructor => instructor.Id));
            offer.VehicleIds.AddRange(_store.Vehicles(DateTime.Today, _store.ExpiryWarningDays())
                .Where(vehicle => vehicle.Status != "under_maintenance" && vehicle.Status != "unavailable" && vehicle.CategoryIds.Contains(categoryId))
                .Select(vehicle => vehicle.Id));
            return offer;
        }

        public AssignmentDecision CheckPractical(AssignmentRequest request)
        {
            var decision = new AssignmentDecision();
            var instructor = _store.LoadInstructor(request.InstructorId);
            var vehicle = _store.LoadVehicle(request.VehicleId, DateTime.Today, _store.ExpiryWarningDays());
            if (instructor.EmploymentStatus != "active")
            {
                decision.Errors.Add("fleet.instructorInactive");
            }

            if (!instructor.CategoryIds.Contains(request.CategoryId))
            {
                decision.Errors.Add("fleet.instructorCategory");
            }

            if (!vehicle.CategoryIds.Contains(request.CategoryId))
            {
                decision.Errors.Add("fleet.vehicleCategory");
            }

            if (vehicle.Status == "under_maintenance" || vehicle.Status == "unavailable")
            {
                decision.Errors.Add("fleet.vehicleUnavailable");
            }

            if (instructor.Availability.Count > 0 && !instructor.Availability.Any(window => window.Weekday == request.Weekday && Covers(window, request.StartsAt, request.EndsAt)))
            {
                decision.Warnings.Add("fleet.outsideHours");
            }

            WarnExpiry(decision, vehicle.InsuranceExpiresOn, request.LessonDate, _store.ExpiryWarningDays(), "fleet.insuranceExpired", "fleet.insuranceDue");
            WarnExpiry(decision, vehicle.InspectionExpiresOn, request.LessonDate, _store.ExpiryWarningDays(), "fleet.inspectionExpired", "fleet.inspectionDue");
            decision.Accepted = decision.Errors.Count == 0;
            return decision;
        }

        private static bool Covers(AvailabilityWindow window, string startsAt, string endsAt)
        {
            var start = FleetRules.Minutes(startsAt);
            var end = FleetRules.Minutes(endsAt);
            var windowStart = FleetRules.Minutes(window.StartsAt);
            var windowEnd = FleetRules.Minutes(window.EndsAt);
            return start is int lessonStart && end is int lessonEnd && windowStart is int open && windowEnd is int close
                && lessonStart >= open && lessonEnd <= close;
        }

        private static void WarnExpiry(AssignmentDecision decision, string isoDate, string lessonDate, int warningDays, string expiredKey, string dueKey)
        {
            if (string.IsNullOrWhiteSpace(isoDate) || !DateTime.TryParseExact(lessonDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lesson))
            {
                return;
            }

            var expiry = DateTime.ParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (expiry < lesson)
            {
                decision.Warnings.Add(expiredKey);
            }
            else if (expiry <= lesson.AddDays(warningDays))
            {
                decision.Warnings.Add(dueKey);
            }
        }
    }
}
