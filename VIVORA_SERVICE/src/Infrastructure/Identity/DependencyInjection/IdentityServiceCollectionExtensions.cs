using Vivora.Application.Kernel;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Vivora.Application.Identity.Policies;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Security;
using Vivora.Application.Availability.Services;
using Vivora.Application.Identity.Services;
using Vivora.Application.Profiles.Services;
using Vivora.Application.Scheduling.Services;
using Vivora.Infrastructure.Identity.Repositories;
using Vivora.Infrastructure.Identity.Security;
using Vivora.Infrastructure.Identity.Services;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Identity.DependencyInjection;

/// <summary>
/// Composição do módulo de identidade (ADR-0007 D11): validação fail-fast da política de
/// senha e da chave de assinatura na própria composição — segredo só por variável de
/// ambiente (SEG-C01/C03), custo BCrypt ≥ 11 (SEG-A01), access JWT ≤ 15 minutos
/// (SEG-A03). Registrados também os adaptadores de persistência e o mecanismo de sessão. Chamado pelo
/// AddVivoraInfrastructure — nenhum tipo de Vivora.Api.* referencia a Infrastructure.
/// </summary>
public static class IdentityServiceCollectionExtensions
{
    /// <summary>Chave Base64 da configuração (Auth:Jwt:SigningKey) — segredo, nunca comitado.</summary>
    private const string SigningKeyPath = "Auth:Jwt:SigningKey";

    public static IServiceCollection AddVivoraIdentity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // SEG-A01: custo BCrypt mínimo 11 — abaixo disso a composição falha na hora.
        var workFactor = configuration.GetValue("Auth:Password:WorkFactor", 11);
        if (workFactor < 11)
            throw new InvalidOperationException(
                "Auth:Password:WorkFactor must be at least 11 (SEG-A01).");

        // SEG-C03: chave de assinatura ≥ 256 bits (32 bytes), Base64, exclusivamente por
        // variável de ambiente — o appsettings comitado traz só o nome da chave.
        var signingKeyBase64 = configuration[SigningKeyPath];
        if (string.IsNullOrWhiteSpace(signingKeyBase64))
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey is not configured (SEG-C03: provide a Base64 key of at least 32 bytes via environment).");

        byte[] signingKeyBytes;
        try
        {
            signingKeyBytes = Convert.FromBase64String(signingKeyBase64);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey must be a Base64-encoded string (SEG-C03).");
        }

        if (signingKeyBytes.Length < 32)
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey must decode to at least 32 bytes / 256 bits (SEG-C03).");

        // SEG-A03: access JWT de curta duração — 1 a 15 minutos; padrão de código 15.
        var accessTokenMinutes = configuration.GetValue("Auth:Jwt:AccessTokenMinutes", 15);
        if (accessTokenMinutes is < 1 or > 15)
            throw new InvalidOperationException(
                "Auth:Jwt:AccessTokenMinutes must be between 1 and 15 (SEG-A03).");

        // SEG-A08: janela do refresh (padrão 30 dias); expirado exige novo login.
        var refreshTokenDays = configuration.GetValue("Auth:Jwt:RefreshTokenDays", 30);
        if (refreshTokenDays < 1)
            throw new InvalidOperationException(
                "Auth:Jwt:RefreshTokenDays must be at least 1 (SEG-A08).");

        // SEG-A13: janela do token de recuperação ≤ 30 minutos (padrão 30); acima do teto
        // a composição falha — o teto é fixo da estratégia de segurança, não ajuste livre.
        var passwordResetMinutes = configuration.GetValue("Auth:Jwt:PasswordResetMinutes", 30);
        if (passwordResetMinutes is < 1 or > 30)
            throw new InvalidOperationException(
                "Auth:Jwt:PasswordResetMinutes must be between 1 and 30 (SEG-A13).");

        // SEG-A12: portão por conta — 5 falhas em 15 minutos (parâmetros do kickoff,
        // ajustáveis por configuração; fail-fast se alguém zerar a régua).
        var throttleFailures = configuration.GetValue("Auth:LoginThrottle:MaxFailures", 5);
        var throttleWindowMinutes = configuration.GetValue("Auth:LoginThrottle:WindowMinutes", 15);
        if (throttleFailures < 1 || throttleWindowMinutes < 1)
            throw new InvalidOperationException(
                "Auth:LoginThrottle:MaxFailures and WindowMinutes must be at least 1 (SEG-A12).");

