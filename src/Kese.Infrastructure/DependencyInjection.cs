using Kese.Application.Abstractions;
using Kese.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kese.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<KeseDbContext>(options => options.UseSqlite(connectionString));

        // One DbContext per request; the unit of work is that same instance.
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<KeseDbContext>());
        services.AddScoped<IWalletRepository, WalletRepository>();
        services.AddScoped<IWalletTransactionRepository, WalletTransactionRepository>();
        services.AddScoped<ITransferRepository, TransferRepository>();

        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
