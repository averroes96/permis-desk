using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class AccountTests
{
    [Fact]
    public void Password_verifier_accepts_the_right_password_and_rejects_the_wrong_one()
    {
        var hash = PasswordHasher.Hash("route-1842");

        Assert.True(PasswordHasher.Verify("route-1842", hash.Hash, hash.Salt, hash.Iterations));
        Assert.False(PasswordHasher.Verify("route-1843", hash.Hash, hash.Salt, hash.Iterations));
        Assert.False(PasswordHasher.Verify("", hash.Hash, hash.Salt, hash.Iterations));
    }

    [Fact]
    public void Idle_lock_uses_the_clock_it_is_given()
    {
        var clock = new MutableClock { Now = new DateTime(2026, 11, 30, 9, 0, 0) };
        var idle = new IdleLock(clock);
        idle.RecordActivity();

        clock.Now = clock.Now.AddMinutes(14);
        idle.Tick(15);
        Assert.False(idle.IsLocked);

        clock.Now = clock.Now.AddMinutes(1);
        idle.Tick(15);
        Assert.True(idle.IsLocked);

        idle.RecordActivity();
        Assert.True(idle.IsLocked);
    }

    [Fact]
    public void French_and_Arabic_catalogs_have_the_same_keys()
    {
        TextCatalog.EnsureFrenchAndArabicMatch();
        var french = TextCatalog.Load("fr");
        var arabic = TextCatalog.Load("ar");
        Assert.False(french.IsRightToLeft);
        Assert.True(arabic.IsRightToLeft);
        Assert.Equal(french.Keys.Count, arabic.Keys.Count);
    }

    [Fact]
    public void Every_template_caption_exists_in_French_and_Arabic()
    {
        var french = TextCatalog.Load("fr");
        var arabic = TextCatalog.Load("ar");
        foreach (var key in DocumentKinds.CaptionKeys)
        {
            Assert.False(string.IsNullOrWhiteSpace(french.Get(key)));
            Assert.False(string.IsNullOrWhiteSpace(arabic.Get(key)));
        }
    }
}
