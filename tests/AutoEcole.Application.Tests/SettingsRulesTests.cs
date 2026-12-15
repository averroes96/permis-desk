using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class SettingsRulesTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    [Fact]
    public void A_new_account_needs_a_username_a_name_a_known_role_and_a_matching_password()
    {
        var errors = UserRules.Validate(new NewUserDraft { Username = "a b", DisplayName = " ", RoleCode = "boss", Password = "short", ConfirmPassword = "other" }, true);

        Assert.Equal(new[] { "users.username", "users.displayName", "users.role", "validation.usernameTaken", "validation.passwordShort", "validation.passwordMismatch" }, errors);
        Assert.Empty(UserRules.Validate(new NewUserDraft { Username = "nadia", DisplayName = "Nadia", RoleCode = Roles.Receptionist, Password = "accueil-2026", ConfirmPassword = "accueil-2026" }, false));
    }

    [Fact]
    public void The_last_active_manager_stays_and_nobody_deactivates_themselves()
    {
        var users = new[]
        {
            new UserAccount { Id = Owner, RoleCode = Roles.Owner, IsActive = true },
            new UserAccount { Id = Other, RoleCode = Roles.Receptionist, IsActive = true }
        };

        Assert.Equal(new[] { "users.self" }, UserRules.CanChange(users, Owner, false, Roles.Owner, Owner));
        Assert.Equal(new[] { "users.lastOwner" }, UserRules.CanChange(users, Owner, true, Roles.Accountant, Owner));
        Assert.Equal(new[] { "users.lastOwner" }, UserRules.CanChange(users, Owner, false, Roles.Owner, Other));
        Assert.Empty(UserRules.CanChange(users, Other, false, Roles.Receptionist, Owner));
        Assert.Equal(new[] { "users.missing" }, UserRules.CanChange(users, Guid.NewGuid(), true, Roles.Owner, Owner));

        users[1].RoleCode = Roles.Owner;
        Assert.Empty(UserRules.CanChange(users, Owner, true, Roles.Accountant, Owner));
    }

    [Fact]
    public void The_school_needs_its_details_a_short_prefix_and_a_lock_delay()
    {
        var profile = new SchoolProfile { Name = "El Amel", AddressLine = "Rue 1", Commune = "Chlef", Wilaya = "Chlef", Phone = "027", ReceiptPrefix = "REC", IdleLockMinutes = 15 };
        Assert.Empty(SchoolProfileRules.Validate(profile));

        profile.ReceiptPrefix = "REC-2026";
        profile.IdleLockMinutes = 0;
        Assert.Equal(new[] { "settings.school.receiptPrefixInvalid", "settings.school.idleLockInvalid" }, SchoolProfileRules.Validate(profile));
        Assert.Equal("REC-418", SchoolProfileRules.ReceiptNumber(" REC ", 418));
    }
}
