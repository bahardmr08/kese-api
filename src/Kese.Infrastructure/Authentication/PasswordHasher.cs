using Kese.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace Kese.Infrastructure.Authentication;

/// <summary>
/// Uses ASP.NET Core Identity's hasher (PBKDF2 with HMAC-SHA512, a random salt per password,
/// 100,000 iterations) instead of writing our own crypto.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    // The Identity hasher takes a user object but its default implementation ignores it.
    private static readonly object NoUser = new();
    private readonly PasswordHasher<object> _hasher = new();

    // A real hash of a password nobody knows. Checked against when the user does not exist,
    // so that case costs the same time as a wrong password.
    private readonly Lazy<string> _dummyHash;

    public PasswordHasher() =>
        _dummyHash = new Lazy<string>(() => _hasher.HashPassword(NoUser, Guid.NewGuid().ToString()));

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Verify(string? passwordHash, string password)
    {
        if (passwordHash is null)
        {
            _hasher.VerifyHashedPassword(NoUser, _dummyHash.Value, password);
            return false;
        }

        // SuccessRehashNeeded also means the password is right (the hash just uses older settings).
        return _hasher.VerifyHashedPassword(NoUser, passwordHash, password)
            != PasswordVerificationResult.Failed;
    }
}
