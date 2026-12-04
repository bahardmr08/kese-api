using Kese.Application.Auth;
using Kese.Application.Transfers;
using Kese.Application.Wallets;
using Microsoft.Extensions.DependencyInjection;

namespace Kese.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<WalletService>();
        services.AddScoped<TransferService>();
        services.AddScoped<AuthService>();
        return services;
    }
}
