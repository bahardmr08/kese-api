using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Kese.Infrastructure.Authentication;

/// <summary>The "Jwt" section of the configuration.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    // HMAC-SHA256 needs a key of at least 256 bits.
    public const int MinSigningKeyBytes = 32;

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;

    // Never written in appsettings.json or committed. Development: dotnet user-secrets.
    // Anywhere else: the environment variable Jwt__SigningKey.
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 60;

    // The same key signs tokens (JwtTokenService) and checks them (the API).
    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
