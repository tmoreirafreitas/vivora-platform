using Microsoft.EntityFrameworkCore;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Persistence;

namespace Vivora.IntegrationTests;

/// <summary>
/// Ponte entre o mapeamento Fluent e o schema real: cada entidade é gravada e lida de
/// volta pelo <see cref="Vivora.Infrastructure.Persistence.VivoraDbContext"/> contra o
/// Postgres do fixture. Se o mapeamento divergir do DER (nome de coluna, default, FK),
/// a gravação falha aqui — o contrato de nomes vive nos testes SQL de
/// <see cref="IdentitySchemaIntegrationTests"/>; este arquivo prova que o EF o respeita.
/// </summary>
[Collection("vivora-api")]
public sealed class IdentityEntityMappingIntegrationTests
{
    private static readonly string HashValido = new('h', 60);

    private readonly VivoraPostgresFixture _postgres;

    public IdentityEntityMappingIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private VivoraDbContext NovoContexto() => VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);

    [Fact]
    public async Task Deve_PersistirERecuperarUsuario_QuandoSalvoPeloDbContext()
    {
        var email = $"ef-user-{Guid.NewGuid():N}@vivora.test";

        await using (var context = NovoContexto())
        {
            var user = User.Create(Guid.CreateVersion7(), email, HashValido, "Paciente da Ponte EF");
            context.Set<User>().Add(user);
            await context.SaveChangesAsync();

            // A fábrica lavra o id v7 — a aplicação nunca recebe Guid.Empty.
            Assert.NotEqual(Guid.Empty, user.Id);
        }

        await using (var context = NovoContexto())
        {
            var recuperado = await context.Set<User>().AsNoTracking().SingleAsync(u => u.Email == email);

            Assert.Equal(HashValido, recuperado.PasswordHash);
            Assert.Equal("Paciente da Ponte EF", recuperado.FullName);
            Assert.NotEqual(default, recuperado.CreatedAt);
        }
    }

    [Fact]
    public async Task Deve_PersistirPatientAnclado_QuandoIdForOMesmoDoUser()
    {
        await using var context = NovoContexto();

        var user = User.Create(
            Guid.CreateVersion7(), $"ef-patient-{Guid.NewGuid():N}@vivora.test", HashValido, "Paciente da Âncora");
        context.Set<User>().Add(user);
        await context.SaveChangesAsync();

        // 1:1 por construção (DER §1.2): o id do patient É o id do user — ValueGeneratedNever.
        var patient = Patient.Create(user.Id);
        context.Set<Patient>().Add(patient);
        await context.SaveChangesAsync();

        var recuperado = await context.Set<Patient>().AsNoTracking().SingleAsync(p => p.Id == user.Id);
        Assert.NotEqual(default, recuperado.CreatedAt);
    }

    [Fact]
    public async Task Deve_RejeitarPatientOrfao_QuandoSalvoPeloDbContextSemUserCorrespondente()
    {
        await using var context = NovoContexto();

        context.Set<Patient>().Add(Patient.Create(Guid.NewGuid()));

        var falha = await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());
        Assert.Contains("fk_patients_users", FalhaInterna(falha).Message);
    }

    [Fact]
    public async Task Deve_PersistirERecuperarRefreshToken_QuandoVinculadoAUser()
    {
        var userId = await CriarUserAsync();
        var agora = DateTimeOffset.UtcNow;

        await using (var context = NovoContexto())
        {
            var token = RefreshToken.Create(
                Guid.CreateVersion7(), userId, $"hash-{Guid.NewGuid():N}", agora, agora.AddDays(7));
            context.Set<RefreshToken>().Add(token);
            await context.SaveChangesAsync();

            Assert.NotEqual(Guid.Empty, token.Id);
        }

        await using (var context = NovoContexto())
        {
            var recuperado = await context.Set<RefreshToken>().AsNoTracking()
                .SingleAsync(t => t.UserId == userId);

            Assert.Null(recuperado.RevokedAt);
            Assert.Null(recuperado.ReplacedById);
        }
    }

    [Fact]
    public async Task Deve_PersistirERecuperarPasswordResetToken_QuandoVinculadoAUser()
    {
        var userId = await CriarUserAsync();
        var agora = DateTimeOffset.UtcNow;

        await using (var context = NovoContexto())
        {
            var token = PasswordResetToken.Create(
                Guid.CreateVersion7(), userId, $"hash-{Guid.NewGuid():N}", agora, agora.AddHours(1));
            context.Set<PasswordResetToken>().Add(token);
            await context.SaveChangesAsync();

            Assert.NotEqual(Guid.Empty, token.Id);
        }

        await using (var context = NovoContexto())
        {
            var recuperado = await context.Set<PasswordResetToken>().AsNoTracking()
                .SingleAsync(t => t.UserId == userId);

            // Uso único (HU-002 AC5): nasce aberto — used_at nulo até o consumo.
            Assert.Null(recuperado.UsedAt);
        }
    }

    [Fact]
    public async Task Deve_PersistirERecuperarNotificacao_QuandoVinculadaAUser()
    {
        var userId = await CriarUserAsync();

        await using (var context = NovoContexto())
        {
            var notificacao = Notification.Create(
                Guid.CreateVersion7(), userId, "password_recovery", "inbox", // evento do CHECK da HU-002 (DER §4.1)
                "Recuperação de acesso solicitada", DateTimeOffset.UtcNow);
            context.Set<Notification>().Add(notificacao);
            await context.SaveChangesAsync();

            Assert.NotEqual(Guid.Empty, notificacao.Id);
        }

        await using (var context = NovoContexto())
        {
            var recuperada = await context.Set<Notification>().AsNoTracking()
                .SingleAsync(n => n.RecipientUserId == userId);

            Assert.Equal("password_recovery", recuperada.Event);
            Assert.Equal(0, recuperada.DeliveryAttempts); // DEFAULT 0 do DER §4.1
            Assert.Null(recuperada.ReadAt);
        }
    }

    private async Task<Guid> CriarUserAsync()
    {
        await using var context = NovoContexto();

        var user = User.Create(
            Guid.CreateVersion7(), $"ef-ref-{Guid.NewGuid():N}@vivora.test", HashValido, "Paciente de Referência");
        context.Set<User>().Add(user);
        await context.SaveChangesAsync();
        return user.Id;
    }

    private static Exception FalhaInterna(DbUpdateException falha) =>
        falha.InnerException ?? falha;
}
