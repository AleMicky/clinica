using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Excel;
using Clinica.Api.Shared.Json;
using Clinica.Api.Shared.Middleware;
using Clinica.Api.Shared.Persistence;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;

namespace Clinica.Api.Shared.Extensions;

public static class SharedExtensions
{
    public static IServiceCollection AddShared(
        this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
            options.SerializerOptions.Converters.Add(new DateOnlyJsonConverter());
            options.SerializerOptions.Converters.Add(new DateOnlyNullableJsonConverter());
            options.SerializerOptions.PropertyNameCaseInsensitive = true;
            options.SerializerOptions.ReadCommentHandling = JsonCommentHandling.Skip;
            options.SerializerOptions.AllowTrailingCommas = true;
        });

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddHttpContextAccessor();
        services.AddSingleton<ICurrentUserService, CurrentUserService>();
        services.AddSingleton<AuditSaveChangesInterceptor>();
        services.AddScoped<IExcelReader, ExcelReader>();
        services.AddScoped<IExcelReportGenerator, ExcelReportGenerator>();
        services.AddValidatorsFromAssembly(
            typeof(SharedExtensions).Assembly,
            includeInternalTypes: true);

        return services;
    }

    public static WebApplication UseShared(
        this WebApplication app)
    {
        app.UseExceptionHandler();

        return app;
    }
}