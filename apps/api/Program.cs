using Clinica.Api.Data;
using Clinica.Api.Modules;
using Clinica.Api.Modules.Notificaciones.Extensions;
using Clinica.Api.Modules.Notificaciones.Hubs;
using Clinica.Api.Shared.Configuration;
using Clinica.Api.Shared.Extensions;
using Microsoft.AspNetCore.HttpLogging;
using QuestPDF.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAppDatabase(builder.Configuration);
builder.Services.AddAppIdentity();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAppCors(builder.Configuration);
builder.Services.AddAppRateLimiting();

builder.Services.AddOpenApi();
builder.Services.Configure<ClinicaOptions>(builder.Configuration.GetSection(ClinicaOptions.SectionName));
builder.Services.AddShared();
builder.Services.AddModules();

builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod |
                            HttpLoggingFields.RequestPath |
                            HttpLoggingFields.RequestQuery |
                            HttpLoggingFields.ResponseStatusCode;

    options.CombineLogs = true;
});

QuestPDF.Settings.License = LicenseType.Community;

var app = builder.Build();

app.UseAppForwardedHeaders();
app.UseHttpLogging();
app.UseAppCors();
app.UseShared();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.MapScalarApiReference(options =>
    {
        options.WithTitle("Clínica API")
            .WithPreferredScheme("Bearer")
            .WithHttpBearerAuthentication(bearer => { bearer.Token = string.Empty; });
    });
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<NotificacionHub>(AuthenticationExtensions.NotificacionesHubPath).RequireAuthorization();

app.MapGet("/", () =>
    Results.Ok(new
    {
        application = "Clinica API",
        status = "running"
    }));

app.MapModules();

await app.ApplyMigrationsAsync();
await app.RunSeedsAsync();
await app.ValidateRequiredDataAsync();

app.Run();
