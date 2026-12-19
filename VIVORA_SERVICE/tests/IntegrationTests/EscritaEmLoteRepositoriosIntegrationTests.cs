using Microsoft.EntityFrameworkCore;
using Vivora.Domain.Availability;
using Vivora.Domain.Catalog;
using Vivora.Domain.Notifications;
using Vivora.Domain.Profiles;
using Vivora.Domain.Identity;
using Vivora.Infrastructure.Availability.Repositories;
using Vivora.Infrastructure.Notifications.Repositories;
using Vivora.Infrastructure.Persistence;
using Vivora.Infrastructure.Profiles.Repositories;

namespace Vivora.IntegrationTests;

/// <summary>
/// Escrita em lote dos repositórios: uma chamada do contrato grava ou remove o conjunto
/// inteiro na mesma transação do unit of work (nenhum caso de uso chama o repositório por item).
/// </summary>
[Collection("vivora-api")]
public sealed class EscritaEmLoteRepositoriosIntegrationTests
{
    private static readonly string HashValido = new('h', 60);
    private static readonly DateTimeOffset Agora = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly VivoraPostgresFixture _postgres;

    public EscritaEmLoteRepositoriosIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private VivoraDbContext NovoContexto() => VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);

    private static async Task<Guid> CriarProfissionalAsync(VivoraDbContext context)
    {
        var user = User.Create(
            Guid.CreateVersion7(), $"lote-{Guid.NewGuid():N}@vivora.test", HashValido, "Profissional do Lote");
        context.Set<User>().Add(user);
        context.Set<Professional>().Add(Professional.Create(user.Id));
        await context.SaveChangesAsync();
        return user.Id;
    }

    private static WeeklySchedule Faixa(Guid professionalId, int dia, int horaInicio) =>
        WeeklySchedule.Create(
            Guid.CreateVersion7(), professionalId, dia,
            new TimeOnly(horaInicio, 0), new TimeOnly(horaInicio + 2, 0), Agora);

    [Fact]
    public async Task Deve_GravarTodasAsFaixas_Quando_AdicionadasEmLote()
    {
        await using var context = NovoContexto();
        var professionalId = await CriarProfissionalAsync(context);
        var repositorio = new WeeklyScheduleRepository(context);

        await repositorio.AddRangeAsync(
            [Faixa(professionalId, 1, 8), Faixa(professionalId, 2, 8), Faixa(professionalId, 3, 14)],
            CancellationToken.None);
        await context.SaveChangesAsync();

        await using var leitura = NovoContexto();
        Assert.Equal(3, await leitura.Set<WeeklySchedule>().CountAsync(w => w.ProfessionalId == professionalId));
    }

    [Fact]
    public async Task Deve_RemoverTodasAsFaixas_Quando_RemovidasEmLote()
    {
        await using var context = NovoContexto();
        var professionalId = await CriarProfissionalAsync(context);
        var repositorio = new WeeklyScheduleRepository(context);
        await repositorio.AddRangeAsync(
            [Faixa(professionalId, 1, 8), Faixa(professionalId, 2, 8)], CancellationToken.None);
        await context.SaveChangesAsync();

        var atuais = await repositorio.ListByProfessionalIdAsync(professionalId, CancellationToken.None);
        repositorio.RemoveRange(atuais);
        await context.SaveChangesAsync();

        await using var leitura = NovoContexto();
        Assert.Empty(await leitura.Set<WeeklySchedule>().Where(w => w.ProfessionalId == professionalId).ToListAsync());
    }

    private static async Task<Guid[]> CriarEspecialidadesAsync(VivoraDbContext context, int quantidade)
    {
        var especialidades = Enumerable.Range(0, quantidade)
            .Select(_ => Specialty.Create(
                Guid.CreateVersion7(), $"lote-{Guid.NewGuid():N}", "Especialidade do Lote", true, Agora))
            .ToList();
        context.Set<Specialty>().AddRange(especialidades);
        await context.SaveChangesAsync();
        return [.. especialidades.Select(e => e.Id)];
    }

    [Fact]
    public async Task Deve_GravarERemoverTodosOsVinculos_Quando_EscritosEmLote()
    {
        await using var context = NovoContexto();
        var professionalId = await CriarProfissionalAsync(context);
        var especialidadeIds = await CriarEspecialidadesAsync(context, 3);
        var repositorio = new ProfessionalSpecialtyRepository(context);

        await repositorio.AddRangeAsync(
            [.. especialidadeIds.Select(id => ProfessionalSpecialty.Create(professionalId, id))],
            CancellationToken.None);
        await context.SaveChangesAsync();
        var vinculos = await repositorio.ListByProfessionalIdAsync(professionalId, CancellationToken.None);
        Assert.Equal(3, vinculos.Count);

        repositorio.RemoveRange(vinculos);
        await context.SaveChangesAsync();

        await using var leitura = NovoContexto();
        Assert.Empty(await leitura.Set<ProfessionalSpecialty>()
            .Where(v => v.ProfessionalId == professionalId).ToListAsync());

        // O catálogo é compartilhado entre as suítes: devolve-o como estava.
        await leitura.Set<Specialty>().Where(s => especialidadeIds.Contains(s.Id)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Deve_GravarERemoverTodasAsNotificacoes_Quando_EscritasEmLote()
    {
        await using var context = NovoContexto();
        var professionalId = await CriarProfissionalAsync(context);
        var repositorio = new NotificationRepository(context);
        var notificacoes = Enumerable.Range(0, 3)
            .Select(i => Notification.ParaRecuperacaoDeAcesso(Guid.CreateVersion7(), professionalId, Agora, $"valor-{i}"))
            .ToList();

        await repositorio.AddRangeAsync(notificacoes, CancellationToken.None);
        await context.SaveChangesAsync();
        await using (var leitura = NovoContexto())
            Assert.Equal(3, await leitura.Set<Notification>().CountAsync(n => n.RecipientUserId == professionalId));

        repositorio.RemoveRange(notificacoes);
        await context.SaveChangesAsync();

        await using var aposRemocao = NovoContexto();
        Assert.Empty(await aposRemocao.Set<Notification>().Where(n => n.RecipientUserId == professionalId).ToListAsync());
    }
}
