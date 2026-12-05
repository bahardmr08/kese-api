using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Kese.ApiTests;

/// <summary>
/// Starts the real API in memory: the same Program.cs, middleware, authentication and DI
/// as production. Requests go through an in-memory HttpClient (no port, no network).
/// Each test class gets its own factory and so its own database; classes can run in parallel.
/// </summary>
public sealed class KeseApiFactory : WebApplicationFactory<Program>
{
    // Only for tests. A real key never lives in code (see README: user-secrets / environment variable).
    private const string TestSigningKey = "kese-api-tests-signing-key-at-least-32-bytes-long";

    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"kese-apitests-{Guid.NewGuid():N}.db");

    public string DatabasePath => _databasePath;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: Program.cs creates the database with the real migrations at startup.
        builder.UseEnvironment("Development");

        // A throwaway SQLite file, never the developer's kese.db.
        // Pooling=False: no pooled connection keeps the file open after a request.
        builder.UseSetting("ConnectionStrings:Kese", $"Data Source={_databasePath};Pooling=False");

        // CI has no user-secrets, so the tests bring their own key.
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            File.Delete(_databasePath); // no error if it is already gone
    }
}
