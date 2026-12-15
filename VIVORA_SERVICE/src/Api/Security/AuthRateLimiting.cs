using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Vivora.Api.Security;

/// <summary>
/// Rate limiting de autenticação (SEG-A12): 20 tentativas por IP por hora nos endpoints de
/// cadastro/login/recuperação/redefinição — rejeição 429 + Retry-After (o header é parte do
/// contrato; os limitadores nativos não o emitem sozinhos, o OnRejected o calcula da janela).
/// Usa o limitador nativo do ASP.NET Core (sem dependência nova — SEG-A12). Parâmetros do
/// kickoff ajustáveis por configuração (não são segredos):
/// Auth:RateLimit:RequestsPerIpPerHour = 20.
/// A política é aplicada endpoint a endpoint — nunca à API inteira.
/// </summary>
public static class AuthRateLimiting
{
    /// <summary>Nome da política por IP aplicada somente aos endpoints de autenticação.</summary>
    public const string IpPolicyName = "autenticacao-ip";

    public static IServiceCollection AddVivoraAuthRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var permitsPerIpPerHour = configuration.GetValue("Auth:RateLimit:RequestsPerIpPerHour", 20);
        if (permitsPerIpPerHour < 1)
            throw new InvalidOperationException(
                "Auth:RateLimit:RequestsPerIpPerHour must be at least 1 (SEG-A12).");

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Partition por IP de origem. Em TestServer/dev sem IP atribuído ("anon") o
            // bucket comum continua segurando o teto — o contrato do teste não depende do
            // valor do IP, só da partição estável por cliente.
            options.AddPolicy(IpPolicyName, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitsPerIpPerHour,
                        Window = TimeSpan.FromHours(1),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }));

            // 429 sem corpo (transporte — a contagem por conta com erro tipado é do caso de
            // uso, SEG-A12). Retry-After em segundos: se o lease da rejeição trouxer a
            // sugestão do limitador (metadata Retry-After), ela manda; senão, o teto da
            // janela fixa (1 hora — SEG-A12).
            options.OnRejected = (context, cancellationToken) =>
            {
                var espera = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var sugerido)
                    ? sugerido
                    : TimeSpan.FromHours(1);

                context.HttpContext.Response.Headers.RetryAfter =
                    ((int)Math.Ceiling(Math.Max(espera.TotalSeconds, 1))).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };
        });

        return services;
    }
}
