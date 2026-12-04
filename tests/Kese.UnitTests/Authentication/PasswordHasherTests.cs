using Kese.Infrastructure.Authentication;

namespace Kese.UnitTests.Authentication;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void The_right_password_matches_and_a_wrong_one_does_not()
    {
        var hash = _hasher.Hash("correct horse");

        Assert.True(_hasher.Verify(hash, "correct horse"));
        Assert.False(_hasher.Verify(hash, "correct horse!"));
    }

    [Fact]
    public void The_hash_is_not_the_password_and_is_salted()
    {
        var first = _hasher.Hash("correct horse");
        var second = _hasher.Hash("correct horse");

        Assert.DoesNotContain("correct horse", first);
        Assert.NotEqual(first, second); // a new random salt every time
    }

    [Fact]
    public void A_missing_user_never_matches()
    {
        Assert.False(_hasher.Verify(null, "anything"));
    }
}
