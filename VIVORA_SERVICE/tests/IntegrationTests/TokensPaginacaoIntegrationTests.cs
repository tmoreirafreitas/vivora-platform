using Microsoft.EntityFrameworkCore;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;
using Vivora.Infrastructure.Identity.Repositories;
using Vivora.Infrastructure.Identity.Security;
using Vivora.Infrastructure.Notifications.Repositories;
using Vivora.Infrastructure.Persistence;

namespace Vivora.IntegrationTests;

/// <summary>
/// Paginação dos tokens abertos (Premissa V): a
/// revogação em cascata da redefinição de senha varre todas as páginas na MESMA
/// sessão — a mutação só chega ao banco no commit, então as páginas seguintes
/// continuam lendo as linhas ainda abertas, em ordem determinística, sem repetir
/// nem pular nenhuma. Este teste exercita exatamente esse loop com volume maior
/// que a página padrão (10).
/// </summary>
[Collection("vivora-api")]
public sealed class TokensPaginacaoIntegrationTests
{
    private readonly VivoraPostgresFixture _postgres;

    public TokensPaginacaoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private VivoraDbContext NovoContexto() => VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);

    [Fact]
    public async Task Deve_VarrerTodasAsPaginasSemRepetirNemPular_QuandoHaMaisSessoesAbertasQueUmaPagina()
    {
        var agora = DateTimeOffset.UtcNow;
        Guid userId;

        await using (var seed = NovoContexto())
        {
            var user = User.Create(
                Guid.CreateVersion7(), $"paginacao-{Guid.NewGuid():N}@vivora.test", new string('h', 60), "Paciente da Paginação");
            seed.Set<User>().Add(user);
            await seed.SaveChangesAsync();
            userId = user.Id;

            for (var i = 0; i < 15; i++)
            {
                seed.Set<RefreshToken>().Add(RefreshToken.Create(
                    Guid.CreateVersion7(), userId, $"hash-pag-{Guid.NewGuid():N}", agora, agora.AddDays(7)));
            }
            await seed.SaveChangesAsync();
        }

        var revogados = new List<Guid>();
        await using (var context = NovoContexto())
        {
            var repository = new RefreshTokenRepository(context);
            var unitOfWork = new UnitOfWork(context);

            // O mesmo loop de ResetPassword (SEG-A10): página de 10, todas as páginas.
            for (var pagina = 1; ; pagina++)
            {
                var sessoes = await repository.GetOpenByUserIdAsync(userId, pagina, 10, CancellationToken.None);
                if (pagina == 1)
                {
                    Assert.Equal(15, sessoes.TotalCount);
                    Assert.Equal(2, sessoes.TotalPages);
                }

                foreach (var sessao in sessoes)
                {
                    sessao.RevokeAt(agora);
                    revogados.Add(sessao.Id);
                }

                if (!sessoes.HasNextPage)
                    break;
            }

            Assert.Equal(15, revogados.Count);
            Assert.Equal(15, revogados.Distinct().Count());

            var commit = await unitOfWork.CommitAsync(CancellationToken.None);
            Assert.True(commit.IsSuccess);
        }

        await using var verificacao = NovoContexto();
        Assert.Equal(0, await verificacao.Set<RefreshToken>()
            .CountAsync(t => t.UserId == userId && t.RevokedAt == null));
        Assert.Equal(15, await verificacao.Set<RefreshToken>()
            .CountAsync(t => t.UserId == userId && t.RevokedAt != null));
    }

    [Fact]
    public async Task Deve_RejeitarPaginaQueExcederiaSkip_QuandoNumeroDaPaginaEhExtremo()
    {
        // (pageNumber - 1) * pageSize precisa caber no int aceito pelo Skip: página
        // extrema é erro do chamador (ArgumentOutOfRange nomeando pageNumber),
        // nunca Skip negativo nem salto silencioso por overflow.
        await using var context = NovoContexto();
        var repository = new RefreshTokenRepository(context);

        var excecao = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repository.GetOpenByUserIdAsync(Guid.NewGuid(), int.MaxValue, 10, CancellationToken.None));

        Assert.Equal("pageNumber", excecao.ParamName);
    }

    [Fact]
    public async Task Deve_PaginarComTamanhoUm_QuandoPaginaEhValida()
    {
        // Regressão HU-012: o guarda de overflow em int transbordava com pageSize 1
        // (int.MaxValue / 1 + 1 estoura o int) e rejeitava até a página 1 — qualquer
        // listagem com tamanhoPagina=1 respondia 500.
        var agora = DateTimeOffset.UtcNow;
        Guid userId;
        await using (var seed = NovoContexto())
        {
            var user = User.Create(
                Guid.CreateVersion7(), $"tamanho-um-{Guid.NewGuid():N}@vivora.test", new string('h', 60), "Paciente Tamanho Um");
            seed.Set<User>().Add(user);
            await seed.SaveChangesAsync();
            userId = user.Id;

            for (var i = 0; i < 2; i++)
            {
                seed.Set<RefreshToken>().Add(RefreshToken.Create(
                    Guid.CreateVersion7(), userId, $"hash-um-{Guid.NewGuid():N}", agora, agora.AddDays(7)));
            }
            await seed.SaveChangesAsync();
        }

        await using var context = NovoContexto();
        var repository = new RefreshTokenRepository(context);

        var primeiraPagina = await repository.GetOpenByUserIdAsync(userId, 1, 1, CancellationToken.None);
        Assert.Single(primeiraPagina);
        Assert.Equal(2, primeiraPagina.TotalCount);
        Assert.True(primeiraPagina.HasNextPage);

        var segundaPagina = await repository.GetOpenByUserIdAsync(userId, 2, 1, CancellationToken.None);
        Assert.Single(segundaPagina);
        Assert.False(segundaPagina.HasNextPage);
        Assert.NotEqual(primeiraPagina[0].Id, segundaPagina[0].Id);
    }

    [Fact]
    public async Task Deve_PaginarFilaDoWorkerComTotalExato_QuandoHaMaisPendentesQueUmaPagina()
    {
        var agora = DateTimeOffset.UtcNow;
        Guid userId;

        await using (var seed = NovoContexto())
        {
            var user = User.Create(
                Guid.CreateVersion7(), $"fila-{Guid.NewGuid():N}@vivora.test", new string('h', 60), "Paciente da Fila");
            seed.Set<User>().Add(user);
            await seed.SaveChangesAsync();
            userId = user.Id;

            for (var i = 0; i < 101; i++)
            {
                seed.Set<Notification>().Add(Notification.ParaRecuperacaoDeAcesso(
                    Guid.CreateVersion7(), userId, agora.AddMinutes(-5), $"cap-{Guid.NewGuid():N}"));
            }
            await seed.SaveChangesAsync();
        }

        await using var context = NovoContexto();
        var repository = new EmailNotificationWorkerRepository(context, new RefreshTokenGenerator());

        var pagina1 = await repository.GetPendentesVencidasAsync(userId, agora, 1, 100, CancellationToken.None);
        Assert.Equal(100, pagina1.Count);
        Assert.Equal(101, pagina1.TotalCount);
        Assert.True(pagina1.HasNextPage);

        var pagina2 = await repository.GetPendentesVencidasAsync(userId, agora, 2, 100, CancellationToken.None);
        Assert.Single(pagina2);
        Assert.Equal(101, pagina2.TotalCount);
        Assert.False(pagina2.HasNextPage);
    }
}
