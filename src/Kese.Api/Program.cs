using System.Text.Json.Serialization;
using Kese.Api.Authentication;
using Kese.Api.ErrorHandling;
using Kese.Api.OpenApi;
using Kese.Application;
using Kese.Infrastructure;
using Kese.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    // Without this, invalid JSON also reports a confusing "The request field is required."
    // An empty body is still rejected by [ApiController], and every DTO field marks
    // its own [Required] explicitly.
    .AddControllers(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
    // Enums travel as text in JSON: "TRY", not 0. Numbers are rejected,
    // otherwise "currency": 1 would quietly open a USD wallet.
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));

        // Invalid JSON gets a generic message instead of the parser's own text,
        // which contains internal type names (Kese.Domain.Wallets.Currency, ...).
        o.AllowInputFormatterExceptionMessages = false;
    });

builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    o.AddOperationTransformer<AllowAnonymousOperationTransformer>();
});

// Errors are returned in the standard ProblemDetails format (RFC 9457).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtAuthentication();

var app = builder.Build();

app.UseExceptionHandler();

// Empty error responses (401 from a missing token, for example) also get a ProblemDetails body.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // The fallback policy covers every endpoint; the API description stays open in development.
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Kese API v1"));

    // Development only: create or upgrade the local SQLite file at startup.
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<KeseDbContext>().Database.Migrate();
}

app.UseHttpsRedirection();

// Who is calling (reads the Bearer token), then may they call this endpoint.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
