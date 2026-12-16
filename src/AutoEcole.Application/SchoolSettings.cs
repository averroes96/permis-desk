using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>The school's own details, as set in Paramètres › L'école.</summary>
    public sealed class SchoolProfile
    {
        public string Name { get; set; } = "";

        /// <summary>The ministry approval number, printed on receipts when set.</summary>
        public string ApprovalNumber { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Wilaya { get; set; } = "";

        public string Phone { get; set; } = "";

        public string Email { get; set; } = "";

        public string LogoRelativePath { get; set; } = "";

        /// <summary>Letters before receipt numbers: REC gives REC-418.</summary>
        public string ReceiptPrefix { get; set; } = "";

        /// <summary>The number the next receipt will take.</summary>
        public long NextReceiptNumber { get; set; }

        public int IdleLockMinutes { get; set; } = 15;
    }

    public interface ISchoolProfileStore
    {
        SchoolProfile LoadProfile();

        /// <summary>Saves the profile and writes a <c>school.update</c> audit event.</summary>
        void SaveProfile(SchoolProfile profile, Guid userId, string savedAt);
    }

    public static class SchoolProfileRules
    {
        public static readonly int[] IdleChoices = { 5, 10, 15, 30, 60 };

        public static IReadOnlyList<string> Validate(SchoolProfile profile)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.AddressLine) || string.IsNullOrWhiteSpace(profile.Commune)
                || string.IsNullOrWhiteSpace(profile.Wilaya) || string.IsNullOrWhiteSpace(profile.Phone))
            {
                errors.Add("settings.school.required");
            }

            var prefix = (profile.ReceiptPrefix ?? "").Trim();
            if (prefix.Length == 0 || prefix.Length > 10 || !prefix.All(letter => char.IsLetterOrDigit(letter)))
            {
                errors.Add("settings.school.receiptPrefixInvalid");
            }

            if (profile.IdleLockMinutes < 1 || profile.IdleLockMinutes > 240)
            {
                errors.Add("settings.school.idleLockInvalid");
            }

            return errors;
        }

        /// <summary>REC-418: the format receipts are numbered with.</summary>
        public static string ReceiptNumber(string prefix, long number)
        {
            return (prefix ?? "").Trim() + "-" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public sealed class SchoolSettingsEditor
    {
        private readonly ISchoolProfileStore _store;

        public SchoolSettingsEditor(ISchoolProfileStore store)
        {
            _store = store;
        }

        public SchoolProfile Load()
        {
            return _store.LoadProfile();
        }

        public IReadOnlyList<string> Save(SchoolProfile profile, Guid userId, string savedAt)
        {
            var errors = SchoolProfileRules.Validate(profile);
            if (errors.Count == 0)
            {
                _store.SaveProfile(profile, userId, savedAt);
            }

            return errors;
        }
    }

    /// <summary>The four roles of the school (see the roles table).</summary>
    public static class Roles
    {
        public const string Owner = "owner";
        public const string Receptionist = "receptionist";
        public const string Instructor = "instructor";
        public const string Accountant = "accountant";

        public static readonly string[] All = { Owner, Receptionist, Instructor, Accountant };

        public static bool Known(string code)
        {
            return All.Contains(code);
        }
    }

    public sealed class UserAccount
    {
        public Guid Id { get; set; }

        public string Username { get; set; } = "";

        public string DisplayName { get; set; } = "";

        public string RoleCode { get; set; } = "";

        public bool IsActive { get; set; }

        public bool MustChangePassword { get; set; }

        public Guid? InstructorId { get; set; }
    }

    public sealed class NewUserDraft
    {
        public string Username { get; set; } = "";

        public string DisplayName { get; set; } = "";

        public string RoleCode { get; set; } = Roles.Receptionist;

        public string Password { get; set; } = "";

        public string ConfirmPassword { get; set; } = "";
    }

    /// <summary>Accounts as the manager sees them. Every change writes a <c>user.*</c> audit event.</summary>
    public interface IUserAdminStore
    {
        IReadOnlyList<UserAccount> Users();

        bool UsernameExists(string username);

        Guid AddUser(string username, string displayName, string roleCode, PasswordHash password, Guid byUserId, string savedAt);

        void SetPassword(Guid userId, PasswordHash password, Guid byUserId, string savedAt);

        void SetActive(Guid userId, bool active, Guid byUserId, string savedAt);

        void SetRole(Guid userId, string roleCode, Guid byUserId, string savedAt);

        /// <summary>Links a Moniteur account to its instructor record (null unlinks). Writes a user.instructor audit event.</summary>
        void SetInstructor(Guid userId, Guid? instructorId, Guid byUserId, string savedAt);
    }

    public static class UserRules
    {
        public const int MinimumPassword = 8;

        public static IReadOnlyList<string> PasswordErrors(string password, string confirm)
        {
            var errors = new List<string>();
            if (string.IsNullOrEmpty(password) || password.Length < MinimumPassword)
            {
                errors.Add("validation.passwordShort");
            }

            if (!string.Equals(password ?? "", confirm ?? "", StringComparison.Ordinal))
            {
                errors.Add("validation.passwordMismatch");
            }

            return errors;
        }

        public static IReadOnlyList<string> Validate(NewUserDraft draft, bool usernameTaken)
        {
            var errors = new List<string>();
            var username = (draft.Username ?? "").Trim();
            if (username.Length < 3 || username.Any(char.IsWhiteSpace))
            {
                errors.Add("users.username");
            }

            if (string.IsNullOrWhiteSpace(draft.DisplayName))
            {
                errors.Add("users.displayName");
            }

            if (!Roles.Known(draft.RoleCode))
            {
                errors.Add("users.role");
            }

            if (usernameTaken)
            {
                errors.Add("validation.usernameTaken");
            }

            errors.AddRange(PasswordErrors(draft.Password, draft.ConfirmPassword));
            return errors;
        }

        /// <summary>
        /// The school must keep one active manager: the last one cannot be deactivated or given another role,
        /// and nobody deactivates their own account.
        /// </summary>
        public static IReadOnlyList<string> CanChange(IReadOnlyList<UserAccount> users, Guid userId, bool active, string roleCode, Guid byUserId)
        {
            var user = users.FirstOrDefault(item => item.Id == userId);
            if (user == null)
            {
                return new[] { "users.missing" };
            }

            if (!active && userId == byUserId)
            {
                return new[] { "users.self" };
            }

            var staysManager = active && roleCode == Roles.Owner;
            var otherManagers = users.Count(item => item.Id != userId && item.IsActive && item.RoleCode == Roles.Owner);
            if (user.IsActive && user.RoleCode == Roles.Owner && !staysManager && otherManagers == 0)
            {
                return new[] { "users.lastOwner" };
            }

            return Array.Empty<string>();
        }
    }

    public sealed class UserAdminEditor
    {
        private readonly IUserAdminStore _store;

        public UserAdminEditor(IUserAdminStore store)
        {
            _store = store;
        }

        public IReadOnlyList<UserAccount> Users()
        {
            return _store.Users();
        }

        public IReadOnlyList<string> Add(NewUserDraft draft, Guid byUserId, string savedAt, out Guid userId)
        {
            userId = Guid.Empty;
            var errors = UserRules.Validate(draft, _store.UsernameExists((draft.Username ?? "").Trim()));
            if (errors.Count > 0)
            {
                return errors;
            }

            userId = _store.AddUser((draft.Username ?? "").Trim(), (draft.DisplayName ?? "").Trim(), draft.RoleCode, PasswordHasher.Hash(draft.Password ?? ""), byUserId, savedAt);
            return errors;
        }

        public IReadOnlyList<string> ResetPassword(Guid userId, string password, string confirm, Guid byUserId, string savedAt)
        {
            var errors = UserRules.PasswordErrors(password, confirm);
            if (errors.Count == 0)
            {
                _store.SetPassword(userId, PasswordHasher.Hash(password), byUserId, savedAt);
            }

            return errors;
        }

        public IReadOnlyList<string> SetActive(Guid userId, bool active, Guid byUserId, string savedAt)
        {
            var users = _store.Users();
            var user = users.FirstOrDefault(item => item.Id == userId);
            var errors = UserRules.CanChange(users, userId, active, user?.RoleCode ?? "", byUserId);
            if (errors.Count == 0 && user != null && user.IsActive != active)
            {
                _store.SetActive(userId, active, byUserId, savedAt);
            }

            return errors;
        }

        public void SetInstructor(Guid userId, Guid? instructorId, Guid byUserId, string savedAt)
        {
            var user = _store.Users().FirstOrDefault(item => item.Id == userId);
            if (user != null && user.InstructorId != instructorId)
            {
                _store.SetInstructor(userId, instructorId, byUserId, savedAt);
            }
        }

        public IReadOnlyList<string> SetRole(Guid userId, string roleCode, Guid byUserId, string savedAt)
        {
            if (!Roles.Known(roleCode))
            {
                return new[] { "users.role" };
            }

            var users = _store.Users();
            var user = users.FirstOrDefault(item => item.Id == userId);
            var errors = UserRules.CanChange(users, userId, user?.IsActive ?? false, roleCode, byUserId);
            if (errors.Count == 0 && user != null && user.RoleCode != roleCode)
            {
                _store.SetRole(userId, roleCode, byUserId, savedAt);
            }

            return errors;
        }
    }
}
