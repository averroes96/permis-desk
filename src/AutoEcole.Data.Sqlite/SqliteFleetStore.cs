using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteFleetStore : IFleetStore
    {
        private readonly string _databaseFile;

        public SqliteFleetStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public int ExpiryWarningDays()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var raw = connection.QuerySingleOrDefault<string>("SELECT value FROM school_settings WHERE key = 'vehicles.expiry_warning_days';");
                return int.TryParse(raw, out var days) && days > 0 ? days : 30;
            }
        }

        public IReadOnlyList<InstructorRecord> Instructors()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var rows = connection.Query<InstructorRecord>(@"
SELECT id AS Id, family_name AS FamilyName, given_name AS GivenName, phone AS Phone, address_line AS AddressLine,
       qualifications AS Qualifications, employment_status AS EmploymentStatus, COALESCE(notes, '') AS Notes
FROM instructors
ORDER BY family_name, given_name;").ToList();
                foreach (var row in rows)
                {
                    FillInstructor(connection, row);
                }

                return rows;
            }
        }

        public InstructorRecord LoadInstructor(string id)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var row = connection.QuerySingle<InstructorRecord>(@"
SELECT id AS Id, family_name AS FamilyName, given_name AS GivenName, phone AS Phone, address_line AS AddressLine,
       qualifications AS Qualifications, employment_status AS EmploymentStatus, COALESCE(notes, '') AS Notes
FROM instructors WHERE id = $id;", new { id });
                FillInstructor(connection, row);
                return row;
            }
        }

        public string SaveInstructor(string id, InstructorDraft draft)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var savedId = (string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id) ?? "";
                if (string.IsNullOrEmpty(id))
                {
                    connection.Execute(@"
INSERT INTO instructors (id, family_name, given_name, phone, address_line, qualifications, employment_status, notes)
VALUES ($id, $family, $given, $phone, $address, $qualifications, $status, $notes);", Person(savedId, draft), transaction);
                }
                else
                {
                    connection.Execute(@"
UPDATE instructors
SET family_name = $family, given_name = $given, phone = $phone, address_line = $address,
    qualifications = $qualifications, employment_status = $status, notes = $notes
WHERE id = $id;", Person(savedId, draft), transaction);
                }

                connection.Execute("DELETE FROM instructor_categories WHERE instructor_id = $id;", new { id = savedId }, transaction);
                connection.Execute("DELETE FROM instructor_availability WHERE instructor_id = $id;", new { id = savedId }, transaction);
                foreach (var categoryId in draft.CategoryIds.Distinct())
                {
                    connection.Execute("INSERT INTO instructor_categories (instructor_id, category_id) VALUES ($id, $categoryId);", new { id = savedId, categoryId }, transaction);
                }

                foreach (var window in draft.Availability)
                {
                    connection.Execute(@"
INSERT INTO instructor_availability (id, instructor_id, weekday, starts_at, ends_at)
VALUES ($id, $instructorId, $weekday, $starts, $ends);", new
                    {
                        id = Guid.NewGuid().ToString(),
                        instructorId = savedId,
                        weekday = window.Weekday,
                        starts = window.StartsAt.Trim(),
                        ends = window.EndsAt.Trim()
                    }, transaction);
                }

                transaction.Commit();
                return savedId;
            }
        }

        public IReadOnlyList<VehicleRecord> Vehicles(DateTime today, int warningDays)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var rows = connection.Query<VehicleRow>(@"
SELECT id AS Id, registration_number AS RegistrationNumber, brand AS Brand, model AS Model, vehicle_type AS VehicleType,
       transmission AS Transmission, COALESCE(insurance_expires_on, '') AS InsuranceExpiresOn,
       COALESCE(inspection_expires_on, '') AS InspectionExpiresOn, status AS Status, COALESCE(notes, '') AS Notes
FROM vehicles
ORDER BY registration_number;").ToList();
                return rows.Select(row => Finish(connection, row, today, warningDays)).ToList();
            }
        }

        public VehicleRecord LoadVehicle(string id, DateTime today, int warningDays)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var row = connection.QuerySingle<VehicleRow>(@"
SELECT id AS Id, registration_number AS RegistrationNumber, brand AS Brand, model AS Model, vehicle_type AS VehicleType,
       transmission AS Transmission, COALESCE(insurance_expires_on, '') AS InsuranceExpiresOn,
       COALESCE(inspection_expires_on, '') AS InspectionExpiresOn, status AS Status, COALESCE(notes, '') AS Notes
FROM vehicles WHERE id = $id;", new { id });
                return Finish(connection, row, today, warningDays);
            }
        }

        public string SaveVehicle(string id, VehicleDraft draft)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var taken = connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM vehicles
