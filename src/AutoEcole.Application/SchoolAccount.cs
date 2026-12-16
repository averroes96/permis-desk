using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutoEcole.Application
{
    public sealed class UserSession
    {
        public UserSession(Guid userId, string username, string displayName, string roleCode, IReadOnlyCollection<string> permissions, bool mustChangePassword = false, Guid? instructorId = null)
        {
            UserId = userId;
            Username = username;
            DisplayName = displayName;
            RoleCode = roleCode;
            Permissions = permissions;
            MustChangePassword = mustChangePassword;
            InstructorId = instructorId;
        }

        public Guid UserId { get; }

        public string Username { get; }

        public string DisplayName { get; }

        public string RoleCode { get; }

        public IReadOnlyCollection<string> Permissions { get; }

        /// <summary>The manager created or reset this account: the person chooses their own password before anything else.</summary>
        public bool MustChangePassword { get; private set; }

        /// <summary>The instructor record a Moniteur account is linked to; its planning then shows only that instructor.</summary>
        public Guid? InstructorId { get; }

        public bool Has(string permission)
        {
            return Permissions.Contains(permission);
        }

        public bool HasAny(params string[] permissions)
        {
            return permissions.Any(Has);
        }

        public void PasswordChosen()
        {
            MustChangePassword = false;
        }
    }

    public sealed class StoredUser
    {
        public Guid Id { get; set; }

        public string Username { get; set; } = "";

        public string DisplayName { get; set; } = "";

        public string PasswordHash { get; set; } = "";

        public string PasswordSalt { get; set; } = "";

        public int PasswordIterations { get; set; }

        public string RoleCode { get; set; } = "";

        public bool IsActive { get; set; }

        public bool MustChangePassword { get; set; }

        public Guid? InstructorId { get; set; }
    }

    public sealed class FirstRunRequest
    {
        public string Language { get; set; } = "";

        public string SchoolName { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Wilaya { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Phone { get; set; } = "";

        public string Email { get; set; } = "";

        public string LogoRelativePath { get; set; } = "";

        public string Username { get; set; } = "";

        public string DisplayName { get; set; } = "";

        public string Password { get; set; } = "";

        public string ConfirmPassword { get; set; } = "";

        public string BackupFolder { get; set; } = "";
    }

    public static class FirstRunValidator
    {
        public static IReadOnlyList<string> Validate(FirstRunRequest request, bool usernameTaken)
        {
            var errors = new List<string>();
            Require(errors, request.SchoolName);
            Require(errors, request.AddressLine);
            Require(errors, request.Wilaya);
            Require(errors, request.Commune);
            Require(errors, request.Phone);
            Require(errors, request.Username);
            Require(errors, request.DisplayName);
            Require(errors, request.BackupFolder);
            if (request.Language != "fr" && request.Language != "ar")
            {
                errors.Add("validation.required");
            }

            if (!string.IsNullOrEmpty(request.Username) && (request.Username.Length < 3 || request.Username.Any(char.IsWhiteSpace)))
            {
                errors.Add("validation.required");
            }

            if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
            {
                errors.Add("validation.passwordShort");
            }

            if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
            {
                errors.Add("validation.passwordMismatch");
            }

            if (usernameTaken)
            {
                errors.Add("validation.usernameTaken");
            }

            if (!string.IsNullOrWhiteSpace(request.BackupFolder) && !CanUseFolder(request.BackupFolder))
            {
                errors.Add("validation.backupFolder");
            }

            return errors.Distinct().ToList();
        }

        private static void Require(List<string> errors, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add("validation.required");
            }
        }

        private static bool CanUseFolder(string folder)
        {
            try
            {
                if (!Path.IsPathRooted(folder))
                {
                    return false;
                }

                Directory.CreateDirectory(folder);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
            {
                return false;
            }
        }
    }
}
