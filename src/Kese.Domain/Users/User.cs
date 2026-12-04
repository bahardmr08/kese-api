using Kese.Domain.Common;

namespace Kese.Domain.Users;

public class User
{
    public const int EmailMaxLength = 256;

    public Guid Id { get; private set; }

    // Stored trimmed and lower-case, so "Bahar@Mail.com" and "bahar@mail.com"
    // are the same account and the unique index can compare them directly.
    public string Email { get; private set; } = string.Empty;

    // Never the password itself: a salted, slow hash (PBKDF2), produced in Infrastructure.
    public string PasswordHash { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    private User() { }

    public User(string email, string passwordHash, DateTime createdAtUtc)
    {
        email = NormalizeEmail(email);

        if (email.Length == 0)
            throw new DomainException("Email is required.");

        if (email.Length > EmailMaxLength)
            throw new DomainException($"Email must be at most {EmailMaxLength} characters.");

        var at = email.IndexOf('@');
        if (at <= 0 || at != email.LastIndexOf('@') || at == email.Length - 1)
            throw new DomainException("Email is not valid.");

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");

        Id = Guid.NewGuid();
        Email = email;
        PasswordHash = passwordHash;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>The form emails are stored and looked up in.</summary>
    public static string NormalizeEmail(string? email) =>
        (email ?? string.Empty).Trim().ToLowerInvariant();
}
