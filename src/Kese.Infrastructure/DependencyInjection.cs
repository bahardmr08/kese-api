using System.Text;
using Kese.Application.Abstractions;
using Kese.Infrastructure.Authentication;
using Kese.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kese.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Kese")
            ?? throw new InvalidOperationException("Connection string 'Kese' is missing.");

        services.AddDbContext<KeseDbContext>(options => options.UseSqlite(connectionString));

        // One DbContext per request; the unit of work is that same instance.
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<KeseDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IWalletRepository, WalletRepository>();
        services.AddScoped<IWalletTransactionRepository, WalletTransactionRepository>();
        services.AddScoped<ITransferRepository, TransferRepository>();

        // Checked when the app starts (ValidateOnStart): a missing or weak signing key
        // stops the app with a clear message instead of failing at the first login.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
                "Jwt:Issuer and Jwt:Audience are required.")
            .Validate(o => Encoding.UTF8.GetByteCount(o.SigningKey) >= JwtOptions.MinSigningKeyBytes,
                $"Jwt:SigningKey is missing or shorter than {JwtOptions.MinSigningKeyBytes} bytes. " +
                "In development set it with dotnet user-secrets (see README).")
            .Validate(o => o.AccessTokenMinutes is > 0 and <= 1440,
                "Jwt:AccessTokenMinutes must be between 1 and 1440.")
            .ValidateOnStart();

        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
