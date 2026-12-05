using Kese.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Kese.Api.Authentication;

public static class AuthenticationSetup
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured from the same JwtOptions that sign the tokens (Infrastructure),
        // so issuer, audience and key cannot drift apart.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep claim names as they are in the token ("sub"), instead of
                // renaming them to long XML-style claim types.
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.CreateSigningKey(),

                    // This is what rejects an unsigned token ("alg": "none"). It is the default,
                    // written out so nobody removes it: ValidAlgorithms below does NOT block "none",
                    // it only checks tokens that carry a signature (measured: with this set to
                    // false, an unsigned token was accepted).
                    RequireSignedTokens = true,

                    // Only the algorithm we sign with. A token signed with another one
                    // (HS384, RS256, ...) is rejected even when its signature is valid.
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
                    // Issuer, audience, lifetime and signature are validated by default.
                };
            });

        // Secure by default: every endpoint needs a valid token unless it is marked
        // [AllowAnonymous] (register, login). A new endpoint cannot be left open by mistake.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}
