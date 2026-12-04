using Kese.Application.Auth;
using Kese.Domain.Users;

namespace Kese.Application.Abstractions;

public interface ITokenService
{
    AccessTokenResponse CreateAccessToken(User user);
}
