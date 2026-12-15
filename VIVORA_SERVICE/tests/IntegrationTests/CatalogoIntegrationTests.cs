using System.Net;
using System.Net.Http.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Catálogo de especialidades (HU-003, módulo Catalog do ADR-0001): leitura pública paginada
/// das especialidades ativas (Premissa V — padrão 10, máximo 100, ordenação determinística).
/// O endpoint é a fonte do seletor do cadastro de profissional: só o que está ativo pode ser
/// escolhido, e página fora da faixa é erro tipado de validação — nunca lista sem limite.
/// </summary>
[Collection("vivora-api")]
public sealed class CatalogoIntegrationTests
{
    private readonly VivoraPostgresFixture _postgres;

    public CatalogoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_ListarPrimeiraPaginaComDezItens_QuandoConsultaForFeitaSemParametros()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var pagina = await client.GetFromJsonAsync<PaginaEspecialidades>("/api/catalogo/especialidades");

        Assert.NotNull(pagina);
        Assert.Equal(1, pagina!.Pagina);
        Assert.Equal(10, pagina.TamanhoPagina);
        Assert.Equal(12, pagina.TotalRegistros);
        Assert.Equal(2, pagina.TotalPaginas);
        Assert.True(pagina.TemProximaPagina);
        Assert.False(pagina.TemPaginaAnterior);
        Assert.Equal(10, pagina.Itens.Count);
        Assert.Equal(10, pagina.Itens.Select(i => i.Codigo).Distinct().Count());
        Assert.All(pagina.Itens, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Codigo));
            Assert.False(string.IsNullOrWhiteSpace(item.Nome));
            Assert.NotEqual(Guid.Empty, item.Id);
        });
    }

    [Fact]
    public async Task Deve_RetornarPaginaSolicitadaSemRepetirItens_QuandoPaginaETamanhoForemInformados()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var primeira = await client.GetFromJsonAsync<PaginaEspecialidades>(
            "/api/catalogo/especialidades?pagina=1&tamanhoPagina=5");
        var segunda = await client.GetFromJsonAsync<PaginaEspecialidades>(
            "/api/catalogo/especialidades?pagina=2&tamanhoPagina=5");

        Assert.NotNull(primeira);
        Assert.NotNull(segunda);
        Assert.Equal(2, segunda!.Pagina);
        Assert.Equal(5, segunda.TamanhoPagina);
        Assert.Equal(3, segunda.TotalPaginas);
        Assert.True(segunda.TemPaginaAnterior);
        Assert.Empty(
            primeira!.Itens.Select(i => i.Codigo).Intersect(segunda.Itens.Select(i => i.Codigo)));
        Assert.Equal(5, segunda.Itens.Count);
    }

    [Fact]
    public async Task Deve_RejeitarTamanhoDePaginaAcimaDeCem_QuandoConsultaExcederMaximoDaPremissaV()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync("/api/catalogo/especialidades?tamanhoPagina=101");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemaCatalogo>();
        Assert.NotNull(problema);
        Assert.Contains(problema!.Errors!, erro => erro.Code == "paginacao-invalida");
    }

    [Fact]
    public async Task Deve_RejeitarPaginaMenorQueUm_QuandoPaginaForZero()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync("/api/catalogo/especialidades?pagina=0");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_NaoListarEspecialidadeInativa_QuandoCatalogoForConsultado()
    {
        var codeInativo = $"inativa-{Guid.NewGuid():N}";
        await InserirSpecialtyAsync(codeInativo, active: false);
        try
        {
            using var factory = new VivoraApiFactory(_postgres.ConnectionString);
            var client = factory.CreateClient();

            var pagina = await client.GetFromJsonAsync<PaginaEspecialidades>(
                "/api/catalogo/especialidades?tamanhoPagina=100");

            Assert.NotNull(pagina);
            Assert.Equal(12, pagina!.TotalRegistros);
            Assert.DoesNotContain(pagina.Itens, item => item.Codigo == codeInativo);
        }
        finally
        {
            await RemoverSpecialtyAsync(codeInativo);
        }
    }

    private async Task InserirSpecialtyAsync(string code, bool active)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO specialties (code, name, active) VALUES (@code, @name, @active)", connection);
        command.Parameters.AddWithValue("code", code);
        command.Parameters.AddWithValue("name", "Especialidade Inativa da Teste");
        command.Parameters.AddWithValue("active", active);
        await command.ExecuteNonQueryAsync();
    }

    private async Task RemoverSpecialtyAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "DELETE FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        await command.ExecuteNonQueryAsync();
    }

    private sealed record PaginaEspecialidades(
        IReadOnlyList<EspecialidadeTeste> Itens,
        int Pagina,
        int TamanhoPagina,
        int TotalRegistros,
        int TotalPaginas,
        bool TemProximaPagina,
        bool TemPaginaAnterior);

    private sealed record EspecialidadeTeste(Guid Id, string Codigo, string Nome);

    private sealed record ProblemaCatalogo(IReadOnlyList<ErroCatalogo>? Errors);

    private sealed record ErroCatalogo(string Code, string Message, string? Field);
}