WHERE registration_number = $registration COLLATE NOCASE AND id <> $id;", new
                {
                    registration = draft.RegistrationNumber.Trim(),
                    id = id ?? ""
                }, transaction);
                if (taken > 0)
                {
                    throw new InvalidOperationException("fleet.registrationTaken");
                }

                var savedId = (string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id) ?? "";
                var fields = new
                {
                    id = savedId,
                    registration = draft.RegistrationNumber.Trim(),
                    brand = draft.Brand.Trim(),
                    model = draft.Model.Trim(),
                    type = draft.VehicleType.Trim(),
                    transmission = draft.Transmission,
                    insurance = BlankToNull(FleetRules.ToIsoDate(draft.InsuranceExpiresOn)),
                    inspection = BlankToNull(FleetRules.ToIsoDate(draft.InspectionExpiresOn)),
                    status = draft.Status,
                    notes = BlankToNull(draft.Notes)
                };
                if (string.IsNullOrEmpty(id))
                {
                    connection.Execute(@"
INSERT INTO vehicles (
    id, registration_number, brand, model, vehicle_type, transmission, insurance_expires_on, inspection_expires_on, status, notes
) VALUES (
    $id, $registration, $brand, $model, $type, $transmission, $insurance, $inspection, $status, $notes
);", fields, transaction);
                }
                else
                {
                    connection.Execute(@"
UPDATE vehicles
SET registration_number = $registration, brand = $brand, model = $model, vehicle_type = $type, transmission = $transmission,
    insurance_expires_on = $insurance, inspection_expires_on = $inspection, status = $status, notes = $notes
WHERE id = $id;", fields, transaction);
                }

                connection.Execute("DELETE FROM vehicle_categories WHERE vehicle_id = $id;", new { id = savedId }, transaction);
                foreach (var categoryId in draft.CategoryIds.Distinct())
                {
                    connection.Execute("INSERT INTO vehicle_categories (vehicle_id, category_id) VALUES ($id, $categoryId);", new { id = savedId, categoryId }, transaction);
                }

                transaction.Commit();
                return savedId;
            }
        }

        private static void FillInstructor(System.Data.IDbConnection connection, InstructorRecord row)
        {
            row.CategoryIds = connection.Query<string>("SELECT category_id FROM instructor_categories WHERE instructor_id = $id ORDER BY category_id;", new { id = row.Id }).ToList();
            row.Availability = connection.Query<AvailabilityWindow>(@"
SELECT weekday AS Weekday, starts_at AS StartsAt, ends_at AS EndsAt
FROM instructor_availability WHERE instructor_id = $id ORDER BY weekday, starts_at;", new { id = row.Id }).ToList();
        }

        private static VehicleRecord Finish(System.Data.IDbConnection connection, VehicleRow row, DateTime today, int warningDays)
        {
            var record = new VehicleRecord
            {
                Id = row.Id,
                RegistrationNumber = row.RegistrationNumber,
                Brand = row.Brand,
                Model = row.Model,
                VehicleType = row.VehicleType,
                Transmission = row.Transmission,
                InsuranceExpiresOn = row.InsuranceExpiresOn,
                InspectionExpiresOn = row.InspectionExpiresOn,
                Status = row.Status,
                Notes = row.Notes,
                CategoryIds = connection.Query<string>("SELECT category_id FROM vehicle_categories WHERE vehicle_id = $id ORDER BY category_id;", new { id = row.Id }).ToList()
            };
            record.InsuranceWarning = Due(record.InsuranceExpiresOn, today, warningDays);
            record.InspectionWarning = Due(record.InspectionExpiresOn, today, warningDays);
            return record;
        }

        private static bool Due(string iso, DateTime today, int warningDays)
        {
            if (string.IsNullOrWhiteSpace(iso) || !DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return false;
            }

            return date <= today.Date.AddDays(warningDays);
        }

        private static object Person(string id, InstructorDraft draft)
        {
            return new
            {
                id,
                family = draft.FamilyName.Trim(),
                given = draft.GivenName.Trim(),
                phone = draft.Phone.Trim(),
                address = draft.AddressLine.Trim(),
                qualifications = draft.Qualifications == null ? "" : draft.Qualifications.Trim(),
                status = draft.EmploymentStatus,
                notes = string.IsNullOrWhiteSpace(draft.Notes) ? null : draft.Notes.Trim()
            };
        }

        private static string? BlankToNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private sealed class VehicleRow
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
        }
    }
}