        // Issuer/audience com padrão de código quando ausentes — contrato do validador JwtBearer.
        var issuer = configuration["Auth:Jwt:Issuer"] is { Length: > 0 } configuredIssuer
            ? configuredIssuer
            : "vivora-api";
        var audience = configuration["Auth:Jwt:Audience"] is { Length: > 0 } configuredAudience
            ? configuredAudience
            : "vivora-client";

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new SessionPolicy(accessTokenMinutes, refreshTokenDays));
        services.AddSingleton(new JwtEmissionOptions(issuer, audience));
        services.AddSingleton(new SymmetricSecurityKey(signingKeyBytes));

        // SEG-A04: validação do access JWT nas rotas protegidas — assinatura obrigatória
        // (alg:none rejeitado), iss/aud exatos do contrato de emissão (SEG-A03) e tolerância
        // de relógio ZERO: a janela de 15 minutos é o contrato, nenhuma folga o estica.
        // MapInboundClaims=false preserva as claims como emitidas (sub/role — SEG-A03).
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),
                    RequireSignedTokens = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                };
            });

        services.AddSingleton<IPasswordHasher>(new BcryptPasswordHasher(workFactor));
        // Um único mecanismo opaco (CSPRNG + SHA-256) atende as duas famílias de token; as
        // interfaces separam os contratos de vida (rotação × uso único — SEG-A05/SEG-A13).
        var tokenGenerator = new RefreshTokenGenerator();
        services.AddSingleton<IRefreshTokenGenerator>(tokenGenerator);
        services.AddSingleton<IPasswordResetTokenGenerator>(tokenGenerator);
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddSingleton<SessionIssuer>();
        services.AddSingleton(new PasswordResetPolicy(passwordResetMinutes));
        // SEG-A12: portão por conta é estado do processo — singleton; o TimeProvider real
        // entra só em produção (testes de integração cobrem o comportamento pela borda).
        services.AddSingleton<IAccountFailureTracker>(provider =>
            new InMemoryAccountFailureTracker(
                provider.GetRequiredService<TimeProvider>(),
                throttleFailures,
                TimeSpan.FromMinutes(throttleWindowMinutes)));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPatientRepository, PatientRepository>();
        services.AddScoped<IProfessionalRepository, ProfessionalRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        // HU-003: o cadastro do profissional (caso de uso de Profiles) provisiona a conta por
        // este contrato — a implementação é do dono dos dados (ADR-0001 R2).
        services.AddScoped<IProfessionalAccountProvisioner, ProfessionalAccountProvisioner>();
        // HU-004: o perfil público (caso de uso de Profiles) lê o nome de exibição da conta
        // por este contrato consumidor — a implementação é do dono dos dados (ADR-0001 R2).
        services.AddScoped<IProfessionalDisplayNameReader, ProfessionalDisplayNameReader>();
        // HU-008: a lista de consultas do paciente (caso de uso de Scheduling) lê os nomes dos
        // profissionais em lote por este contrato consumidor — implementação do dono (R2).
        services.AddScoped<IProfessionalDisplayNamesReader, ProfessionalDisplayNamesReader>();
        // HU-009: a agenda do profissional (caso de uso de Scheduling) lê os nomes dos pacientes
        // em lote por este contrato consumidor — implementação do dono dos dados (R2).
        services.AddScoped<IPatientDisplayNamesReader, PatientDisplayNamesReader>();
        // HU-007: a disponibilidade (caso de uso de Availability) lê o timezone IANA da âncora
        // por este contrato consumidor — a implementação é do dono dos dados (ADR-0001 R2).
        services.AddScoped<IProfessionalTimezoneReader, ProfessionalTimezoneReader>();
        // Resolução do papel pela âncora (M4) — depende dos repositórios scoped.
        services.AddScoped<AccountRoleResolver>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<RefreshTokenChainRevoker>();

        return services;
    }
}
