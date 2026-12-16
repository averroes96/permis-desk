namespace AutoEcole.Application
{
    public interface IUserAccountStore
    {
        bool Any();

        bool UsernameExists(string username);

        StoredUser? FindByUsername(string username);

        void AddOwner(string username, string displayName, PasswordHash password);

        System.Collections.Generic.IReadOnlyCollection<string> PermissionsForRoleCode(string roleCode);

        /// <summary>The person sets their own password: clears must_change_password and writes a user.password audit event.</summary>
        void SetOwnPassword(System.Guid userId, PasswordHash password, string savedAt);
    }

    public interface ISchoolSettingsStore
    {
        string? Get(string key);

        void Set(string key, string value);

        void SaveFirstRun(FirstRunRequest request, PasswordHash password);
    }

    public sealed class SignInService
    {
        private readonly IUserAccountStore _users;

        public SignInService(IUserAccountStore users)
        {
            _users = users;
        }

        public UserSession? SignIn(string username, string password)
        {
            var user = _users.FindByUsername(username == null ? "" : username.Trim());
            if (user == null || !user.IsActive)
            {
                return null;
            }

            if (!PasswordHasher.Verify(password, user.PasswordHash, user.PasswordSalt, user.PasswordIterations))
            {
                return null;
            }

            return new UserSession(user.Id, user.Username, user.DisplayName, user.RoleCode, _users.PermissionsForRoleCode(user.RoleCode), user.MustChangePassword, user.InstructorId);
        }

        /// <summary>The first-sign-in password: at least 8 characters, typed twice, and not the one the manager gave.</summary>
        public System.Collections.Generic.IReadOnlyList<string> ChooseOwnPassword(UserSession session, string current, string password, string confirm, string savedAt)
        {
            var errors = new System.Collections.Generic.List<string>(UserRules.PasswordErrors(password, confirm));
            if (errors.Count == 0 && string.Equals(current ?? "", password, System.StringComparison.Ordinal))
            {
                errors.Add("password.same");
            }

            if (errors.Count == 0)
            {
                _users.SetOwnPassword(session.UserId, PasswordHasher.Hash(password), savedAt);
                session.PasswordChosen();
            }

            return errors;
        }
    }
}
