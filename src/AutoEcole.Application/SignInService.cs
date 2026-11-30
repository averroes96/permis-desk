namespace AutoEcole.Application
{
    public interface IUserAccountStore
    {
        bool Any();

        bool UsernameExists(string username);

        StoredUser? FindByUsername(string username);

        void AddOwner(string username, string displayName, PasswordHash password);

        System.Collections.Generic.IReadOnlyCollection<string> PermissionsForRoleCode(string roleCode);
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

            return new UserSession(user.Id, user.Username, user.DisplayName, user.RoleCode, _users.PermissionsForRoleCode(user.RoleCode));
        }
    }
}
