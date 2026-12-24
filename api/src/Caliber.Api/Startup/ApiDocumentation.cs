using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Caliber.Api.Startup;

/// <summary>The description of the api at /swagger. It is generated from the code and its comments.</summary>
internal static class ApiDocumentation
{
    private const string Scheme = "Bearer";

    /// <summary>Configures the generator.</summary>
    public static void Configure(SwaggerGenOptions options)
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Caliber API",
            Version = "v1",
            Description = "Sign in with POST /api/auth/login, copy accessToken from the answer, press Authorize and paste it. "
                + "It works for ten minutes.",
        });
        options.SupportNonNullableReferenceTypes();

        // The comments of the controllers and of the domain, which hold the enums.
        foreach (string file in Directory.EnumerateFiles(AppContext.BaseDirectory, "Caliber.*.xml"))
        {
            options.IncludeXmlComments(file, includeControllerXmlComments: true);
        }

        options.AddSecurityDefinition(Scheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "The accessToken, without the word Bearer.",
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(Scheme, document)] = [],
        });
    }
}
