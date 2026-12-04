using System.ComponentModel.DataAnnotations;
using Kese.Domain.Users;

namespace Kese.Application.Auth;

public sealed class RegisterRequest
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;

    [Required]
    [EmailAddress]
    [StringLength(User.EmailMaxLength)]
    public string? Email { get; init; }

    [Required]
    [StringLength(PasswordMaxLength, MinimumLength = PasswordMinLength)]
    public string? Password { get; init; }
}
