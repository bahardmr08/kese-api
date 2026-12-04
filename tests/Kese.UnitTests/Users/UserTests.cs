using Kese.Domain.Common;
using Kese.Domain.Users;

namespace Kese.UnitTests.Users;

public class UserTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
    private const string Hash = "some-hash";

    [Fact]
    public void Email_is_stored_trimmed_and_lower_case()
    {
        var user = new User("  Bahar@Example.COM ", Hash, Now);

        Assert.Equal("bahar@example.com", user.Email);
        Assert.NotEqual(Guid.Empty, user.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("@example.com")]
    [InlineData("bahar@")]
    [InlineData("a@b@c.com")]
    public void Invalid_email_is_rejected(string email)
    {
        Assert.Throws<DomainException>(() => new User(email, Hash, Now));
    }

    [Fact]
    public void Email_longer_than_the_limit_is_rejected()
    {
        var tooLong = new string('a', User.EmailMaxLength) + "@x.com";

        Assert.Throws<DomainException>(() => new User(tooLong, Hash, Now));
    }

    [Fact]
    public void User_without_a_password_hash_is_rejected()
    {
        Assert.Throws<DomainException>(() => new User("bahar@example.com", " ", Now));
    }
}
