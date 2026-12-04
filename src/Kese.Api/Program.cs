using System.Text.Json.Serialization;
using Kese.Api.ErrorHandling;
using Kese.Application;
using Kese.Infrastructure;
using Kese.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    // Enums travel as text in JSON: "TRY", not 0. Numbers are rejected,
    // otherwise "currency": 1 would quietly open a USD wallet.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));

builder.Services.AddOpenApi();

// Errors are returned in the standard ProblemDetails format (RFC 9457).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var connectionString = builder.Configuration.GetConnectionString("Kese")
    ?? throw new InvalidOperationException("Connection string 'Kese' is missing.");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Kese API v1"));

    // Development only: create or upgrade the local SQLite file at startup.
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<KeseDbContext>().Database.Migrate();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
