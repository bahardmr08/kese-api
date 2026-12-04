using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Kese.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id, from the token's "sub" claim.</summary>
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var subject = user.FindFirstValue(JwtRegisteredClaimNames.Sub);

        // Our tokens always carry a GUID here; anything else means the request
        // reached an endpoint without going through authentication.
        return Guid.TryParse(subject, out var userId)
            ? userId
            : throw new InvalidOperationException("The access token has no valid 'sub' claim.");
    }
}
