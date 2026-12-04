namespace Kese.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// True if the password matches the hash. When <paramref name="passwordHash"/> is null
    /// (no such user) it still does the same amount of work and returns false, so a wrong
    /// email cannot be told apart from a wrong password by measuring the response time.
    /// </summary>
    bool Verify(string? passwordHash, string password);
}
