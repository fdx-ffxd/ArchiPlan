using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using IPNetwork = Microsoft.AspNetCore.HttpOverrides.IPNetwork;

namespace ArchBudget.WebApi.Security;

internal static class SecurityHardeningExtensions
{
    public const string CorsPolicyName = "ConfiguredOrigins";
    public const string AuthLoginRateLimitPolicy = "AuthLoginPolicy";
    public const string AuthSessionRateLimitPolicy = "AuthSessionPolicy";
    public const long MaxGlobalRequestBodyBytes = 10L * 1024L * 1024L;
    public const long MaxImportPayloadBytes = 5L * 1024L * 1024L;
    public const long MaxLogoPayloadBytes = 2L * 1024L * 1024L;

    public static IServiceCollection AddSaasSecurityHardening(
        this IServiceCollection services)
    {
        services.AddProblemDetails();

        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IConfiguration>((options, configuration) =>
            {
                options.ForwardLimit = 1;
                options.KnownProxies.Clear();
                options.KnownNetworks.Clear();

                var knownProxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
                foreach (var proxy in knownProxies)
                {
                    if (IPAddress.TryParse(proxy, out var ip))
                    {
                        options.KnownProxies.Add(ip);
                    }
                }

                var knownNetworks = configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
                foreach (var network in knownNetworks)
                {
                    var parts = network.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (parts.Length == 2
                        && IPAddress.TryParse(parts[0], out var prefix)
                        && int.TryParse(parts[1], out var prefixLength))
                    {
                        options.KnownNetworks.Add(new IPNetwork(prefix, prefixLength));
                    }
                }

                options.ForwardedHeaders = options.KnownProxies.Count > 0 || options.KnownNetworks.Count > 0
                    ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
                    : ForwardedHeaders.None;
            });

        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IConfiguration, IHostEnvironment>((options, configuration, environment) =>
            {
                var allowedOrigins = ResolveAllowedOrigins(configuration, environment);
                options.AddPolicy(CorsPolicyName, policy =>
                {
                    if (allowedOrigins.Length > 0)
                    {
                        policy
                            .WithOrigins(allowedOrigins)
                            .AllowAnyHeader()
                            .AllowAnyMethod()
                            .WithExposedHeaders("Content-Disposition");
                    }
                });
            });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/problem+json";
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Demasiados intentos de inicio de sesión",
                    Detail = "Se superó el límite de solicitudes permitido. Intente nuevamente en unos instantes.",
                    Instance = context.HttpContext.Request.Path
                };
                await context.HttpContext.Response.WriteAsJsonAsync(
                        problem,
                        options: null,
                        contentType: "application/problem+json",
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            };

