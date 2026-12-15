using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Health;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Security;
using Vivora.Application.Kernel;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Availability.DependencyInjection;
using Vivora.Infrastructure.Clinical.DependencyInjection;
using Vivora.Infrastructure.Catalog.DependencyInjection;
using Vivora.Infrastructure.Identity.DependencyInjection;
using Vivora.Infrastructure.Notifications.DependencyInjection;
using Vivora.Infrastructure.Profiles.DependencyInjection;
using Vivora.Infrastructure.Scheduling.DependencyInjection;
using Vivora.Infrastructure.Health;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure;

/// <summary>
/// Composition root da Infrastructure: registra DbContext e adaptadores da camada.
/// Chamado apenas pelo ponto de entrada da Api (ADR-0002) — nenhum tipo de Vivora.Api.*
/// referencia a Infrastructure (bloqueado em tests/ArchitectureTests).
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    public const string ConnectionStringName = "Vivora";

    public static IServiceCollection AddVivoraInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"A connection string named '{ConnectionStringName}' is not configured.");

        services.AddDbContext<VivoraDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IDatabaseConnectivityProbe, DatabaseConnectivityProbe>();

        // ADR-0009: notificações persistidas (outbox sem broker) — o caso de uso grava na
        // mesma transação do fato; o worker de e-mail consome pela porta própria do canal.
        // Política do canal, template e transporte SMTP compõem aqui (fail-fast SEG-A03).
        services.AddVivoraNotifications(configuration);

        // ADR-0007 D11 / HU-002: módulo de identidade (hash, tokens, sessões) — a validação
        // fail-fast de política e segredos acontece aqui, na composição (SEG-A01/A03/C03).
        services.AddVivoraIdentity(configuration);

        // HU-003: módulo Catalog — leitura somente do catálogo fixo de especialidades.
        services.AddVivoraCatalog();

        // HU-003: módulo Profiles — credenciamento e especialidades do profissional.
        services.AddVivoraProfiles();

        // HU-007: módulo Availability — grade semanal, duração e exceções do profissional.
        services.AddVivoraAvailability(configuration);

        // HU-008: módulo Scheduling — consulta confirmada e vínculo de atendimento.
        services.AddVivoraScheduling();

        // HU-012: módulo Clinical — registro de atendimento e leitura do prontuário.
        services.AddVivoraClinical();

        return services;
    }

    /// <summary>
    /// Aplica as migrations pendentes (ADR-0012 item 2: schema exclusivamente por
    /// migration). Quem chama é o composition root da Api, mas o `DbContext` nunca
    /// sai da Infrastructure: a Api dispara a
    /// aplicação e recebe apenas a conclusão.
    /// </summary>
    public static async Task ApplyPendingMigrationsAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<VivoraDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>
    /// Cria o primeiro administrador a partir da configuração (ADR-0007 D7 — decisão do
    /// blueprint: sem HU de gestão de administradores nesta entrega). Lê
    /// <c>Admin:Nome</c>, <c>Admin:Email</c> e <c>Admin:Senha</c> — valores vindos de
    /// variável de ambiente, nunca do repositório — e é idempotente por e-mail: sem os três
    /// valores, nada é criado; com apenas parte deles (ou senha fora da política de
    /// 10–128 caracteres), a subida falha na hora para o erro operacional aparecer, em vez
    /// de um administrador silenciosamente ausente. E-mail já registrado com outro papel
    /// nunca é promovido: também derruba a subida. A senha grava só o hash BCrypt e nunca
    /// vai a log (Premissa VI).
    /// </summary>
    public static async Task SeedAdministratorAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var admin = LerConfiguracaoDoAdmin(configuration);
        if (admin is null)
            return;

        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var adminRepository = scope.ServiceProvider.GetRequiredService<IAdminRepository>();

        var existente = await userRepository.GetByEmailAsync(admin.Email, cancellationToken);
        if (existente is not null)
        {
            // Idempotente: o admin já existe — a senha configurada não o rotaciona.
            if (await adminRepository.GetByIdAsync(existente.Id, cancellationToken) is not null)
                return;

            throw new InvalidOperationException(
                "O e-mail do administrador inicial já está registrado com outro papel: corrija a configuração antes de subir.");
        }

        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var user = User.Create(
            Guid.CreateVersion7(), admin.Email, passwordHasher.Hash(admin.Senha), admin.Nome);
        await userRepository.AddAsync(user, cancellationToken);
        await adminRepository.AddAsync(Admin.Create(user.Id), cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
        {
            throw new InvalidOperationException(
                "Não foi possível criar o administrador inicial: verifique a configuração e tente novamente.");
        }
    }

    /// <summary>Valores do administrador inicial já conferidos (nome aparado, e-mail normalizado).</summary>
    private sealed record AdminInicialConfiguracao(string Nome, string Email, string Senha);

    /// <summary>
    /// Lê e confere a configuração do seed: os três valores ausentes devolvem null (nada é
    /// criado); parte deles — ou senha fora da política de 10–128 caracteres — é erro
    /// operacional e derruba a subida na hora.
    /// </summary>
    private static AdminInicialConfiguracao? LerConfiguracaoDoAdmin(IConfiguration configuration)
    {
        var nome = configuration["Admin:Nome"];
        var email = configuration["Admin:Email"];
        var senha = configuration["Admin:Senha"];

        if (string.IsNullOrWhiteSpace(nome) &&
            string.IsNullOrWhiteSpace(email) &&
            string.IsNullOrWhiteSpace(senha))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(nome) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(senha))
        {
            throw new InvalidOperationException(
                "A configuração do administrador inicial está parcial: informe Admin:Nome, Admin:Email e Admin:Senha, ou nenhum dos três.");
        }

        if (senha.Length is < 10 or > 128)
        {
            throw new InvalidOperationException(
                "A senha do administrador inicial deve ter entre 10 e 128 caracteres (política de senha do produto).");
        }

        return new AdminInicialConfiguracao(
            nome.Trim(), email.Trim().ToLowerInvariant(), senha);
    }
}
