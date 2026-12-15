using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-006 — busca de profissionais por especialidade: o visitante (sem sessão) encontra
/// somente profissionais publicados (aprovados + completos) que atendem à especialidade,
/// com nome, especialidades e local — nunca e-mail, conselho ou dado clínico (AC1/AC3/AC4/AC5).
/// A suíte compartilha o banco da coleção, então as asserções filtram pelos ids criados
/// neste próprio teste em vez de assumir o conjunto inteiro de resultados.
/// </summary>
[Collection("vivora-api")]
public sealed class BuscaProfissionaisIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";

    private readonly VivoraPostgresFixture _postgres;

    public BuscaProfissionaisIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_RetornarProfissionalPublicado_QuandoVisitanteBuscarPorEspecialidadeSemSessao()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var email = $"busca-{Guid.NewGuid():N}@exemplo.com";
        // Cidade única: o banco de integração é compartilhado e a ordenação A–Z não pode
        // empurrar o publicado para fora da página por causa dos cardiologistas de outras suítes.
        var cidade = $"Visitandia {TokenUnico()}";
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. Ana Souza", email, [cardiologiaId], cidade, "Centro");

        // AC5: visitante sem login busca livremente — o login só será exigido ao agendar (HU-008).
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, cidade, tamanhoPagina: 100));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        using var payload = JsonDocument.Parse(corpo);
        var item = ItemPorProfissional(payload.RootElement, profissionalId);
        Assert.NotNull(item);
        Assert.Equal("Dra. Ana Souza", item!.Value.GetProperty("nome").GetString());
        Assert.Contains(
            item.Value.GetProperty("especialidades").EnumerateArray(),
            e => e.GetProperty("nome").GetString() == "Cardiologia");
        var local = item.Value.GetProperty("local");
        Assert.Equal(cidade, local.GetProperty("cidade").GetString());
        Assert.Equal("Centro", local.GetProperty("regiao").GetString());

        // LGPD (mesmo mínimo da HU-004): nada de e-mail, conselho/registro ou hash no corpo.
        Assert.DoesNotContain(email, corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("123456-MS", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("passwordHash", corpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Deve_RetornarProfissional_QuandoBuscarPorQualquerEspecialidadeQueEleAtende()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var pediatriaId = await BuscarSpecialtyIdPorCodeAsync("pediatrics");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dr. Carlos Multi", null, [cardiologiaId, pediatriaId], "Dourados");

        // AC3: quem atende várias especialidades aparece na busca de cada uma delas.
        foreach (var especialidadeId in new[] { cardiologiaId, pediatriaId })
        {
            var resposta = await client.GetAsync(BuscaPath(especialidadeId, tamanhoPagina: 100));
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            var item = ItemPorProfissional(payload.RootElement, profissionalId);
            Assert.NotNull(item);
            var nomes = item!.Value.GetProperty("especialidades").EnumerateArray()
                .Select(e => e.GetProperty("nome").GetString()).ToList();
            Assert.Contains("Cardiologia", nomes);
            Assert.Contains("Pediatria", nomes);
        }
    }

    [Fact]
    public async Task Deve_ExcluirNaoPublicados_QuandoBuscarPorEspecialidade()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        // Cidade única: o banco de integração é compartilhado e a ordenação A–Z não pode
        // empurrar o publicado para fora da página por causa de dados de outras suítes.
        var cidade = $"Exclusânia{Guid.NewGuid():N}"[..18];

        var publicadoId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. Publicada", null, [cardiologiaId], cidade);

        // AC4: ainda não validado (pendente), rejeitado ou aprovado sem local nunca aparece.
        var pendenteId = await CadastrarProfissionalAsync(
            client, "Dra. Pendente", null, [cardiologiaId]);
        await InserirLocalAsync(pendenteId, cidade);

        var semLocalId = await CadastrarProfissionalAsync(
            client, "Dr. Sem Local", null, [cardiologiaId]);
        await AlterarStatusCredenciamentoAsync(semLocalId, "approved");

        var rejeitadoId = await CadastrarProfissionalAsync(
            client, "Dr. Rejeitado", null, [cardiologiaId]);
        await InserirLocalAsync(rejeitadoId, cidade);
        await AlterarStatusCredenciamentoAsync(rejeitadoId, "rejected");

        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, cidade, tamanhoPagina: 100));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.Contains(publicadoId, ids);
        Assert.DoesNotContain(pendenteId, ids);
        Assert.DoesNotContain(semLocalId, ids);
        Assert.DoesNotContain(rejeitadoId, ids);
    }

    [Fact]
    public async Task Deve_RetornarOrdenadosPorNome_QuandoVariosPublicadosAtenderemAMesmaEspecialidade()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        // Cidade única isola o par dos demais publicados da suíte compartilhada.
        var cidade = $"Ordenândia{Guid.NewGuid():N}"[..18];
        await CadastrarProfissionalPublicadoAsync(
            client, "Zuleica Prado", null, [cardiologiaId], cidade);
        await CadastrarProfissionalPublicadoAsync(
            client, "Ana Beatriz", null, [cardiologiaId], cidade);

        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, cidade));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var nomes = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => item.GetProperty("nome").GetString()).ToList();
        // Ordem A–Z estável (desempate pelo id): exatamente Ana, depois Zuleica.
        Assert.Equal(["Ana Beatriz", "Zuleica Prado"], nomes);
    }

    [Fact]
    public async Task Deve_RetornarPaginaVazia_QuandoEspecialidadeNaoExisteNoCatalogo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        // Id desconhecido simplesmente não tem publicado que o atenda — não é erro:
        // a busca não enumera o catálogo nem confirma ids ao visitante.
        var resposta = await client.GetAsync(BuscaPath(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Empty(payload.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(0, payload.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_RetornarErroDeValidacao_QuandoEspecialidadeNaoForInformada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync("/api/profissionais/busca");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("especialidade-obrigatoria", payload.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Deve_RefinarPorCidade_QuandoLocalidadeForInformada()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        // Token único na cidade: o banco do fixture é compartilhado, e um termo comum
        // ("campo") casaria com dezenas de publicados de outras suítes, empurrando o
        // esperado para fora da página A–Z.
        var token = TokenUnico();
        var deCampoGrandeId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. de Campo Grande", null, [cardiologiaId], $"Campo {token}");
        var deDouradosId = await CadastrarProfissionalPublicadoAsync(
            client, "Dr. de Dourados", null, [cardiologiaId], "Dourados");

        // AC2: um termo só, sem distinguir caixa — o token em minúsculas refina a cidade.
        var resposta = await client.GetAsync(
            BuscaPath(cardiologiaId, token.ToLowerInvariant(), tamanhoPagina: 100));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.Contains(deCampoGrandeId, ids);
        Assert.DoesNotContain(deDouradosId, ids);
    }

    [Fact]
    public async Task Deve_RefinarPorRegiao_QuandoTermoEstiverApenasNaRegiao()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var daZonaNorteId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. da Zona Norte", null, [cardiologiaId], "São Paulo", "Zona Norte");
        var deCuritibaId = await CadastrarProfissionalPublicadoAsync(
            client, "Dr. de Curitiba", null, [cardiologiaId], "Curitiba");

        // AC2: "cidade ou região" — o termo que só aparece na região também refina.
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, "zona"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.Contains(daZonaNorteId, ids);
        Assert.DoesNotContain(deCuritibaId, ids);
    }

    [Fact]
    public async Task Deve_EncontrarPorLocalidadeSemAcento_QuandoCidadeForAcentuada()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. Paulista", null, [cardiologiaId], "São Paulo");

        // Busca por token (full-text) insensível a acento: "sao paulo" digita sem acento
        // e encontra "São Paulo" (configuração vivora_busca_pt com unaccent — ADR-0015).
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, "sao paulo"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.Contains(profissionalId, ids);
    }

    [Fact]
    public async Task Deve_EncontrarPorSingular_QuandoCidadeCadastradaForPlural()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dr. Douradense", null, [cardiologiaId], "Dourados");

        // Stemming em português (ADR-0015): os dois lados reduzem à mesma raiz.
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, "dourado"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.Contains(profissionalId, ids);
    }

    [Fact]
    public async Task Deve_NaoEncontrarPorTrechoInterno_QuandoLocalidadeForParteDoTokenDaCidade()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. de Campo Grande", null, [cardiologiaId], "Campo Grande");

        // Semântica por token (ADR-0015): "ampo" é trecho interno de "Campo" — não casa.
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, "ampo"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.DoesNotContain(profissionalId, ids);
    }

    [Fact]
    public async Task Deve_ExigirTodosOsTermos_QuandoLocalidadeTiverPalavraSemCorrespondencia()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. de Campo Grande", null, [cardiologiaId], "Campo Grande");

        // plainto_tsquery é AND entre os tokens: "campo" casa, "inexistente" não — nada casa.
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, "campo inexistente"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.DoesNotContain(profissionalId, ids);
    }

    [Fact]
    public async Task Deve_RetornarNenhumResultado_QuandoLocalidadeNaoContiverPalavras()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissionalId = await CadastrarProfissionalPublicadoAsync(
            client, "Dra. Busca Comum", null, [cardiologiaId], "Campo Grande");

        // "%" não produz lexema: a consulta de texto é vazia e nada casa (ADR-0015) —
        // o texto do usuário nunca vira operador nem curinga.
        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, "%"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var ids = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => Guid.Parse(item.GetProperty("profissionalId").GetString()!))
            .ToList();
        Assert.DoesNotContain(profissionalId, ids);
    }

    [Fact]
    public async Task Deve_RetornarPaginaVazia_QuandoNenhumProfissionalAtenderAosCriterios()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        // AC6 (lado backend): nada atende → página vazia válida com metadados, nunca erro.
        var resposta = await client.GetAsync(
            BuscaPath(cardiologiaId, $"sem-resultado-{Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Empty(raiz.GetProperty("itens").EnumerateArray());
        Assert.Equal(0, raiz.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(0, raiz.GetProperty("totalPaginas").GetInt32());
        Assert.False(raiz.GetProperty("temProximaPagina").GetBoolean());
    }

    [Fact]
    public async Task Deve_PaginarResultados_QuandoHouverMaisDeUmaPagina()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        // Cidade única do teste isola o conjunto dos demais testes da suíte compartilhada.
        var cidade = $"Aldeia{Guid.NewGuid():N}"[..16];
        await CadastrarProfissionalPublicadoAsync(client, "Ana Paginação", null, [cardiologiaId], cidade);
        await CadastrarProfissionalPublicadoAsync(client, "Bia Paginação", null, [cardiologiaId], cidade);
        await CadastrarProfissionalPublicadoAsync(client, "Caio Paginação", null, [cardiologiaId], cidade);

        var primeira = await client.GetAsync(BuscaPath(cardiologiaId, cidade, pagina: 1, tamanhoPagina: 2));

        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        using var payloadPrimeira = JsonDocument.Parse(await primeira.Content.ReadAsStringAsync());
        var raizPrimeira = payloadPrimeira.RootElement;
        Assert.Equal(2, raizPrimeira.GetProperty("itens").EnumerateArray().Count());
        Assert.Equal(3, raizPrimeira.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(2, raizPrimeira.GetProperty("totalPaginas").GetInt32());
        Assert.True(raizPrimeira.GetProperty("temProximaPagina").GetBoolean());
        Assert.False(raizPrimeira.GetProperty("temPaginaAnterior").GetBoolean());

        var segunda = await client.GetAsync(BuscaPath(cardiologiaId, cidade, pagina: 2, tamanhoPagina: 2));

        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        using var payloadSegunda = JsonDocument.Parse(await segunda.Content.ReadAsStringAsync());
        var raizSegunda = payloadSegunda.RootElement;
        var item = Assert.Single(raizSegunda.GetProperty("itens").EnumerateArray());
        Assert.Equal("Caio Paginação", item.GetProperty("nome").GetString());
        Assert.False(raizSegunda.GetProperty("temProximaPagina").GetBoolean());
        Assert.True(raizSegunda.GetProperty("temPaginaAnterior").GetBoolean());
    }

    [Fact]
    public async Task Deve_RetornarErroDeValidacao_QuandoPaginaForZero()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, pagina: 0));

        await VerificarPaginacaoInvalidaAsync(resposta);
    }

    [Fact]
    public async Task Deve_RetornarErroDeValidacao_QuandoTamanhoDePaginaExcederOMaximo()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(BuscaPath(cardiologiaId, tamanhoPagina: 101));

        await VerificarPaginacaoInvalidaAsync(resposta);
    }

    // ── helpers ────────────────────────────────────────────────────────────────

    private static async Task VerificarPaginacaoInvalidaAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("paginacao-invalida", payload.RootElement.GetProperty("type").GetString());
    }

    private static string BuscaPath(Guid especialidadeId) =>
        $"/api/profissionais/busca?especialidadeId={especialidadeId}";

    private static string BuscaPath(Guid especialidadeId, string localidade, int? pagina = null, int? tamanhoPagina = null) =>
        $"/api/profissionais/busca?especialidadeId={especialidadeId}&localidade={Uri.EscapeDataString(localidade)}"
        + (pagina is null ? string.Empty : $"&pagina={pagina}")
        + (tamanhoPagina is null ? string.Empty : $"&tamanhoPagina={tamanhoPagina}");

    private static string BuscaPath(Guid especialidadeId, int? pagina = null, int? tamanhoPagina = null) =>
        $"/api/profissionais/busca?especialidadeId={especialidadeId}"
        + (pagina is null ? string.Empty : $"&pagina={pagina}")
        + (tamanhoPagina is null ? string.Empty : $"&tamanhoPagina={tamanhoPagina}");

    private static JsonElement? ItemPorProfissional(JsonElement raiz, Guid profissionalId) =>
        raiz.GetProperty("itens").EnumerateArray().FirstOrDefault(item =>
            Guid.Parse(item.GetProperty("profissionalId").GetString()!) == profissionalId) is { } item
            ? item
            : null;

    private async Task<Guid> CadastrarProfissionalPublicadoAsync(
        HttpClient client, string nome, string? email, Guid[] especialidades,
        string cidade, string? regiao = null)
    {
        var profissionalId = await CadastrarProfissionalAsync(client, nome, email, especialidades);
        await AlterarStatusCredenciamentoAsync(profissionalId, "approved");
        await InserirLocalAsync(profissionalId, cidade, regiao);
        return profissionalId;
    }

    private async Task<Guid> CadastrarProfissionalAsync(
        HttpClient client, string nome, string? email, Guid[] especialidades)
    {
        email ??= $"busca-{Guid.NewGuid():N}@exemplo.com";
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email,
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades,
        });
        var resposta = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);
    }

    private async Task AlterarStatusCredenciamentoAsync(Guid professionalId, string status)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = @status WHERE professional_id = @id",
            connection);
        command.Parameters.AddWithValue("id", professionalId);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirLocalAsync(Guid professionalId, string city, string? region = null)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO professional_locations (professional_id, city, region)
            VALUES (@professional_id, @city, @region)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("city", city);
        command.Parameters.AddWithValue("region", (object?)region ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<Guid> BuscarSpecialtyIdPorCodeAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        var id = await command.ExecuteScalarAsync();
        Assert.NotNull(id);
        return (Guid)id!;
    }

    /// <summary>
    /// Palavra só de letras e única por execução: a busca por token indexa palavras
    /// alfabéticas, e a unicidade isola o teste dos dados das outras suítes.
    /// </summary>
    private static string TokenUnico() =>
        "Q" + string.Concat(Guid.NewGuid().ToString("N")[..10].Select(c => (char)('a' + Convert.ToInt32(c.ToString(), 16))));
}