            options.AddPolicy(AuthLoginRateLimitPolicy, httpContext =>
            {
                var configuration = httpContext.RequestServices.GetRequiredService<IConfiguration>();
                var environment = httpContext.RequestServices.GetRequiredService<IHostEnvironment>();
                var defaultLimit = environment.IsEnvironment("Testing") ? 1000 : 10;
                var permitLimit = configuration.GetValue<int?>("RateLimiting:LoginPermitLimit") ?? defaultLimit;
                var windowSeconds = configuration.GetValue<int?>("RateLimiting:LoginWindowSeconds") ?? 60;

                var clientIp = ResolveClientIp(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: clientIp,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(1, permitLimit),
                        Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            options.AddPolicy(AuthSessionRateLimitPolicy, httpContext =>
            {
                var configuration = httpContext.RequestServices.GetRequiredService<IConfiguration>();
                var environment = httpContext.RequestServices.GetRequiredService<IHostEnvironment>();
                var defaultLimit = environment.IsEnvironment("Testing") ? 1000 : 30;
                var permitLimit = configuration.GetValue<int?>("RateLimiting:SessionPermitLimit") ?? defaultLimit;
                var windowSeconds = configuration.GetValue<int?>("RateLimiting:SessionWindowSeconds") ?? 60;

                var clientIp = ResolveClientIp(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: clientIp,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(1, permitLimit),
                        Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });

        return services;
    }

    public static void ValidateProductionSecrets(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        {
            return;
        }

        var signingKey = configuration["Jwt:SigningKey"]?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(signingKey)
            || signingKey.Length < 32
            || signingKey.StartsWith("ARCHIPLAN_DEV_SIGNING_KEY", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Configuración insegura en Producción: debe definir un Jwt:SigningKey único de al menos 32 caracteres (no se permite la clave de desarrollo).");
        }

        var seedEnabled = configuration.GetValue<bool?>("Seed:Enabled") ?? true;
        if (seedEnabled)
        {
            var adminPass = configuration["Seed:AdminPassword"] ?? string.Empty;
            var profPass = configuration["Seed:ProfessionalPassword"] ?? string.Empty;
            if (string.IsNullOrWhiteSpace(adminPass)
                || string.IsNullOrWhiteSpace(profPass)
                || string.Equals(adminPass, "Admin1234!", StringComparison.Ordinal)
                || string.Equals(profPass, "Arqui1234!", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Configuración insegura en Producción: cuando Seed:Enabled es true, debe reemplazar las contraseñas por defecto de Seed:AdminPassword y Seed:ProfessionalPassword.");
            }
        }
    }

    public static IApplicationBuilder UseGlobalProblemDetailsExceptionHandler(
        this IApplicationBuilder app,
        IHostEnvironment environment)
    {
        app.UseExceptionHandler(exceptionApp =>
        {
            exceptionApp.Run(async context =>
            {
                var feature = context.Features.Get<IExceptionHandlerFeature>();
                var exception = feature?.Error;

                var (statusCode, title, detail) = exception switch
                {
                    BadHttpRequestException badReq when badReq.StatusCode == StatusCodes.Status413PayloadTooLarge => (
                        StatusCodes.Status413PayloadTooLarge,
                        "Carga útil demasiado grande",
                        "El tamaño del archivo o cuerpo enviado supera el límite máximo permitido."),
                    BadHttpRequestException => (
                        StatusCodes.Status400BadRequest,
                        "Solicitud inválida",
                        "El formato de los datos enviados no es válido."),
                    _ => (
                        StatusCodes.Status500InternalServerError,
                        "Error interno del servidor",
                        environment.IsDevelopment() && exception is not null
                            ? exception.Message
                            : "Ocurrió un error inesperado al procesar la solicitud.")
                };

                context.Response.StatusCode = statusCode;
                context.Response.ContentType = "application/problem+json";

                var problem = new ProblemDetails
                {
                    Status = statusCode,
                    Title = title,
                    Detail = detail,
                    Instance = context.Request.Path
                };

                await context.Response.WriteAsJsonAsync(
                        problem,
                        options: null,
                        contentType: "application/problem+json")
                    .ConfigureAwait(false);
            });
        });

        return app;
    }

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                headers["X-Permitted-Cross-Domain-Policies"] = "none";
                return Task.CompletedTask;
            });

            await next().ConfigureAwait(false);
        });

        return app;
    }

    public static IApplicationBuilder UsePayloadSizeValidation(this IApplicationBuilder app)
    {
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            var contentLength = context.Request.ContentLength;

            if (contentLength.HasValue)
            {
                long? limit = null;
                string? label = null;

                if (path.Contains("/profile/logo", StringComparison.OrdinalIgnoreCase))
                {
                    limit = MaxLogoPayloadBytes;
                    label = "2 MB";
                }
                else if (path.Contains("/import/", StringComparison.OrdinalIgnoreCase))
                {
                    limit = MaxImportPayloadBytes;
                    label = "5 MB";
                }
                else if (contentLength.Value > MaxGlobalRequestBodyBytes)
                {
                    limit = MaxGlobalRequestBodyBytes;
                    label = "10 MB";
                }

                if (limit.HasValue && contentLength.Value > limit.Value)
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    context.Response.ContentType = "application/problem+json";
                    var problem = new ProblemDetails
                    {
                        Status = StatusCodes.Status413PayloadTooLarge,
                        Title = "Archivo o carga útil demasiado grande",
                        Detail = $"El tamaño enviado supera el límite máximo permitido de {label}.",
                        Instance = context.Request.Path
                    };
                    await context.Response.WriteAsJsonAsync(
                        problem,
                        options: null,
                        contentType: "application/problem+json")
                    .ConfigureAwait(false);
                    return;
                }
            }

            await next().ConfigureAwait(false);
        });

        return app;
    }

    private static string[] ResolveAllowedOrigins(IConfiguration configuration, IHostEnvironment environment)
    {
        var configuredArray = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var configuredCsv = configuration["Cors:AllowedOriginsCsv"];
        var fromCsv = string.IsNullOrWhiteSpace(configuredCsv)
            ? []
            : configuredCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var combined = configuredArray
            .Concat(fromCsv)
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (combined.Length > 0)
        {
            return combined;
        }

        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        {
            return ["http://localhost:5173", "http://localhost:3000", "http://127.0.0.1:5173"];
        }

        return [];
    }

    private static string ResolveClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? IPAddress.Loopback.ToString();
}
