using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-004 — perfil público do profissional: o dono consulta e edita o próprio perfil
/// (especialidades + local único) em qualquer situação do credenciamento; o paciente
/// (e o visitante) só enxerga o perfil publicado — aprovado + completo — e apenas com
/// nome, especialidades e local, nunca e-mail, conselho ou dado clínico (AC2/AC3/AC5).
/// </summary>
[Collection("vivora-api")]
public sealed class PerfilProfissionalIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MeuPerfilPath = "/api/profissionais/meu-perfil";

    private readonly VivoraPostgresFixture _postgres;

    public PerfilProfissionalIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_RetornarMeuPerfil_QuandoProfissionalPendenteConsultarOProprioPerfil()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        Autenticar(client, sessao.AccessToken);

        var resposta = await client.GetAsync(MeuPerfilPath);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal("Dra. Ana Souza", raiz.GetProperty("nome").GetString());
        Assert.Equal("pending", raiz.GetProperty("statusCredenciamento").GetString());
        Assert.False(raiz.GetProperty("perfilCompleto").GetBoolean());
        Assert.False(raiz.GetProperty("publicado").GetBoolean());
        Assert.Equal(JsonValueKind.Null, raiz.GetProperty("local").ValueKind);

        var especialidades = raiz.GetProperty("especialidades").EnumerateArray().ToList();
        var especialidade = Assert.Single(especialidades);
        Assert.Equal("Cardiologia", especialidade.GetProperty("nome").GetString());
    }

    [Fact]
    public async Task Deve_RetornarPerfilPublicoSemDadosPessoais_QuandoPacienteAbrirProfissionalPublicado()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var email = $"publico-{Guid.NewGuid():N}@exemplo.com";
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId], email);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande", "Centro", "Rua das Flores, 100");

        var resposta = await client.GetAsync(PerfilPublicoPath(sessao.UsuarioId));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        using var payload = JsonDocument.Parse(corpo);
        var raiz = payload.RootElement;
        Assert.Equal("Dra. Ana Souza", raiz.GetProperty("nome").GetString());
        Assert.Contains(
            raiz.GetProperty("especialidades").EnumerateArray(),
            e => e.GetProperty("nome").GetString() == "Cardiologia");
        var local = raiz.GetProperty("local");
        Assert.Equal("Campo Grande", local.GetProperty("cidade").GetString());
        Assert.Equal("Centro", local.GetProperty("regiao").GetString());
        Assert.Equal("Rua das Flores, 100", local.GetProperty("endereco").GetString());

        // AC2: nada de dados pessoais — nem e-mail, nem conselho/registro, nem hash.
        Assert.DoesNotContain(email, corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("CRM", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("123456-MS", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("passwordHash", corpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Deve_RetornarMesmoPerfilPublico_QuandoDonoValidadoConsultarOProprioPerfil()
    {
        // AC5: o profissional validado vê exatamente o que o paciente vê.
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var anonimo = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(anonimo, [cardiologiaId]);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande");

        var comoPaciente = await anonimo.GetAsync(PerfilPublicoPath(sessao.UsuarioId));

        Autenticar(anonimo, sessao.AccessToken);
        var comoDono = await anonimo.GetAsync(PerfilPublicoPath(sessao.UsuarioId));

        Assert.Equal(HttpStatusCode.OK, comoPaciente.StatusCode);
        Assert.Equal(HttpStatusCode.OK, comoDono.StatusCode);
        Assert.Equal(
            await comoPaciente.Content.ReadAsStringAsync(),
            await comoDono.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoPerfilPendenteForConsultadoPublicamente()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande");

        var resposta = await client.GetAsync(PerfilPublicoPath(sessao.UsuarioId));

        await VerificarPerfilNaoEncontradoAsync(resposta);
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoAprovadoEstiverSemLocal()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);

        var resposta = await client.GetAsync(PerfilPublicoPath(sessao.UsuarioId));

        await VerificarPerfilNaoEncontradoAsync(resposta);
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrado_QuandoProfissionalNaoExistir()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(PerfilPublicoPath(Guid.NewGuid()));

        await VerificarPerfilNaoEncontradoAsync(resposta);
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoAnonimoConsultarMeuPerfil()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(MeuPerfilPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteConsultarMeuPerfil()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var token = await CadastrarPacienteEObterTokenAsync(client);
        Autenticar(client, token);

        var resposta = await client.GetAsync(MeuPerfilPath);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_SalvarMeuPerfil_QuandoProfissionalInformarEspecialidadesECidade()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var pediatriaId = await BuscarSpecialtyIdPorCodeAsync("pediatrics");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarMeuPerfilAsync(
            client, [pediatriaId, cardiologiaId], "  Campo Grande ", "Centro", "Rua das Flores, 100");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var local = raiz.GetProperty("local");
        Assert.Equal("Campo Grande", local.GetProperty("cidade").GetString());
        Assert.Equal("Centro", local.GetProperty("regiao").GetString());
        Assert.Equal("Rua das Flores, 100", local.GetProperty("endereco").GetString());
        Assert.True(raiz.GetProperty("perfilCompleto").GetBoolean());
        Assert.False(raiz.GetProperty("publicado").GetBoolean()); // pendente: completo, não publicado

        var nomes = raiz.GetProperty("especialidades").EnumerateArray()
            .Select(e => e.GetProperty("nome").GetString()).ToList();
        Assert.Contains("Cardiologia", nomes);
        Assert.Contains("Pediatria", nomes);

        // Banco: um único local e o conjunto de especialidades substituído.
        Assert.Equal(1, await ContarLocaisAsync(sessao.UsuarioId));
        var vinculados = await BuscarEspecialidadesVinculadasAsync(sessao.UsuarioId);
        Assert.Equal(2, vinculados.Count);
        Assert.Contains(cardiologiaId, vinculados);
        Assert.Contains(pediatriaId, vinculados);
    }

    [Fact]
    public async Task Deve_ManterLocalUnico_QuandoProfissionalSalvarNovamente()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        Autenticar(client, sessao.AccessToken);

        Assert.Equal(HttpStatusCode.OK,
            (await SalvarMeuPerfilAsync(client, [cardiologiaId], "Campo Grande")).StatusCode);
        var segunda = await SalvarMeuPerfilAsync(client, [cardiologiaId], "Dourados");

        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal(1, await ContarLocaisAsync(sessao.UsuarioId));
        Assert.Equal("Dourados", await BuscarCidadeAsync(sessao.UsuarioId));
    }

    [Fact]
    public async Task Deve_EditarPerfilPublicadoImediatamente_QuandoDonoValidadoSalvarNovamente()
    {
        // AC4: edição de perfil já publicado vale na hora, sem nova validação — e o
        // status do credenciamento não muda.
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var pediatriaId = await BuscarSpecialtyIdPorCodeAsync("pediatrics");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande");
        Autenticar(client, sessao.AccessToken);

        var salvar = await SalvarMeuPerfilAsync(client, [pediatriaId], "Dourados", null, null);

        Assert.Equal(HttpStatusCode.OK, salvar.StatusCode);
        using var payloadSalvo = JsonDocument.Parse(await salvar.Content.ReadAsStringAsync());
        Assert.True(payloadSalvo.RootElement.GetProperty("publicado").GetBoolean());
        Assert.Equal("approved",
            payloadSalvo.RootElement.GetProperty("statusCredenciamento").GetString());

        var anonimo = factory.CreateClient();
        var publico = await anonimo.GetAsync(PerfilPublicoPath(sessao.UsuarioId));
        Assert.Equal(HttpStatusCode.OK, publico.StatusCode);
        using var payloadPublico = JsonDocument.Parse(await publico.Content.ReadAsStringAsync());
        var raiz = payloadPublico.RootElement;
        Assert.Equal("Dourados", raiz.GetProperty("local").GetProperty("cidade").GetString());
        var nomes = raiz.GetProperty("especialidades").EnumerateArray()
            .Select(e => e.GetProperty("nome").GetString()).ToList();
        Assert.Equal(["Pediatria"], nomes);
    }

    [Fact]
    public async Task Deve_RejeitarSalvarComEspecialidadeForaDoCatalogoAtivo()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarMeuPerfilAsync(client, [Guid.NewGuid()], "Campo Grande");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal("especialidade-invalida", raiz.GetProperty("type").GetString());
        var erro = Assert.Single(raiz.GetProperty("errors").EnumerateArray().ToList());
        Assert.Equal("especialidades", erro.GetProperty("field").GetString());

        // Nada mudou: sem local criado e o vínculo original intacto.
        Assert.Equal(0, await ContarLocaisAsync(sessao.UsuarioId));
        Assert.Equal([cardiologiaId], await BuscarEspecialidadesVinculadasAsync(sessao.UsuarioId));
    }

    [Fact]
    public async Task Deve_RejeitarSalvarSemCidade_QuandoCidadeEmBranco()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarMeuPerfilAsync(client, [cardiologiaId], "   ");

        await VerificarErroDeCampoAsync(resposta, "Cidade");
        Assert.Equal(0, await ContarLocaisAsync(sessao.UsuarioId));
    }

    [Fact]
    public async Task Deve_RejeitarSalvarSemEspecialidade_QuandoListaVazia()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var sessao = await CadastrarProfissionalAsync(client, [cardiologiaId]);
        Autenticar(client, sessao.AccessToken);

        var resposta = await SalvarMeuPerfilAsync(client, [], "Campo Grande");

        await VerificarErroDeCampoAsync(resposta, "Especialidades");
        Assert.Equal([cardiologiaId], await BuscarEspecialidadesVinculadasAsync(sessao.UsuarioId));
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoPacienteTentaSalvarMeuPerfil()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var token = await CadastrarPacienteEObterTokenAsync(client);
        Autenticar(client, token);

        var resposta = await SalvarMeuPerfilAsync(client, [Guid.NewGuid()], "Campo Grande");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoAnonimoTentaSalvarMeuPerfil()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await SalvarMeuPerfilAsync(client, [Guid.NewGuid()], "Campo Grande");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    // ── helpers ────────────────────────────────────────────────────────────────

    private static string PerfilPublicoPath(Guid professionalId) =>
        $"/api/profissionais/{professionalId}/perfil-publico";

    private static void Autenticar(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

    private static async Task<HttpResponseMessage> SalvarMeuPerfilAsync(
        HttpClient client, Guid[] especialidades, string? cidade, string? regiao = null, string? endereco = null)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            especialidades,
            cidade,
            regiao,
            endereco,
        });
        var pedido = new HttpRequestMessage(HttpMethod.Put, MeuPerfilPath)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        };
        return await client.SendAsync(pedido);
    }

    private static async Task VerificarErroDeCampoAsync(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(400, raiz.GetProperty("status").GetInt32());
        Assert.Contains(
            raiz.GetProperty("errors").EnumerateArray(),
            erro => erro.GetProperty("field").GetString() == campo);
    }

    private async Task<string> CadastrarPacienteEObterTokenAsync(HttpClient client)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Paciente Teste",
            email = $"paciente-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
        });
        var cadastro = await client.PostAsync(
            CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<long> ContarLocaisAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM professional_locations WHERE professional_id = @id", connection);
        command.Parameters.AddWithValue("id", professionalId);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private async Task<string?> BuscarCidadeAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT city FROM professional_locations WHERE professional_id = @id", connection);
        command.Parameters.AddWithValue("id", professionalId);
        return await command.ExecuteScalarAsync() as string;
    }

    private async Task<List<Guid>> BuscarEspecialidadesVinculadasAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT specialty_id FROM professional_specialties WHERE professional_id = @id ORDER BY specialty_id",
            connection);
        command.Parameters.AddWithValue("id", professionalId);
        var ids = new List<Guid>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            ids.Add(reader.GetGuid(0));
        return ids;
    }

    private static async Task VerificarPerfilNaoEncontradoAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("perfil-nao-encontrado", payload.RootElement.GetProperty("type").GetString());
    }

    private async Task<SessaoCapturada> CadastrarProfissionalAsync(
        HttpClient client, Guid[] especialidades, string? email = null)
    {
        email ??= $"dra-{Guid.NewGuid():N}@exemplo.com";
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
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
        var raiz = payload.RootElement;
        return new SessaoCapturada(
            raiz.GetProperty("accessToken").GetString()!,
            Guid.Parse(raiz.GetProperty("usuario").GetProperty("id").GetString()!));
    }

    private async Task AprovarCredenciamentoAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            connection);
        command.Parameters.AddWithValue("id", professionalId);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirLocalAsync(Guid professionalId, string city, string? region = null, string? address = null)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO professional_locations (professional_id, city, region, address)
            VALUES (@professional_id, @city, @region, @address)
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("city", city);
        command.Parameters.AddWithValue("region", (object?)region ?? DBNull.Value);
        command.Parameters.AddWithValue("address", (object?)address ?? DBNull.Value);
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

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);
}
